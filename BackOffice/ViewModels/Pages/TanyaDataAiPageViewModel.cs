using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Contracts.ViewModels;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Services;

namespace BackOffice.ViewModels.Pages;

public sealed record TanyaDataAiNavArgs(
    string? InitialPrompt = null,
    bool StartNewSession = false,
    string? OpenSessionId = null);

public sealed record AiQuickChipVm(string Label, string Prompt, string Glyph);

public sealed class AiChatMessageVm
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public bool IsUser { get; init; }
    public bool IsAssistant => !IsUser;
    public string SenderLabel { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public string TimestampText { get; init; } = string.Empty;
    public string MetaText { get; init; } = string.Empty;
    public AnalystStructuredCardDto? Card { get; init; }
}

public sealed partial class AiSessionItemVm : ObservableObject
{
    public string Id { get; init; } = string.Empty;
    [ObservableProperty] private string _title = "Percakapan Baru";
    [ObservableProperty] private string _originPageTitle = string.Empty;
    [ObservableProperty] private string _updatedLabel = string.Empty;
    [ObservableProperty] private bool _isActive;
    public bool HasOriginPage => !string.IsNullOrWhiteSpace(OriginPageTitle);
    public AiChatSessionRecord Record { get; init; } = new();
}

public partial class TanyaDataAiPageViewModel : ObservableRecipient, INavigationAware
{
    private readonly IKasirApiClient _apiClient;
    private readonly AiChatHistoryStore _historyStore;
    private readonly AiCopilotCoordinatorService _coordinator;
    private readonly List<AiChatSessionRecord> _allSessions = [];
    private AiChatSessionRecord _activeSession = new();
    private bool _sessionsLoaded;
    private bool _warehousesLoaded;
    private TanyaDataAiNavArgs? _pendingNavArgs;

    public ObservableCollection<AiChatMessageVm> Messages { get; } = [];
    public ObservableCollection<AiSessionItemVm> Sessions { get; } = [];
    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<AiQuickChipVm> QuickChips { get; } = [];

