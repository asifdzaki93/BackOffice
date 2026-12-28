using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public partial class StockAdjustmentLineVm : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly Action? _onChanged;

    [ObservableProperty] private bool _isSelected;
    [ObservableProperty] private string _divisi = "-";
    [ObservableProperty] private string _kelompok = "-";
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _satuan = "PCS";
    [ObservableProperty] private decimal _stokBuku;
    [ObservableProperty] private decimal _stokFisik;
    [ObservableProperty] private decimal _hpp;
    [ObservableProperty] private string _tglSoLalu = "-";
    [ObservableProperty] private string _tglSoAkhir = "-";

    public decimal Selisih => StokFisik - StokBuku;
    public string StokBukuText => StokBuku.ToString("0.##", IdCulture);
    public string SelisihText => (Selisih > 0 ? "+" : "") + Selisih.ToString("0.##", IdCulture);
    public string HppText => $"Rp {Hpp.ToString("N0", IdCulture)}";

    public double StokFisikDouble
    {
        get => (double)StokFisik;
        set { if (!double.IsNaN(value)) StokFisik = Math.Max(0m, (decimal)value); }
    }

    public StockAdjustmentLineVm(Action? onChanged = null) => _onChanged = onChanged;

    partial void OnStokFisikChanged(decimal value)
    {
        OnPropertyChanged(nameof(StokFisikDouble));
        OnPropertyChanged(nameof(Selisih));
        OnPropertyChanged(nameof(SelisihText));
        if (value != StokBuku && !IsSelected) IsSelected = true;
        _onChanged?.Invoke();
    }

    partial void OnIsSelectedChanged(bool value) => _onChanged?.Invoke();
}

