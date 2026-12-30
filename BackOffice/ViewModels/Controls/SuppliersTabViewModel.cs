using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.ViewModels.Controls;

public partial class SuppliersTabViewModel : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SupplierListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private string _lastFilterSignature = string.Empty;

    public ObservableCollection<SupplierListItemDto> Rows { get; } = [];
    public ObservableCollection<FilterOption> Cities { get; } = [new("", "Semua Kota")];
    public ObservableCollection<SupplierRecentTxDto> PreviewRecentTransactions { get; } = [];

    [ObservableProperty] private string _kpiTotalText = "0";
    [ObservableProperty] private string _kpiActiveSubText = "0 aktif";
    [ObservableProperty] private string _kpiDebtCountText = "0";
    [ObservableProperty] private string _kpiTotalHutangText = "Rp 0";
    [ObservableProperty] private string _kpiTotalLimitSubText = "Limit: Rp 0";
    [ObservableProperty] private string _kpiTotalSkuText = "0";
    [ObservableProperty] private string _kpiCitySubText = "0 kota";

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _sortBy = "nama";
    [ObservableProperty] private string _sortDir = "asc";
    [ObservableProperty] private FilterOption? _selectedCity;
    [ObservableProperty] private string _statusTag = "all";
    [ObservableProperty] private string _debtTag = "all";

    [ObservableProperty] private SupplierListItemDto? _previewItem;
    [ObservableProperty] private bool _isPreviewOpen;
    [ObservableProperty] private string _pvNamaText = string.Empty;
    [ObservableProperty] private string _pvKodeText = string.Empty;
    [ObservableProperty] private string _pvStatusText = string.Empty;
    [ObservableProperty] private string _pvAlamatText = string.Empty;
    [ObservableProperty] private string _pvKotaText = string.Empty;
    [ObservableProperty] private string _pvTelpText = string.Empty;
    [ObservableProperty] private string _pvEmailText = string.Empty;
    [ObservableProperty] private string _pvTglLahirText = string.Empty;
    [ObservableProperty] private string _pvSkuText = string.Empty;
    [ObservableProperty] private string _pvPoText = string.Empty;
    [ObservableProperty] private string _pvLimitText = string.Empty;
    [ObservableProperty] private string _pvHutangText = string.Empty;
    [ObservableProperty] private string _pvLastTxText = string.Empty;
    [ObservableProperty] private bool _hasRecentTransactions;

    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _bulkCountText = "0 pemasok dipilih";
    [ObservableProperty] private bool? _selectAllState = false;

    public bool HasNoRecentTransactions => !HasRecentTransactions;
    public int SelectedCount => _selectedCodes.Count;
    public List<string> GetSelectedCodes() => _selectedCodes.ToList();
    public bool IsSelected(string code) => _selectedCodes.Contains(code);

    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public SuppliersTabViewModel()
    {
        SelectedCity = Cities[0];
    }

    partial void OnHasRecentTransactionsChanged(bool value) => OnPropertyChanged(nameof(HasNoRecentTransactions));

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) SearchQuery = searchQuery;

        var summaryTask = _api.GetSuppliersSummaryAsync();
        await RefreshListAsync();

        var sum = await summaryTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText = $"{s.Aktif:N0} aktif · {s.Nonaktif:N0} nonaktif";
            KpiDebtCountText = s.WithDebt.ToString("N0", IdCulture);
            KpiTotalHutangText = $"Rp {s.TotalHutang.ToString("N0", IdCulture)}";
            KpiTotalLimitSubText = $"Limit: Rp {s.TotalCreditLimit.ToString("N0", IdCulture)}";
            KpiTotalSkuText = s.TotalSkuSupplied.ToString("N0", IdCulture);
            KpiCitySubText = $"{s.DistinctCities:N0} kota";

            var prev = SelectedCity?.Kode ?? string.Empty;
            Cities.Clear();
            Cities.Add(new("", "Semua Kota"));
            foreach (var c in s.Cities) Cities.Add(new(c, c));
            SelectedCity = Cities.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? Cities[0];
        }
    }

    public async Task RefreshListAsync()
    {
        if (_api is null) return;
        var kota = SelectedCity?.Kode;
        var filterSig = $"{SearchQuery?.Trim()}|{kota}|{StatusTag}|{DebtTag}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelection();
        }

        var res = await _api.GetSuppliersAsync(SearchQuery, string.IsNullOrEmpty(kota) ? null : kota, StatusTag, DebtTag, SortBy, SortDir);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data pemasok."); return; }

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
            SortDir = col is "hutang" or "limit" or "sku" ? "desc" : "asc";
        }
    }

    public void ResetFilters()
    {
        SearchQuery = string.Empty;
        SelectedCity = Cities.FirstOrDefault();
        StatusTag = "all";
        DebtTag = "all";
        SortBy = "nama";
        SortDir = "asc";
    }

    public async Task LoadPreviewAsync(SupplierListItemDto item)
    {
        PreviewItem = item;
        ApplyPreview(item, null);
        if (_api is null) return;

        var det = await _api.GetSupplierDetailAsync(item.KodePemasok);
        if (det.Success && det.Data is not null)
            ApplyPreview(det.Data.Profile, det.Data.RecentTransactions);
    }

    private void ApplyPreview(SupplierListItemDto p, List<SupplierRecentTxDto>? recent)
    {
        IsPreviewOpen = true;
        PvNamaText = p.NamaPemasok;
        PvKodeText = p.KodePemasok;
        PvStatusText = p.StatusText;
        PvAlamatText = string.IsNullOrWhiteSpace(p.Alamat) ? "Alamat: -" : p.Alamat;
        PvKotaText = $"Kota: {(string.IsNullOrWhiteSpace(p.Kota) ? "-" : p.Kota)}";
        PvTelpText = $"Telp/HP: {p.KontakText}";
        PvEmailText = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvTglLahirText = $"Tgl. Lahir: {(p.TglLahir.HasValue ? p.TglLahir.Value.ToString("dd MMM yyyy", IdCulture) : "-")}";
        PvSkuText = p.SkuCount.ToString("N0", IdCulture);
        PvPoText = p.TotalPoCount.ToString("N0", IdCulture);
        PvLimitText = p.BatasKreditText;
        PvHutangText = p.SisaHutangText;
        PvLastTxText = p.TglBeliAkhir.HasValue ? p.TglBeliAkhir.Value.ToString("dd MMM yyyy", IdCulture) : "-";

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

    public void SetItemSelected(SupplierListItemDto item, bool isSelected)
    {
        if (isSelected)
        {
            _selectedCodes.Add(item.KodePemasok);
            _selectedCache[item.KodePemasok] = item;
        }
        else
        {
            _selectedCodes.Remove(item.KodePemasok);
            _selectedCache.Remove(item.KodePemasok);
        }
        UpdateBulkBar();
        SyncSelectAllState();
    }

    public void SelectAll(bool all)
    {
        foreach (var s in Rows)
        {
            if (all) { _selectedCodes.Add(s.KodePemasok); _selectedCache[s.KodePemasok] = s; }
            else { _selectedCodes.Remove(s.KodePemasok); _selectedCache.Remove(s.KodePemasok); }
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
        BulkCountText = $"{_selectedCodes.Count:N0} pemasok dipilih";
    }

    private void SyncSelectAllState()
    {
        if (Rows.Count == 0) { SelectAllState = false; return; }
        int cnt = Rows.Count(r => _selectedCodes.Contains(r.KodePemasok));
        SelectAllState = cnt == 0 ? false : cnt == Rows.Count ? true : null;
    }

    public async Task<bool> SaveSupplierAsync(UpsertSupplierRequest req)
    {
        if (_api is null) return false;
        var res = await _api.UpsertSupplierAsync(req);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan pemasok."); return false; }
        StatusChanged?.Invoke($"Pemasok {req.KodePemasok} tersimpan (tercatat di USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> DeletePreviewAsync()
    {
        if (PreviewItem is null || _api is null) return false;
        var kode = PreviewItem.KodePemasok;
        var res = await _api.DeleteSupplierAsync(kode);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus pemasok."); return false; }
        IsPreviewOpen = false;
        StatusChanged?.Invoke($"Pemasok {kode} diproses (USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkSetStatusAsync(bool aktif)
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkSupplierStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = aktif });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? (aktif ? "Gagal mengaktifkan massal." : "Gagal menonaktifkan massal.")); return false; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} pemasok {(aktif ? "diaktifkan" : "dinonaktifkan")} (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkDeleteAsync()
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkDeleteSuppliersAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memproses hapus massal."); return false; }
        StatusChanged?.Invoke($"Selesai: {res.Data?.Deleted ?? 0} dihapus, {res.Data?.Deactivated ?? 0} dinonaktifkan (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task ExportPdfAsync()
    {
        if (_api is null || _selectedCodes.Count == 0) return;
        var res = await _api.DownloadSuppliersPdfAsync(new PartnersExportPdfRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal ekspor PDF."); return; }
        CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetService<BackOffice.Contracts.Services.IPdfViewerService>()
            ?.OpenPdfBytes(res.Data, $"Pemasok Terpilih ({_selectedCodes.Count})", $"pemasok_{DateTime.Now:yyyyMMdd_HHmm}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4);
    }

    public async Task ExportCsvAsync()
    {
        var sb = new StringBuilder("Kode,Nama,Alamat,Kota,Telp,HP,Email,Batas Kredit,Sisa Hutang,SKU,Status\n");
        foreach (var s in _selectedCache.Values)
            sb.AppendLine($"\"{s.KodePemasok}\",\"{s.NamaPemasok}\",\"{s.Alamat}\",\"{s.Kota}\",\"{s.NoTlp}\",\"{s.NoHp}\",\"{s.Email}\",{s.BatasKredit},{s.SisaHutang},{s.SkuCount},{s.StatusText}");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"pemasok_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8);
        StatusChanged?.Invoke($"CSV disimpan: {path}");
    }
}