    public IReadOnlyList<string> TemplatePrompts { get; } =
    [
        "Evaluasi kondisi omzet, margin, kas & stok toko: apa prioritas bisnis minggu ini?",
        "Cek barang yang stoknya minus atau harga modalnya masih kosong",
        "Barang apa saja yang paling laris dan stoknya hampir habis?",
        "Modal belanja terbatas — prioritaskan restock atau bereskan piutang dulu?"
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSend))]
    private string _promptText = string.Empty;
    [ObservableProperty] private bool _includeWebSearch;
    [ObservableProperty] private bool _hasTavilyKey;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSend))]
    private bool _isBusy;
    [ObservableProperty] private string _progressLabel = "Sedang mengecek data toko...";
    [ObservableProperty] private string _aiStatusBadge = "Memeriksa...";
    [ObservableProperty] private string _statusTooltipText = "Memeriksa status layanan Asisten AI...";
    [ObservableProperty] private bool _isAiReady;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private int _periodDays = 30;
    [ObservableProperty] private int _leadTimeDays = 5;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private bool _isSidebarOpen;

    public bool IsEmpty => Messages.Count == 0;
    public bool HasMessages => Messages.Count > 0;
    public bool CanSend => !IsBusy && !string.IsNullOrWhiteSpace(PromptText);
    public string ContextSummaryText => $"{PeriodDays} Hari · {(string.IsNullOrWhiteSpace(SelectedWarehouse?.Kode) ? "Semua Gudang" : SelectedWarehouse!.Nama)} · Kirim {LeadTimeDays} hr";
    public string ContextPillText => $"{PeriodDays} Hari · {(string.IsNullOrWhiteSpace(SelectedWarehouse?.Kode) ? "Semua Gudang" : SelectedWarehouse!.Nama)}";

    public TanyaDataAiPageViewModel(
        IKasirApiClient apiClient,
        AiChatHistoryStore historyStore,
        AiCopilotCoordinatorService coordinator)
    {
        _apiClient = apiClient;
        _historyStore = historyStore;
        _coordinator = coordinator;
        _coordinator.SessionsChanged += (_, _) =>
        {
            if (!_isSavingSelf)
                ReloadSessionsFromStorePreserveActive();
        };
        Messages.CollectionChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(IsEmpty));
            OnPropertyChanged(nameof(HasMessages));
        };
        RefreshQuickChips();
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is TanyaDataAiNavArgs args)
            _pendingNavArgs = args;
        else if (parameter is string prompt && !string.IsNullOrWhiteSpace(prompt))
            _pendingNavArgs = new TanyaDataAiNavArgs(prompt, StartNewSession: false);
    }

    public void OnNavigatedFrom() { }

    public async Task InitializeAsync()
    {
        EnsureSessionsLoaded();
        await Task.WhenAll(LoadStatusAsync(), EnsureWarehousesLoadedAsync());

        if (_pendingNavArgs is not null)
        {
            var nav = _pendingNavArgs;
            _pendingNavArgs = null;
            if (!string.IsNullOrWhiteSpace(nav.OpenSessionId))
            {
                ReloadSessionsFromStorePreserveActive(nav.OpenSessionId);
            }
            else if (nav.StartNewSession)
            {
                StartNewSession();
            }
            if (!string.IsNullOrWhiteSpace(nav.InitialPrompt))
            {
                PromptText = nav.InitialPrompt.Trim();
                await SendMessageAsync();
            }
        }
        else
        {
            ReloadSessionsFromStorePreserveActive();
        }
    }

    private void ReloadSessionsFromStorePreserveActive(string? forceSelectId = null)
    {
        var currentId = forceSelectId ?? _activeSession.Id;
        var loaded = _historyStore.LoadSessions();
        _allSessions.Clear();
        _allSessions.AddRange(loaded);

        if (_allSessions.Count == 0)
        {
            _activeSession = NewSessionRecord();
            _allSessions.Add(_activeSession);
        }
        else
        {
            _activeSession = _allSessions.FirstOrDefault(s => s.Id == currentId) ?? _allSessions[0];
        }
        RebuildSessionListUi();
        LoadActiveSessionIntoUi();
    }

    private void EnsureSessionsLoaded()
    {
        if (_sessionsLoaded) return;
        _sessionsLoaded = true;
        _allSessions.Clear();
        _allSessions.AddRange(_historyStore.LoadSessions());

        if (_allSessions.Count == 0)
        {
            _activeSession = NewSessionRecord();
            _allSessions.Add(_activeSession);
        }
        else
        {
            _activeSession = _allSessions[0];
        }

        RebuildSessionListUi();
        LoadActiveSessionIntoUi();
    }

    private async Task EnsureWarehousesLoadedAsync()
    {
        if (_warehousesLoaded) return;
        _warehousesLoaded = true;
        Warehouses.Clear();
        Warehouses.Add(new FilterOption(string.Empty, "Semua Gudang"));
        try
        {
            var res = await _apiClient.GetRowsAsync("/api/master/warehouses");
            if (res.Success && res.Data is not null)
            {
                foreach (var r in res.Data)
                {
                    var kd = r.GetString("KODE_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeGudang", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = r.GetString("NAMA_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaGudang", kd);
                    Warehouses.Add(new FilterOption(kd, nm));
                }
            }
        }
        catch
        {
            _warehousesLoaded = false;
        }
        SelectedWarehouse = Warehouses.FirstOrDefault(w => string.Equals(w.Kode, _activeSession.Warehouse, StringComparison.OrdinalIgnoreCase))
            ?? Warehouses.FirstOrDefault();
    }

    [RelayCommand]
    public async Task LoadStatusAsync()
    {
        try
        {
            var res = await _apiClient.GetAiStatusAsync();
            if (!res.Success || res.Data is null)
            {
                IsAiReady = false;
                HasTavilyKey = false;
                AiStatusBadge = "Mode Lokal";
                StatusTooltipText = "Asisten berjalan dalam mode lokal langsung dari data toko.";
                return;
            }
            HasTavilyKey = res.Data.HasTavilyKey;
            IsAiReady = res.Data.Enabled && res.Data.HasSumopodKey;
            AiStatusBadge = IsAiReady ? "Siap" : "Mode Lokal";
            StatusTooltipText = IsAiReady
                ? $"Terhubung · Model: {res.Data.SumopodModel}{(HasTavilyKey ? " · Pencarian web tersedia" : "")}"
                : "Asisten berjalan dalam mode lokal langsung dari data toko.";
        }
        catch
        {
            IsAiReady = false;
            HasTavilyKey = false;
            AiStatusBadge = "Offline";
            StatusTooltipText = "Tidak dapat terhubung ke server toko saat ini.";
        }
    }

    partial void OnPeriodDaysChanged(int value)
    {
        _activeSession.PeriodDays = value;
        OnPropertyChanged(nameof(ContextSummaryText));
        OnPropertyChanged(nameof(ContextPillText));
        PersistSessions();
    }

    partial void OnLeadTimeDaysChanged(int value)
    {
        _activeSession.LeadTimeDays = value;
        OnPropertyChanged(nameof(ContextSummaryText));
        OnPropertyChanged(nameof(ContextPillText));
        PersistSessions();
    }

    partial void OnSelectedWarehouseChanged(FilterOption? value)
    {
        _activeSession.Warehouse = value?.Kode ?? string.Empty;
        OnPropertyChanged(nameof(ContextSummaryText));
        OnPropertyChanged(nameof(ContextPillText));
        PersistSessions();
    }

    partial void OnIncludeWebSearchChanged(bool value)
    {
        _activeSession.IncludeWebSearch = value;
        PersistSessions();
    }

    [RelayCommand]
    public void ToggleSidebar() => IsSidebarOpen = !IsSidebarOpen;

    [RelayCommand]
    public void StartNewSession()
    {
        ErrorMessage = null;
        // Jika sesi aktif masih kosong, pakai ulang saja agar tidak menumpuk sesi kosong
        if (_activeSession.Messages.Count == 0)
        {
            Messages.Clear();
            RefreshQuickChips();
            return;
        }
        var fresh = NewSessionRecord();
        fresh.PeriodDays = PeriodDays;
        fresh.LeadTimeDays = LeadTimeDays;
        fresh.Warehouse = SelectedWarehouse?.Kode ?? string.Empty;
        fresh.IncludeWebSearch = IncludeWebSearch;
        _allSessions.Insert(0, fresh);
        _activeSession = fresh;
        RebuildSessionListUi();
        LoadActiveSessionIntoUi();
        PersistSessions();
    }

    [RelayCommand]
    public void SelectSession(AiSessionItemVm? item)
    {
        if (item is null || item.Record.Id == _activeSession.Id) return;
        _activeSession = item.Record;
        ErrorMessage = null;
        LoadActiveSessionIntoUi();
        foreach (var s in Sessions)
            s.IsActive = s.Id == _activeSession.Id;
    }

    [RelayCommand]
    public void DeleteSession(AiSessionItemVm? item)
    {
        if (item is null) return;
        _allSessions.RemoveAll(s => s.Id == item.Id);
        if (_allSessions.Count == 0)
            _allSessions.Add(NewSessionRecord());
        if (_activeSession.Id == item.Id)
        {
            _activeSession = _allSessions[0];
            LoadActiveSessionIntoUi();
        }
        RebuildSessionListUi();
        PersistSessions();
    }

    [RelayCommand]
    public void ClearChat()
    {
        _activeSession.Messages.Clear();
        _activeSession.Title = "Percakapan Baru";
        _activeSession.UpdatedAt = DateTime.Now;
        Messages.Clear();
        ErrorMessage = null;
        RebuildSessionListUi();
        RefreshQuickChips();
        PersistSessions();
    }

    [RelayCommand]
    public async Task SendQuickPromptAsync(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt) || IsBusy) return;
        PromptText = prompt.Trim();
        await SendMessageAsync();
    }

    [RelayCommand]
    public async Task SendMessageAsync()
    {
        var q = PromptText?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(q) || IsBusy) return;

        ErrorMessage = null;
        PromptText = string.Empty;

        var historyTurns = _activeSession.Messages
            .TakeLast(8)
            .Select(m => new AnalystHistoryTurnDto
            {
                Role = m.IsUser ? "user" : "assistant",
                Content = m.IsUser
                    ? m.Text
                    : BackOffice.ViewModels.Controls.AiCopilotDrawerViewModel.BuildAssistantHistorySummary(m)
            })
            .ToList();

        var nowText = DateTime.Now.ToString("HH:mm");
        var userRecord = new AiChatMessageRecord
        {
            IsUser = true,
            Text = q,
            TimestampText = nowText
        };
        _activeSession.Messages.Add(userRecord);
        if (_activeSession.Messages.Count == 1)
            _activeSession.Title = q.Length > 42 ? q[..42] + "…" : q;
        _activeSession.UpdatedAt = DateTime.Now;

        Messages.Add(ToVm(userRecord));
        RebuildSessionListUi();
        PersistSessions();

        IsBusy = true;
        ProgressLabel = "Memahami pertanyaan & mengecek data toko...";
        try
        {
            var req = new AiAnalystChatRequestDto
            {
                Message = q,
                IncludeWebSearch = IncludeWebSearch && HasTavilyKey,
                From = DateTime.Today.AddDays(-(Math.Max(1, PeriodDays) - 1)),
                To = DateTime.Today,
                PeriodDays = PeriodDays,
                Warehouse = string.IsNullOrWhiteSpace(SelectedWarehouse?.Kode) ? null : SelectedWarehouse!.Kode,
                LeadTimeDays = LeadTimeDays,
                History = historyTurns
            };

            var res = await _apiClient.AnalystChatAsync(req);
            if (!res.Success || res.Data is null)
            {
                var offlineCard = LocalAiFallbackHelper.BuildOfflineCard(q, res.Error);
                AddAssistantMessage(offlineCard, string.Empty, "Fallback Lokal");
                return;
            }

            var card = res.Data.Card ?? new AnalystStructuredCardDto
            {
                Title = "Jawaban Asisten",
                IsOfflineFallback = res.Data.IsOfflineFallback,
                VerifiedFacts = res.Data.Answer
            };
            var meta = res.Data.Sources is { Count: > 0 }
                ? $"Sumber: {string.Join(" · ", res.Data.Sources)}"
                : string.Empty;
            AddAssistantMessage(card, res.Data.Answer, meta);
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "TanyaDataAiPageViewModel.SendMessageAsync fell back to local helper");
            var offlineCard = LocalAiFallbackHelper.BuildOfflineCard(q, ex.Message);
            AddAssistantMessage(offlineCard, string.Empty, "Offline");
        }
        finally
        {
            IsBusy = false;
            RefreshQuickChips();
        }
    }

    private void AddAssistantMessage(AnalystStructuredCardDto card, string fallbackText, string meta)
    {
        var rec = new AiChatMessageRecord
        {
            IsUser = false,
            Text = string.IsNullOrWhiteSpace(card.VerifiedFacts) ? fallbackText : card.VerifiedFacts,
            TimestampText = DateTime.Now.ToString("HH:mm"),
            MetaText = meta,
            Card = card
        };
        _activeSession.Messages.Add(rec);
        _activeSession.UpdatedAt = DateTime.Now;
        Messages.Add(ToVm(rec));
        RebuildSessionListUi();
        PersistSessions();
    }

    private void LoadActiveSessionIntoUi()
    {
        PeriodDays = _activeSession.PeriodDays > 0 ? _activeSession.PeriodDays : 30;
        LeadTimeDays = _activeSession.LeadTimeDays > 0 ? _activeSession.LeadTimeDays : 5;
        IncludeWebSearch = _activeSession.IncludeWebSearch;
        if (Warehouses.Count > 0)
        {
            SelectedWarehouse = Warehouses.FirstOrDefault(w => string.Equals(w.Kode, _activeSession.Warehouse, StringComparison.OrdinalIgnoreCase))
                ?? Warehouses[0];
        }

        Messages.Clear();
        foreach (var m in _activeSession.Messages)
            Messages.Add(ToVm(m));
        RefreshQuickChips();
    }

    private void RebuildSessionListUi()
    {
        Sessions.Clear();
        foreach (var s in _allSessions.OrderByDescending(x => x.UpdatedAt))
        {
            Sessions.Add(new AiSessionItemVm
            {
                Id = s.Id,
                Title = s.Title,
                OriginPageTitle = s.OriginPageTitle ?? string.Empty,
                UpdatedLabel = s.UpdatedAt.Date == DateTime.Today
                    ? s.UpdatedAt.ToString("HH:mm")
                    : s.UpdatedAt.ToString("dd MMM"),
                IsActive = s.Id == _activeSession.Id,
                Record = s
            });
        }
    }

    private bool _isSavingSelf;

    private void PersistSessions()
    {
        _isSavingSelf = true;
        try
        {
            _historyStore.SaveSessions(_allSessions);
        }
        finally
        {
            _isSavingSelf = false;
        }
    }

    private static AiChatSessionRecord NewSessionRecord() => new()
    {
        Id = Guid.NewGuid().ToString("N"),
        Title = "Percakapan Baru",
        UpdatedAt = DateTime.Now,
        PeriodDays = 30,
        LeadTimeDays = 5
    };

    private static AiChatMessageVm ToVm(AiChatMessageRecord r) => new()
    {
        Id = r.Id,
        IsUser = r.IsUser,
        SenderLabel = r.IsUser ? "Anda" : "Asisten Toko",
        Content = r.Text,
        TimestampText = r.TimestampText,
        MetaText = r.MetaText,
        Card = r.Card
    };

    private void RefreshQuickChips()
    {
        var lastUser = Messages.LastOrDefault(m => m.IsUser)?.Content.ToLowerInvariant() ?? string.Empty;
        var lastAsst = Messages.LastOrDefault(m => !m.IsUser);
        var context = $"{lastUser} {lastAsst?.Card?.Title ?? ""} {lastAsst?.Content ?? ""}".ToLowerInvariant();

        List<AiQuickChipVm> list;
        if (context.Contains("opname") || context.Contains("selisih"))
        {
            list =
            [
                new("Saran belanja stok", "Buatkan saran draf belanja PO untuk barang yang stoknya kurang setelah opname", "\uE7BF"),
                new("Cek stok minus", "Barang apa saja yang stoknya minus atau harga modalnya masih kosong?", "\uE7BA"),
                new("Penjualan hari ini", "Bagaimana omzet dan keuntungan penjualan toko hari ini?", "\uE8C7"),
                new("Barang kedaluwarsa", "Apakah ada barang atau member yang mendekati tanggal kedaluwarsa?", "\uE787")
            ];
        }
        else if (context.Contains("omzet") || context.Contains("untung") || context.Contains("margin") || context.Contains("jual"))
        {
            list =
            [
                new("Barang paling laris", "Barang apa saja yang paling laris dan perlu segera kulakan lagi?", "\uE7BA"),
                new("Piutang pelanggan", "Cek daftar piutang pelanggan yang belum lunas atau lewat jatuh tempo", "\uE8A5"),
                new("Barang rugi harga", "Apakah ada barang yang harga jualnya lebih rendah dari harga modal?", "\uE72E"),
                new("Promo aktif", "Promo apa saja yang sedang aktif di toko saat ini?", "\uE8EC")
            ];
        }
        else if (context.Contains("piutang") || context.Contains("hutang") || context.Contains("pemasok"))
        {
            list =
            [
                new("Cek stok menipis", "Cek barang yang stoknya menipis dan perlu segera dibeli lagi", "\uE7BA"),
                new("Order belum datang", "Daftar order pembelian ke pemasok yang belum diterima barangnya", "\uE7BF"),
                new("Hampir kedaluwarsa", "Apakah ada barang atau member yang mendekati tanggal kedaluwarsa?", "\uE787"),
                new("Omzet hari ini", "Berapa total omzet dan transaksi penjualan hari ini?", "\uE8C7")
            ];
        }
        else
        {
            list =
            [
                new("Cek stok menipis", "Cek barang yang stoknya menipis dan buatkan saran draf belanja PO", "\uE7BA"),
                new("Penjualan & untung", "Bagaimana omzet, untung kotor, dan barang paling laris?", "\uE8C7"),
                new("Piutang & hutang", "Cek piutang pelanggan dan hutang pemasok yang jatuh tempo", "\uE8A5"),
                new("Cek stok opname", "Cek hasil stok opname terbaru dan selisih barangnya", "\uE8FD"),
                new("Tanggal hari ini", "Sekarang hari apa dan tanggal berapa?", "\uE787")
            ];
        }

        QuickChips.Clear();
        foreach (var chip in list.Where(c => !string.Equals(c.Prompt.ToLowerInvariant(), lastUser, StringComparison.Ordinal)))
            QuickChips.Add(chip);
    }
}