public partial class StockAdjustmentEntryPageViewModel : ObservableRecipient
{
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private bool _lookupsLoaded;

    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> Groups { get; } = [new("", "Semua Kelompok")];
    public ObservableCollection<FilterOption> Suppliers { get; } = [new("", "Semua Pemasok")];
    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<StockAdjustmentLineVm> Lines { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    [ObservableProperty] private FilterOption? _selectedDivision;
    [ObservableProperty] private FilterOption? _selectedGroup;
    [ObservableProperty] private FilterOption? _selectedSupplier;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _useDateFilter;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-29);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty] private string _keterangan = "Stock Opname / Penyesuaian Stok";
    [ObservableProperty] private bool _selectAllChecked;
    [ObservableProperty] private string _summaryText = "0 item dipilih";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionSummaryText))]
    private int _selectedCount;

    public bool HasSelection => SelectedCount > 0;
    public string SelectionSummaryText => $"{SelectedCount:N0} barang dipilih";

    public bool IsNotBusy => !IsBusy;
    public bool HasLines => Lines.Count > 0;
    public bool IsEmpty => Lines.Count == 0;

    public StockAdjustmentEntryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    public async Task InitializeAsync()
    {
        if (!_lookupsLoaded)
        {
            _lookupsLoaded = true;
            var lkpTask = _apiClient.GetMasterLookupsAsync();
            var whTask = _apiClient.GetRowsAsync("/api/master/warehouses");
            await Task.WhenAll(lkpTask, whTask);

            if (lkpTask.Result.Success && lkpTask.Result.Data is not null)
            {
                Divisions.Clear(); Divisions.Add(new("", "Semua Divisi"));
                foreach (var d in lkpTask.Result.Data.Divisions)
                    if (!string.IsNullOrWhiteSpace(d.Kode)) Divisions.Add(new(d.Kode, string.IsNullOrWhiteSpace(d.Nama) ? d.Kode : d.Nama));

                Groups.Clear(); Groups.Add(new("", "Semua Kelompok"));
                foreach (var g in lkpTask.Result.Data.Groups)
                    if (!string.IsNullOrWhiteSpace(g.Kode)) Groups.Add(new(g.Kode, string.IsNullOrWhiteSpace(g.Nama) ? g.Kode : g.Nama));

                Suppliers.Clear(); Suppliers.Add(new("", "Semua Pemasok"));
                foreach (var s in lkpTask.Result.Data.Suppliers)
                    if (!string.IsNullOrWhiteSpace(s.Kode)) Suppliers.Add(new(s.Kode, string.IsNullOrWhiteSpace(s.Nama) ? s.Kode : s.Nama));
            }
            SelectedDivision = Divisions.FirstOrDefault();
            SelectedGroup = Groups.FirstOrDefault();
            SelectedSupplier = Suppliers.FirstOrDefault();

            Warehouses.Clear();
            if (whTask.Result.Success && whTask.Result.Data is not null)
            {
                foreach (var w in whTask.Result.Data)
                {
                    var kd = w.GetString("KODE_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(kd)) kd = w.GetString("kodeGudang", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = w.GetString("NAMA_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(nm)) nm = w.GetString("namaGudang", kd);
                    Warehouses.Add(new FilterOption(kd, nm));
                }
            }
            if (Warehouses.Count == 0) Warehouses.Add(new FilterOption("GD01", "Gudang Utama"));
            SelectedWarehouse = Warehouses.FirstOrDefault();
        }
        await LoadItemsAsync("all");
    }

    [RelayCommand]
    public Task RefreshAsync() => LoadItemsAsync("all");

    [RelayCommand]
    public Task LoadMinusStockAsync() => LoadItemsAsync("minus");

    [RelayCommand]
    public Task LoadAlreadyOpnameAsync() => LoadItemsAsync("done");

    [RelayCommand]
    public Task LoadNotYetOpnameAsync() => LoadItemsAsync("todo");

    private async Task LoadItemsAsync(string mode)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var qs = new List<string> { "limit=150" };
            if (!string.IsNullOrWhiteSpace(SelectedDivision?.Kode)) qs.Add($"divisi={Uri.EscapeDataString(SelectedDivision.Kode)}");
            if (!string.IsNullOrWhiteSpace(SelectedGroup?.Kode)) qs.Add($"kelompok={Uri.EscapeDataString(SelectedGroup.Kode)}");
            if (!string.IsNullOrWhiteSpace(SelectedSupplier?.Kode)) qs.Add($"pemasok={Uri.EscapeDataString(SelectedSupplier.Kode)}");
            if (!string.IsNullOrWhiteSpace(SearchQuery)) qs.Add($"q={Uri.EscapeDataString(SearchQuery.Trim())}");
            if (mode == "minus") qs.Add("stockStatus=minus");

            var res = await _apiClient.GetRowsAsync($"/api/master/items?{string.Join("&", qs)}");
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? "Gagal memuat daftar barang.";
                return;
            }

            Lines.Clear();
            foreach (var r in res.Data)
            {
                var kd = r.GetString("KODE_BARANG", "");
                if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeBarang", "");
                if (string.IsNullOrWhiteSpace(kd)) continue;
                var nm = r.GetString("NAMA_BARANG", "");
                if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaBarang", kd);
                var sat = r.GetString("SATUAN", "");
                if (string.IsNullOrWhiteSpace(sat)) sat = r.GetString("satuan", "PCS");
                var stok = r.GetDecimal("STOK_AKHIR");
                if (mode == "minus" && stok >= 0m) continue;
                var tglSoRaw = r.GetString("TGLOPNAME_AKHIR", "");
                if (string.IsNullOrWhiteSpace(tglSoRaw)) tglSoRaw = r.GetString("tglOpnameAkhir", "");
                var tglSo = tglSoRaw.Split('T')[0];
                var tglSoLaluRaw = r.GetString("TGLOPNAME_LALU", "");
                if (string.IsNullOrWhiteSpace(tglSoLaluRaw)) tglSoLaluRaw = r.GetString("tglOpnameLalu", "");
                var tglSoLalu = tglSoLaluRaw.Split('T')[0];

                if (mode == "done" && (string.IsNullOrWhiteSpace(tglSo) || tglSo == "-")) continue;
                if (mode == "todo" && !string.IsNullOrWhiteSpace(tglSo) && tglSo != "-") continue;
                if (UseDateFilter)
                {
                    if (!DateTime.TryParse(tglSo, out var dtSo)) continue;
                    if (dtSo.Date < FromDate.Date || dtSo.Date > ToDate.Date) continue;
                }

                Lines.Add(new StockAdjustmentLineVm(UpdateSummary)
                {
                    Divisi = r.GetString("DIVISI", "-"),
                    Kelompok = r.GetString("KELOMPOK", "-"),
                    KodeBarang = kd,
                    NamaBarang = nm,
                    Satuan = sat,
                    StokBuku = stok,
                    StokFisik = stok,
                    Hpp = r.GetDecimal("HPP") != 0m ? r.GetDecimal("HPP") : r.GetDecimal("HRG_BELI"),
                    TglSoLalu = string.IsNullOrWhiteSpace(tglSoLalu) ? "-" : tglSoLalu,
                    TglSoAkhir = string.IsNullOrWhiteSpace(tglSo) ? "-" : tglSo
                });
            }

            OnPropertyChanged(nameof(HasLines));
            OnPropertyChanged(nameof(IsEmpty));
            UpdateSummary();
            StatusMessage = $"Menampilkan {Lines.Count} barang.";
        }
        finally { IsBusy = false; }
    }

    public void SetAllSelected(bool isSelected)
    {
        foreach (var l in Lines) l.IsSelected = isSelected;
        UpdateSummary();
    }

    [RelayCommand]
    public void ClearSelection() => SetAllSelected(false);

    [RelayCommand]
    public void SetSelectedStockToZero()
    {
        int count = 0;
        foreach (var l in Lines.Where(x => x.IsSelected))
        {
            l.StokFisik = 0m;
            count++;
        }
        StatusMessage = count > 0 ? $"{count} barang terpilih di-set stok fisik = 0." : "Pilih minimal 1 baris dulu.";
    }

    private void UpdateSummary()
    {
        int sel = Lines.Count(x => x.IsSelected);
        int changed = Lines.Count(x => x.IsSelected && x.Selisih != 0m);
        SelectedCount = sel;
        SummaryText = $"{sel} dipilih · {changed} berselisih";
    }

    public List<string> GetSelectedCodes() => Lines.Where(x => x.IsSelected).Select(x => x.KodeBarang).ToList();

    public async Task<bool> DeactivateSelectedAsync()
    {
        var codes = GetSelectedCodes();
        if (codes.Count == 0) { ErrorMessage = "Pilih minimal 1 barang dulu."; return false; }
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.PostAsync("/api/master/items/bulk-status", new { codes, aktif = false });
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menonaktifkan barang terpilih."; return false; }
            StatusMessage = $"{codes.Count} barang berhasil dinonaktifkan.";
            await LoadItemsAsync("all");
            return true;
        }
        finally { IsBusy = false; }
    }

    public async Task<bool> DeleteSelectedAsync()
    {
        var codes = GetSelectedCodes();
        if (codes.Count == 0) { ErrorMessage = "Pilih minimal 1 barang dulu."; return false; }
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.PostAsync("/api/master/items/bulk-delete", new { codes });
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus barang terpilih."; return false; }
            StatusMessage = $"{codes.Count} barang berhasil diproses (barang bertransaksi dinonaktifkan otomatis).";
            await LoadItemsAsync("all");
            return true;
        }
        finally { IsBusy = false; }
    }

    public async Task<string?> DownloadStockPdfAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var qs = new List<string>();
            if (!string.IsNullOrWhiteSpace(SelectedDivision?.Kode)) qs.Add($"divisi={Uri.EscapeDataString(SelectedDivision.Kode)}");
            if (!string.IsNullOrWhiteSpace(SelectedGroup?.Kode)) qs.Add($"kelompok={Uri.EscapeDataString(SelectedGroup.Kode)}");
            var ep = qs.Count == 0 ? "/api/reports/pdf/posisi-stok" : $"/api/reports/pdf/posisi-stok?{string.Join("&", qs)}";
            var res = await _apiClient.DownloadBytesAsync(ep);
            if (!res.Success || res.Data is null || res.Data.Length == 0)
            {
                ErrorMessage = res.Error ?? "Gagal mengunduh PDF posisi stok / SO.";
                return null;
            }
            var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
            Directory.CreateDirectory(dir);
            var path = Path.Combine(dir, $"so_stok_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
            await File.WriteAllBytesAsync(path, res.Data);
            return path;
        }
        finally { IsBusy = false; }
    }

    public async Task<(bool Success, string? Message)> SaveAsync()
    {
        var items = Lines.Where(x => x.IsSelected).ToList();
        if (items.Count == 0)
            return (false, ErrorMessage = "Pilih minimal 1 barang untuk disesuaikan.");

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var req = new StockAdjustmentRequest
            {
                KodeGudang = SelectedWarehouse?.Kode ?? "GD01",
                Keterangan = string.IsNullOrWhiteSpace(Keterangan) ? "Stock Opname / Penyesuaian Stok" : Keterangan.Trim(),
                Items = items.Select(x => new StockAdjustmentItem { KodeBarang = x.KodeBarang, StokFisik = x.StokFisik }).ToList()
            };
            var res = await _apiClient.PostAsync("/api/inventory/adjustments", req);
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menyimpan penyesuaian stok.";
                return (false, ErrorMessage);
            }
            var msg = $"Penyesuaian stok berhasil disimpan ({items.Count} barang).";
            StatusMessage = msg;
            await LoadItemsAsync("all");
            return (true, msg);
        }
        finally { IsBusy = false; }
    }
}

