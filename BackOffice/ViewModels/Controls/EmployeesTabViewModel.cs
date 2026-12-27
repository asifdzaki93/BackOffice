using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Pages;

namespace BackOffice.ViewModels.Controls;

public partial class EmployeesTabViewModel : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private IKasirApiClient? _api;
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EmployeeListItemDto> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private string _lastFilterSignature = string.Empty;

    public ObservableCollection<EmployeeListItemDto> Rows { get; } = [];
    public ObservableCollection<FilterOption> Roles { get; } = [new("", "Semua Jabatan")];
    public ObservableCollection<EmployeePointEntryDto> RecentPoints { get; } = [];

    [ObservableProperty] private string _kpiTotalText = "0";
    [ObservableProperty] private string _kpiActiveSubText = "0 aktif";
    [ObservableProperty] private string _kpiInactiveText = "0";
    [ObservableProperty] private string _kpiKomisiText = "0";

    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private string _sortBy = "nama";
    [ObservableProperty] private string _sortDir = "asc";
    [ObservableProperty] private FilterOption? _selectedRole;
    [ObservableProperty] private string _statusTag = "all";

    [ObservableProperty] private EmployeeListItemDto? _previewItem;
    [ObservableProperty] private bool _isPreviewOpen;
    [ObservableProperty] private string _pvNamaText = string.Empty;
    [ObservableProperty] private string _pvKodeText = string.Empty;
    [ObservableProperty] private string _pvStatusText = string.Empty;
    [ObservableProperty] private string _pvJabatanText = string.Empty;
    [ObservableProperty] private string _pvAlamatText = string.Empty;
    [ObservableProperty] private string _pvTelpText = string.Empty;
    [ObservableProperty] private string _pvEmailText = string.Empty;
    [ObservableProperty] private string _pvTglLahirText = string.Empty;
    [ObservableProperty] private string _pvKomisiText = string.Empty;
    [ObservableProperty] private string? _pvPhotoUrl;
    [ObservableProperty] private string _pvTxCountText = "0";
    [ObservableProperty] private string _pvOmzetText = "Rp 0";
    [ObservableProperty] private string _pvEstKomisiText = "Rp 0";
    [ObservableProperty] private string _pvPoinText = "0";
    [ObservableProperty] private bool _hasRecentPoints;

    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _bulkCountText = "0 karyawan dipilih";
    [ObservableProperty] private bool? _selectAllState = false;

    public bool HasNoRecentPoints => !HasRecentPoints;
    public int SelectedCount => _selectedCodes.Count;
    public List<string> GetSelectedCodes() => _selectedCodes.ToList();
    public bool IsSelected(string code) => _selectedCodes.Contains(code);

    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public EmployeesTabViewModel()
    {
        SelectedRole = Roles[0];
    }

    partial void OnHasRecentPointsChanged(bool value) => OnPropertyChanged(nameof(HasNoRecentPoints));

    public async Task LoadAsync(IKasirApiClient apiClient, string? searchQuery = null)
    {
        _api = apiClient;
        if (searchQuery is not null) SearchQuery = searchQuery;
        var sumTask = _api.GetEmployeesSummaryAsync();
        await RefreshListAsync();
        var sum = await sumTask;
        if (sum.Success && sum.Data is { } s)
        {
            KpiTotalText = s.Total.ToString("N0", IdCulture);
            KpiActiveSubText = $"{s.Aktif:N0} aktif";
            KpiInactiveText = s.Nonaktif.ToString("N0", IdCulture);
            KpiKomisiText = s.WithCommission.ToString("N0", IdCulture);

            var prev = SelectedRole?.Kode ?? string.Empty;
            Roles.Clear();
            Roles.Add(new("", "Semua Jabatan"));
            foreach (var r in s.Roles) Roles.Add(new(r, r));
            SelectedRole = Roles.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? Roles[0];
        }
    }

    public async Task RefreshListAsync()
    {
        if (_api is null) return;
        var jab = SelectedRole?.Kode;
        var filterSig = $"{SearchQuery?.Trim()}|{jab}|{StatusTag}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            ClearSelection();
        }

        var res = await _api.GetEmployeesAsync(SearchQuery, string.IsNullOrEmpty(jab) ? null : jab, StatusTag, SortBy, SortDir);
        if (!res.Success || res.Data is null) { ErrorOccurred?.Invoke(res.Error ?? "Gagal memuat data karyawan."); return; }
        Rows.Clear();
        foreach (var item in res.Data) Rows.Add(item);
        SyncSelectAllState();
    }

    public void ToggleSort(string col)
    {
        if (SortBy == col) SortDir = SortDir == "asc" ? "desc" : "asc";
        else { SortBy = col; SortDir = "asc"; }
    }

    public void ResetFilters()
    {
        SearchQuery = string.Empty;
        SelectedRole = Roles.FirstOrDefault();
        StatusTag = "all";
        SortBy = "nama";
        SortDir = "asc";
    }

    public async Task LoadPreviewAsync(EmployeeListItemDto p)
    {
        PreviewItem = p;
        IsPreviewOpen = true;
        PvNamaText = p.NamaKaryawan;
        PvKodeText = p.KodeKaryawan;
        PvStatusText = p.StatusText;
        PvJabatanText = $"Jabatan: {(string.IsNullOrWhiteSpace(p.Jabatan) ? "-" : p.Jabatan)}";
        PvAlamatText = $"{(string.IsNullOrWhiteSpace(p.Alamat) ? "-" : p.Alamat)}{(string.IsNullOrWhiteSpace(p.Kota) ? "" : $", {p.Kota}")}";
        PvTelpText = $"Telp/HP: {p.KontakText}";
        PvEmailText = $"Email: {(string.IsNullOrWhiteSpace(p.Email) ? "-" : p.Email)}";
        PvTglLahirText = $"Tgl. Lahir: {(p.TglLahir.HasValue ? p.TglLahir.Value.ToString("dd MMM yyyy", IdCulture) : "-")}";
        PvKomisiText = $"Komisi: {p.KomisiText}";
        PvPhotoUrl = p.HasGambar && _api is not null
            ? $"{_api.GetEmployeeImageUrl(p.KodeKaryawan)}?t={DateTime.Now.Ticks}"
            : null;

        await LoadDetailAsync(p.KodeKaryawan);
    }

    public async Task LoadDetailAsync(string kode)
    {
        if (_api is null) return;
        RecentPoints.Clear();
        HasRecentPoints = false;
        var det = await _api.GetEmployeeDetailAsync(kode);
        if (!det.Success || det.Data is null) return;

        var d = det.Data;
        PvTxCountText = d.TotalTransaksi.ToString("N0", IdCulture);
        PvOmzetText = $"Rp {d.TotalOmzet.ToString("N0", IdCulture)}";
        PvEstKomisiText = $"Rp {d.EstimasiKomisi.ToString("N0", IdCulture)}";
        PvPoinText = d.TotalPoinJual.ToString("N0", IdCulture);

        foreach (var pt in d.RecentPoints.Take(6)) RecentPoints.Add(pt);
        HasRecentPoints = RecentPoints.Count > 0;
    }

    public void SetItemSelected(EmployeeListItemDto item, bool isSelected)
    {
        if (isSelected)
        {
            _selectedCodes.Add(item.KodeKaryawan);
            _selectedCache[item.KodeKaryawan] = item;
        }
        else
        {
            _selectedCodes.Remove(item.KodeKaryawan);
            _selectedCache.Remove(item.KodeKaryawan);
        }
        UpdateBulkBar();
        SyncSelectAllState();
    }

    public void SelectAll(bool all)
    {
        foreach (var d in Rows)
        {
            if (all) { _selectedCodes.Add(d.KodeKaryawan); _selectedCache[d.KodeKaryawan] = d; }
            else { _selectedCodes.Remove(d.KodeKaryawan); _selectedCache.Remove(d.KodeKaryawan); }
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
        BulkCountText = $"{_selectedCodes.Count:N0} karyawan dipilih";
    }

    private void SyncSelectAllState()
    {
        if (Rows.Count == 0) { SelectAllState = false; return; }
        int cnt = Rows.Count(r => _selectedCodes.Contains(r.KodeKaryawan));
        SelectAllState = cnt == 0 ? false : cnt == Rows.Count ? true : null;
    }

    public async Task<bool> SaveEmployeeAsync(UpsertEmployeeRequest req, string? pendingPhotoPath, bool removePhoto)
    {
        if (_api is null) return false;
        var res = await _api.UpsertEmployeeAsync(req);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan karyawan."); return false; }
        if (!string.IsNullOrWhiteSpace(pendingPhotoPath))
            await _api.UploadEmployeeImageAsync(req.KodeKaryawan, pendingPhotoPath);
        else if (removePhoto)
            await _api.DeleteEmployeeImageAsync(req.KodeKaryawan);
        StatusChanged?.Invoke($"Karyawan {req.KodeKaryawan} tersimpan (USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> AdjustPointsAsync(decimal jml, string uraian)
    {
        if (PreviewItem is null || _api is null) return false;
        var res = await _api.AdjustEmployeePointsAsync(PreviewItem.KodeKaryawan, new EmployeePointAdjustRequest
        {
            Jml = jml,
            Uraian = string.IsNullOrWhiteSpace(uraian) ? "Koreksi Manual Poin" : uraian.Trim()
        });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menyimpan poin jual."); return false; }
        StatusChanged?.Invoke($"Poin jual {PreviewItem.KodeKaryawan} diperbarui (USR_LOG).");
        await LoadDetailAsync(PreviewItem.KodeKaryawan);
        return true;
    }

    public async Task<bool> ResetPointsAsync(List<string> codes, string alasan)
    {
        if (_api is null || codes.Count == 0) return false;
        var res = await _api.ResetEmployeePointsAsync(new ResetPointsRequest { Codes = codes, Alasan = alasan });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mereset poin jual."); return false; }
        StatusChanged?.Invoke(codes.Count == 1
            ? $"Poin jual {codes[0]} direset (USR_LOG)."
            : $"Poin jual {res.Data?.Affected ?? 0} karyawan direset (USR_LOG).");
        ClearSelection();
        if (PreviewItem is not null) await LoadDetailAsync(PreviewItem.KodeKaryawan);
        return true;
    }

    public async Task<bool> DeletePreviewAsync()
    {
        if (PreviewItem is null || _api is null) return false;
        var kode = PreviewItem.KodeKaryawan;
        var res = await _api.DeleteEmployeeAsync(kode);
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus karyawan."); return false; }
        IsPreviewOpen = false;
        StatusChanged?.Invoke($"Karyawan {kode} diproses (USR_LOG).");
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkUpdateCommissionAsync(string jnsKomisi, decimal komisi)
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkEmployeeCommissionAsync(new EmployeeBulkCommissionRequest
        {
            Codes = _selectedCodes.ToList(),
            JnsKomisi = jnsKomisi,
            Komisi = komisi
        });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal mengubah komisi massal."); return false; }
        StatusChanged?.Invoke($"Komisi {res.Data?.Affected ?? 0} karyawan diperbarui (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkSetStatusAsync(bool aktif)
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkEmployeeStatusAsync(new PartnerBulkStatusRequest { Codes = _selectedCodes.ToList(), Aktif = aktif });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? (aktif ? "Gagal mengaktifkan massal." : "Gagal menonaktifkan massal.")); return false; }
        StatusChanged?.Invoke($"{res.Data?.Affected ?? 0} karyawan {(aktif ? "diaktifkan" : "dinonaktifkan")} (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task<bool> BulkDeleteAsync()
    {
        if (_api is null || _selectedCodes.Count == 0) return false;
        var res = await _api.BulkDeleteEmployeesAsync(new PartnerBulkDeleteRequest { Codes = _selectedCodes.ToList() });
        if (!res.Success) { ErrorOccurred?.Invoke(res.Error ?? "Gagal menghapus massal."); return false; }
        StatusChanged?.Invoke($"Selesai: {res.Data?.Deleted ?? 0} dihapus, {res.Data?.Deactivated ?? 0} dinonaktifkan (USR_LOG).");
        ClearSelection();
        await LoadAsync(_api, SearchQuery);
        return true;
    }

    public async Task ExportCsvAsync()
    {
        if (_selectedCodes.Count == 0) return;
        var sb = new StringBuilder("Kode,Nama,Jabatan,Kota,Telp,HP,Email,Jenis Komisi,Komisi %,Status\n");
        foreach (var k in _selectedCache.Values)
            sb.AppendLine($"\"{k.KodeKaryawan}\",\"{k.NamaKaryawan}\",\"{k.Jabatan}\",\"{k.Kota}\",\"{k.NoTlp}\",\"{k.NoHp}\",\"{k.Email}\",\"{k.JnsKomisi}\",{k.Komisi},{k.StatusText}");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"karyawan_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), Encoding.UTF8);
        StatusChanged?.Invoke($"CSV disimpan: {path}");
    }
}
