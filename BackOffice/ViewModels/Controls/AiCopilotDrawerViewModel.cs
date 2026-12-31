using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Services;
using BackOffice.ViewModels.Pages;

namespace BackOffice.ViewModels.Controls;

public sealed partial class AiCopilotDrawerViewModel : ObservableObject
{
    private readonly IKasirApiClient _apiClient;
    private readonly AiChatHistoryStore _historyStore;
    private AiChatSessionRecord _activeSession;

    public AiCopilotCoordinatorService Coordinator { get; }

    public ObservableCollection<AiChatMessageVm> Messages { get; } = [];
    public ObservableCollection<string> StarterPrompts { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSend))]
    private string _promptText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanSend))]
    private bool _isBusy;

    [ObservableProperty]
    private string _progressLabel = "Memahami pertanyaan...";

    [ObservableProperty]
    private bool _includeWebSearch;

    [ObservableProperty]
    private bool _hasTavilyKey;

    [ObservableProperty]
    private bool _isAiReady;

    [ObservableProperty]
    private string _statusBadge = "Siap";

    [ObservableProperty]
    private string _statusTooltip = "Asisten AI kontekstual baca saja";

    [ObservableProperty]
    private string? _errorMessage;

    public bool IsEmpty => Messages.Count == 0;
    public bool CanSend => !IsBusy && !string.IsNullOrWhiteSpace(PromptText);
    public bool HasPageContext => Coordinator.HasActiveContext;
    public bool ShowAttachedChip => Coordinator.UsePageContext && Coordinator.HasActiveContext;
    public bool ShowDetachedLink => !Coordinator.UsePageContext && Coordinator.HasActiveContext;
    public string ContextChipText => $"Sedang melihat: {Coordinator.ActiveChipLabel}";

    public AiCopilotDrawerViewModel(
        IKasirApiClient apiClient,
        AiChatHistoryStore historyStore,
        AiCopilotCoordinatorService coordinator)
    {
        _apiClient = apiClient;
        _historyStore = historyStore;
        Coordinator = coordinator;
        _activeSession = CreateSession();

        Messages.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsEmpty));
        Coordinator.PropertyChanged += OnCoordinatorPropertyChanged;
        RefreshStarterPrompts();
    }

    private void OnCoordinatorPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(AiCopilotCoordinatorService.ActivePageContext)
            or nameof(AiCopilotCoordinatorService.UsePageContext)
            or nameof(AiCopilotCoordinatorService.HasActiveContext)
            or nameof(AiCopilotCoordinatorService.ActiveChipLabel))
        {
            OnPropertyChanged(nameof(HasPageContext));
            OnPropertyChanged(nameof(ShowAttachedChip));
            OnPropertyChanged(nameof(ShowDetachedLink));
            OnPropertyChanged(nameof(ContextChipText));
            RefreshStarterPrompts();
        }
    }

    public async Task LoadStatusAsync()
    {
        try
        {
            var res = await _apiClient.GetAiStatusAsync();
            if (!res.Success || res.Data is null)
            {
                IsAiReady = false;
                HasTavilyKey = false;
                StatusBadge = "Mode Lokal";
                StatusTooltip = "Berjalan dalam mode lokal langsung dari data toko.";
                return;
            }
            HasTavilyKey = res.Data.HasTavilyKey;
            IsAiReady = res.Data.Enabled && res.Data.HasSumopodKey;
            StatusBadge = IsAiReady ? "Siap" : "Mode Lokal";
            StatusTooltip = IsAiReady
                ? $"Terhubung · Model: {res.Data.SumopodModel}{(HasTavilyKey ? " · Web tersedia" : "")}"
                : "Berjalan dalam mode lokal langsung dari data toko.";
        }
        catch
        {
            IsAiReady = false;
            HasTavilyKey = false;
            StatusBadge = "Offline";
            StatusTooltip = "Tidak dapat terhubung ke server toko.";
        }
    }

    private void RefreshStarterPrompts()
    {
        StarterPrompts.Clear();
        var prompts = Coordinator.ActivePageContext?.SuggestedPrompts;
        if (prompts is { Count: > 0 })
        {
            foreach (var p in prompts.Take(3))
                StarterPrompts.Add(p);
            return;
        }
        StarterPrompts.Add("Cek barang yang stoknya menipis dan saran belanja PO");
        StarterPrompts.Add("Bagaimana penjualan dan untung kotor hari ini?");
        StarterPrompts.Add("Cek piutang pelanggan dan hutang pemasok jatuh tempo");
    }

    [RelayCommand]
    public void DetachContext() => Coordinator.UsePageContext = false;

    [RelayCommand]
    public void ReattachContext()
    {
        Coordinator.RefreshActivePageContext();
        Coordinator.UsePageContext = true;
    }

    [RelayCommand]
    public void StartNewChat()
    {
        ErrorMessage = null;
        _activeSession = CreateSession();
        Messages.Clear();
        RefreshStarterPrompts();
    }

    [RelayCommand]
    public void CloseDrawer() => Coordinator.CloseDrawer();

    [RelayCommand]
    public void ExpandToFullPage()
    {
        string? idToOpen = _activeSession.Messages.Count > 0 ? _activeSession.Id : null;
        if (idToOpen is not null)
            PersistActiveSessionMerged();
        Coordinator.ExpandToFullPage(idToOpen);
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

        if (Coordinator.UsePageContext)
            Coordinator.RefreshActivePageContext();

        var activeCtx = Coordinator.UsePageContext ? Coordinator.ActivePageContext?.Context : null;

        bool isContextualQuery = activeCtx is not null &&
            (q.Contains("ini", StringComparison.OrdinalIgnoreCase) ||
             q.Contains("halaman", StringComparison.OrdinalIgnoreCase) ||
             q.Contains("laporan", StringComparison.OrdinalIgnoreCase) ||
             q.Contains("pdf", StringComparison.OrdinalIgnoreCase) ||
             q.Contains("yang dipilih", StringComparison.OrdinalIgnoreCase));

        DateTime reqFrom = DateTime.Today.AddDays(-29);
        DateTime reqTo = DateTime.Today;
        int reqPeriodDays = 30;
        if (activeCtx is not null &&
            (isContextualQuery || !string.IsNullOrWhiteSpace(activeCtx.ReportKey) || !string.IsNullOrWhiteSpace(activeCtx.DocumentRef)) &&
            DateTime.TryParse(activeCtx.DateFrom, out var ctxFrom) &&
            DateTime.TryParse(activeCtx.DateTo, out var ctxTo) &&
            ctxTo.Date >= ctxFrom.Date)
        {
            reqFrom = ctxFrom.Date;
            reqTo = ctxTo.Date;
            reqPeriodDays = Math.Clamp((reqTo - reqFrom).Days + 1, 1, 365);
        }

        // Catat asal halaman saat pesan pertama dikirim agar tampil sebagai badge di halaman AI utama
        if (_activeSession.Messages.Count == 0)
        {
            _activeSession.Title = q.Length > 42 ? q[..42] + "…" : q;
            _activeSession.OriginPageTitle = Coordinator.ActivePageContext?.Context.PageTitle ?? string.Empty;
        }

        var historyTurns = _activeSession.Messages
            .TakeLast(8)
            .Select(m => new AnalystHistoryTurnDto
            {
                Role = m.IsUser ? "user" : "assistant",
                Content = m.IsUser
                    ? m.Text
                    : BuildAssistantHistorySummary(m)
            })
            .ToList();

        var userRecord = new AiChatMessageRecord
        {
            IsUser = true,
            Text = q,
            TimestampText = DateTime.Now.ToString("HH:mm")
        };
        _activeSession.Messages.Add(userRecord);
        _activeSession.UpdatedAt = DateTime.Now;
        Messages.Add(ToVm(userRecord));
        PersistActiveSessionMerged();

        IsBusy = true;
        ProgressLabel = activeCtx is not null
            ? $"Membaca {activeCtx.PageTitle} & data toko..."
            : "Mengecek data toko...";
        try
        {
            var req = new AiAnalystChatRequestDto
            {
                Message = q,
                IncludeWebSearch = IncludeWebSearch && HasTavilyKey,
                From = reqFrom,
                To = reqTo,
                PeriodDays = reqPeriodDays,
                LeadTimeDays = 5,
                History = historyTurns,
                PageContext = activeCtx
            };

            var res = await _apiClient.AnalystChatAsync(req);
            if (!res.Success || res.Data is null)
            {
                AddAssistantMessage(LocalAiFallbackHelper.BuildOfflineCard(q, res.Error), string.Empty, "Fallback Lokal");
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
            Serilog.Log.Warning(ex, "AiCopilotDrawerViewModel.SendMessageAsync fell back to local helper");
            AddAssistantMessage(LocalAiFallbackHelper.BuildOfflineCard(q, ex.Message), string.Empty, "Offline");
        }
        finally
        {
            IsBusy = false;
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
        PersistActiveSessionMerged();
    }

    private void PersistActiveSessionMerged()
    {
        // Upsert ke penyimpanan bersama agar tidak menimpa sesi dari halaman Asisten AI utama
        var all = _historyStore.LoadSessions();
        var existingIdx = all.FindIndex(s => s.Id == _activeSession.Id);
        if (existingIdx >= 0)
            all[existingIdx] = _activeSession;
        else
            all.Insert(0, _activeSession);
        _historyStore.SaveSessions(all);
        Coordinator.NotifySessionsChanged();
    }

    internal static string BuildAssistantHistorySummary(AiChatMessageRecord m)
    {
        if (m.Card is null)
            return m.Text;

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(m.Card.Title))
            parts.Add($"[{m.Card.Title}]");
        if (m.Card.Kpis is { Count: > 0 })
            parts.Add("KPI: " + string.Join(" | ", m.Card.Kpis.Take(3).Select(k => $"{k.Label}: {k.Value}")));
        if (!string.IsNullOrWhiteSpace(m.Card.VerifiedFacts))
            parts.Add(m.Card.VerifiedFacts);
        if (!string.IsNullOrWhiteSpace(m.Card.EstimatesAndProjections))
            parts.Add("Analisis: " + m.Card.EstimatesAndProjections);
        if (m.Card.TableRows is { Count: > 0 })
        {
            var rowLines = m.Card.TableRows.Take(8)
                .Select((r, idx) => $"{idx + 1}) {string.Join(" | ", r.Cells)}");
            parts.Add("Data tabel:\n" + string.Join("\n", rowLines));
        }
        if (!string.IsNullOrWhiteSpace(m.Card.Recommendation))
            parts.Add("Saran: " + m.Card.Recommendation);

        var joined = string.Join("\n", parts);
        return joined.Length > 1300 ? joined[..1300] : joined;
    }

    private static AiChatSessionRecord CreateSession() => new()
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
}

