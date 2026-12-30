using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.ViewModels.Controls;

public partial class CustomersTabViewModel : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, CustomerListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private string _lastFilterSignature = string.Empty;

    public ObservableCollection<CustomerListItemDto> Rows { get; } = [];
    public ObservableCollection<FilterOption> Cities { get; } = [new("", "Semua Kota")];
    public ObservableCollection<FilterOption> Levels { get; } = [new("", "Semua Level")];
    public ObservableCollection<CustomerRecentTxDto> PreviewRecentTransactions { get; } = [];

    [ObservableProperty] private string _kpiTotalText = "0";
    [ObservableProperty] private string _kpiActiveSubText = "0 aktif";
    [ObservableProperty] private string _kpiTotalPointsText = "0";
    [ObservableProperty] private string _kpiWithPointsSubText = "0 member berpoin";
    [ObservableProperty] private string _kpiExpText = "0";
    [ObservableProperty] private string _kpiExpSubText = "0 expired";
    [ObservableProperty] private string _kpiPiutangText = "Rp 0";
    [ObservableProperty] private string _kpiPiutangSubText = "0 pelanggan";

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _sortBy = "nama";
    [ObservableProperty] private string _sortDir = "asc";
    [ObservableProperty] private FilterOption? _selectedCity;
    [ObservableProperty] private FilterOption? _selectedLevel;
    [ObservableProperty] private string _memberStatusTag = "all";
    [ObservableProperty] private string _statusTag = "all";

    [ObservableProperty] private CustomerListItemDto? _previewItem;
    [ObservableProperty] private bool _isPreviewOpen;
    [ObservableProperty] private string _pvNamaText = string.Empty;
    [ObservableProperty] private string _pvKodeText = string.Empty;
    [ObservableProperty] private string _pvStatusText = string.Empty;
    [ObservableProperty] private string _pvFlagsText = string.Empty;
    [ObservableProperty] private string? _pvPhotoUrl;
    [ObservableProperty] private string _pvAlamatText = string.Empty;
    [ObservableProperty] private string _pvTelpText = string.Empty;
    [ObservableProperty] private string _pvEmailText = string.Empty;
    [ObservableProperty] private string _pvDaftarExpText = string.Empty;
    [ObservableProperty] private string _pvLevelPoinText = string.Empty;
    [ObservableProperty] private string _pvBelanjaText = string.Empty;
    [ObservableProperty] private string _pvTxCountText = string.Empty;
    [ObservableProperty] private string _pvPiutangText = string.Empty;
    [ObservableProperty] private bool _hasRecentTransactions;

    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _bulkCountText = "0 pelanggan dipilih";
    [ObservableProperty] private bool? _selectAllState = false;

    public bool HasNoRecentTransactions => !HasRecentTransactions;
    public int SelectedCount => _selectedCodes.Count;
    public List<string> GetSelectedCodes() => _selectedCodes.ToList();
    public bool IsSelected(string code) => _selectedCodes.Contains(code);

    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public CustomersTabViewModel()
    {
        SelectedCity = Cities[0];
        SelectedLevel = Levels[0];
    }

    partial void OnHasRecentTransactionsChanged(bool value) => OnPropertyChanged(nameof(HasNoRecentTransactions));

    public void AttachApi(IKasirApiClient apiClient) => _api = apiClient;

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) SearchQuery = searchQuery;

        var summaryTask = _api.GetCustomersSummaryAsync();
        await RefreshListAsync();

        var sum = await summaryTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText = $"{s.Aktif:N0} aktif · {s.Nonaktif:N0} nonaktif";
            KpiTotalPointsText = s.TotalPoints.ToString("N0", IdCulture);
            KpiWithPointsSubText = $"{s.WithPoints:N0} member berpoin";
            KpiExpText = (s.ExpiringSoon + s.Expired).ToString("N0", IdCulture);
            KpiExpSubText = $"{s.Expired:N0} expired · {s.ExpiringSoon:N0} segera";
            KpiPiutangText = $"Rp {s.TotalPiutang.ToString("N0", IdCulture)}";
            KpiPiutangSubText = $"{s.WithReceivable:N0} pelanggan";

            var prevCity = SelectedCity?.Kode ?? string.Empty;
            Cities.Clear();
            Cities.Add(new("", "Semua Kota"));
            foreach (var c in s.Cities) Cities.Add(new(c, c));
            SelectedCity = Cities.FirstOrDefault(x => string.Equals(x.Kode, prevCity, StringComparison.OrdinalIgnoreCase)) ?? Cities[0];

            var prevLvl = SelectedLevel?.Kode ?? string.Empty;
            Levels.Clear();
            Levels.Add(new("", "Semua Level"));
            foreach (var l in s.Levels) Levels.Add(new(l, l));
            SelectedLevel = Levels.FirstOrDefault(x => string.Equals(x.Kode, prevLvl, StringComparison.OrdinalIgnoreCase)) ?? Levels[0];
        }
    }

    public async Task RefreshListAsync()
    {
        if (_api is null) return;
        var kota = SelectedCity?.Kode;
        var lvl = SelectedLevel?.Kode;

        var filterSig = $"{SearchQuery?.Trim()}|{kota}|{lvl}|{MemberStatusTag}|{StatusTag}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelection();
        }

        var res = await _api.GetCustomersAsync(
            SearchQuery,
            string.IsNullOrEmpty(kota) ? null : kota,
            string.IsNullOrEmpty(lvl) ? null : lvl,
            MemberStatusTag,
            StatusTag,
            SortBy,
            SortDir);

        if (!res.Success || res.Data is null)
        {
            ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data pelanggan.");
            return;
        }

        Rows.Clear();
        foreach (var item in res.Data) Rows.Add(item);
        SyncSelectAllState();
    }

    public void ToggleSort(string col)
    {
        if (SortBy == col) SortDir = SortDir == "asc" ? "desc" : "asc";
        else
        {
            SortBy = col;
            SortDir = col is "poin" or "limit" or "belanja" ? "desc" : "asc";
        }
    }

    public void ResetFilters()
    {
        SearchQuery = string.Empty;
        SelectedCity = Cities.FirstOrDefault();
        SelectedLevel = Levels.FirstOrDefault();
        MemberStatusTag = "all";
        StatusTag = "all";
        SortBy = "nama";
        SortDir = "asc";
    }

    public async Task LoadPreviewAsync(CustomerListItemDto item)
    {
        PreviewItem = item;
        ApplyPreview(item, null);
        if (_api is null) return;

        var det = await _api.GetCustomerDetailAsync(item.KodePelanggan);
        if (det.Success && det.Data is not null)
            ApplyPreview(det.Data.Profile, det.Data.RecentTransactions);
    }

    private void ApplyPreview(CustomerListItemDto p, List<CustomerRecentTxDto>? recent)
    {
        IsPreviewOpen = true;
        PvNamaText = p.NamaPelanggan;
        PvKodeText = string.IsNullOrWhiteSpace(p.KodePelanggan2) ? p.KodePelanggan : $"{p.KodePelanggan} · BC: {p.KodePelanggan2}";
        PvStatusText = p.StatusText;

        var flags = new List<string> { p.Plevel };
        if (p.StPoin == 1) flags.Add("Aktif Poin");
        if (p.StDiskon == 1) flags.Add("Aktif Diskon");
        PvFlagsText = string.Join(" · ", flags);

        PvPhotoUrl = p.HasGambar && _api is not null
            ? $"{_api.GetCustomerImageUrl(p.KodePelanggan)}?t={DateTime.Now.Ticks}"
            : null;

        PvAlamatText = $"{(string.IsNullOrWhiteSpace(p.Alamat) ? "-" : p.Alamat)}{(string.IsNullOrWhiteSpace(p.Kota) ? "" : $", {p.Kota}")}";
        PvTelpText = $"Telp/HP: {p.KontakText}";
        PvEmailText = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvDaftarExpText = $"Daftar: {(p.TglDaftar?.ToString("dd/MM/yy") ?? "-")} · Exp: {p.ExpiredText}";
        PvLevelPoinText = $"{p.Plevel} · {p.PoinText} poin";
        PvBelanjaText = p.TotalBelanjaText;
        PvTxCountText = $"{p.TotalTransCount:N0} transaksi";
        PvPiutangText = p.SisaPiutangText;

        PreviewRecentTransactions.Clear();
        if (recent is { Count: > 0 })
        {
            foreach (var tx in recent) PreviewRecentTransactions.Add(tx);
            HasRecentTransactions = true;
        }
        else
        {
            HasRecentTransactions = false;
        }
    }

    public void SetItemSelected(CustomerListItemDto item, bool isSelected)
    {
        if (isSelected)
        {
            _selectedCodes.Add(item.KodePelanggan);
            _selectedCache[item.KodePelanggan] = item;
        }
        else
        {
            _selectedCodes.Remove(item.KodePelanggan);
            _selectedCache.Remove(item.KodePelanggan);
        }
        UpdateBulkBar();
        SyncSelectAllState();
    }

    public void SelectAll(bool all)
    {
        foreach (var c in Rows)
        {
            if (all) { _selectedCodes.Add(c.KodePelanggan); _selectedCache[c.KodePelanggan] = c; }
            else { _selectedCodes.Remove(c.KodePelanggan); _selectedCache.Remove(c.KodePelanggan); }
        }
        UpdateBulkBar();
        SyncSelectAllState();
    }

    public void ClearSelection()
    {
        _selectedCodes.Clear();
        _selectedCache.Clear();
        SelectAllState = false;
        UpdateBulkBar();
    }

    private void UpdateBulkBar()
    {
        HasSelection = _selectedCodes.Count > 0;
        BulkCountText = $"{_selectedCodes.Count:N0} pelanggan dipilih";
    }

    private void SyncSelectAllState()
    {
        if (Rows.Count == 0) { SelectAllState = false; return; }
        int cnt = Rows.Count(r => _selectedCodes.Contains(r.KodePelanggan));
        SelectAllState = cnt == 0 ? false : cnt == Rows.Count ? true : null;
    }

    public async Task<bool> SaveCustomerAsync(UpsertCustomerRequest req, string? pendingPhotoPath, bool removePhoto)
    {
        if (_api is null) return false;
        var res = await _api.UpsertCustomerAsync(req);
        if (!res.Success)
        {
            ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan pelanggan.");
            return false;
        }

        if (!string.IsNullOrWhiteSpace(pendingPhotoPath))
            await _api.UploadCustomerImageAsync(req.KodePelanggan, pendingPhotoPath);
        else if (removePhoto)
            await _api.DeleteCustomerImageAsync(req.KodePelanggan);

        StatusChanged?.Invoke($"Pelanggan {req.KodePelanggan} tersimpan (tercatat di USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> DeletePreviewAsync()
    {
        if (PreviewItem is null || _api is null) return false;
        var kode = PreviewItem.KodePelanggan;
        var res = await _api.DeleteCustomerAsync(kode);
        if (!res.Success)
        {
            ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus pelanggan.");
            return false;
        }
        IsPreviewOpen = false;
        StatusChanged?.Invoke($"Pelanggan {kode} diproses (USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task PrintMemberCardsAsync(List<string> codes)
    {
        if (_api is null || codes.Count == 0) return;
        var settings = Infrastructure.Models.BarcodePrinterSettings.Load();
        var res = await _api.DownloadMemberCardsPdfAsync(new MemberCardPdfRequest { Codes = codes, StoreName = settings.StoreName });
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal membuat PDF Kartu Member."); return; }
        CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetService<BackOffice.Contracts.Services.IPdfViewerService>()
            ?.OpenPdfBytes(res.Data, $"Kartu Member ({codes.Count})", $"kartu_member_{DateTime.Now:yyyyMMdd_HHmm}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4);
    }

    public async Task<bool> BulkUpdateOptionsAsync(CustomerBulkOptionsRequest req)
    {
        if (_api is null) return false;
        var res = await _api.BulkCustomerOptionsAsync(req);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ubah opsi member massal."); return false; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pelanggan diperbarui (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkSetStatusAsync(bool aktif)
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkCustomerStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = aktif });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? (aktif ? "Gagal mengaktifkan massal." : "Gagal menonaktifkan massal.")); return false; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pelanggan {(aktif ? "diaktifkan" : "dinonaktifkan")} (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkDeleteAsync()
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkDeleteCustomersAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memproses hapus massal."); return false; }
        StatusChanged?.Invoke($"Selesai: {res.Data?.Deleted ?? 0} dihapus, {res.Data?.Deactivated ?? 0} dinonaktifkan (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task ExportPdfAsync()
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var res = await _api.DownloadCustomersPdfAsync(new PartnersExportPdfRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ekspor PDF."); return; }
        CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetService<BackOffice.Contracts.Services.IPdfViewerService>()
            ?.OpenPdfBytes(res.Data, $"Pelanggan Terpilih ({_selectedCodes.Count})", $"pelanggan_{DateTime.Now:yyyyMMdd_HHmm}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4);
    }

    public async Task ExportCsvAsync()
    {
        var sb = new StringBuilder("Kode,Barcode,Nama,Alamat,Kota,HP,Level,Poin,Expired,Batas Kredit,Total Belanja,Piutang,Status\n");
        foreach (var c in _selectedCache.Values)
            sb.AppendLine($"\"{c.KodePelanggan}\",\"{c.KodePelanggan2}\",\"{c.NamaPelanggan}\",\"{c.Alamat}\",\"{c.Kota}\",\"{c.KontakText}\",\"{c.Plevel}\",{c.Poin},\"{c.ExpiredText}\",{c.BatasKredit},{c.TotalBelanja},{c.SisaPiutang},{c.StatusText}");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"pelanggan_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8);
        StatusChanged?.Invoke($"CSV disimpan: {path}");
    }

    public async Task<CustomerLoyaltyHistoryDto?> GetLoyaltyHistoryAsync(string kode)
    {
        if (_api is null) return null;
        var res = await _api.GetCustomerLoyaltyHistoryAsync(kode);
        if (!res.Success || res.Data is null)
        {
            ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat riwayat loyalitas.");
            return null;
        }
        return res.Data;
    }

    public async Task<bool> ExtendExpiredAsync(List<string> codes, int months)
    {
        if (_api is null || codes.Count == 0) return false;
        var res = await _api.ExtendCustomerExpiredAsync(new ExtendExpiredRequest { Codes = codes, AddMonths = months });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memperpanjang masa berlaku."); return false; }
        StatusChanged?.Invoke($"Masa berlaku {res.Data?.Affected ?? 0} pelanggan diperpanjang +{months} bulan (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> ResetPointsAsync(List<string> codes, string alasan)
    {
        if (_api is null || codes.Count == 0) return false;
        var res = await _api.ResetCustomerPointsAsync(new ResetPointsRequest { Codes = codes, Alasan = alasan });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin pelanggan."); return false; }
        StatusChanged?.Invoke(codes.Count == 1
            ? $"Poin {codes[0]} direset ke 0 (USR_LOG)."
            : $"Poin {res.Data?.Affected ?? 0} pelanggan direset ke 0 (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }
}

