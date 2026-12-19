using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

namespace WinUI3Template.ViewModels.Pages;

public sealed record FilterOption(string Kode, string Nama, string? ParentKode = null)
{
    public override string ToString() => Nama;
}

public sealed record MasterRowModel(
    string Kode,
    string Nama,
    string Info1,
    string Info2,
    string Info3,
    string Status,
    DataRowItem? Raw = null);

public partial class MasterPageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private string _searchQuery = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedStockOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedDivisiOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedKelompokOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private bool _includeInactive;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedSortOptionItem;
    [ObservableProperty] private string _selectedRefEntity = "divisions";
    [ObservableProperty] private bool _isKaryawanMode = true;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private int _currentPage = 1;
    [ObservableProperty] private int _totalPages = 1;
    [ObservableProperty] private int _totalItems;
    [ObservableProperty] private string _pageInfoText = "Halaman 1 dari 1";
    [ObservableProperty] private string _subtitleText = "Kelola katalog produk & master data";
    [ObservableProperty] private string _userLabel = "Admin";
    [ObservableProperty] private string _sortColumn = "nama";
    [ObservableProperty] private bool _sortDescending;
    [ObservableProperty] private string _genericSortColumn = "col2";
    [ObservableProperty] private bool _genericSortDescending;

    // Master-Detail Panel Produk
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private bool _isNewItem;
    [ObservableProperty] private string _editKode = string.Empty;
    [ObservableProperty] private string _editNama = string.Empty;
    [ObservableProperty] private string _editBarcode = string.Empty;
    [ObservableProperty] private string _editDivisi = string.Empty;
    [ObservableProperty] private string _editSatuan = "PCS";
    [ObservableProperty] private double _editHrgBeli;
    [ObservableProperty] private double _editHrgJual;
    [ObservableProperty] private double _editStokMin;
    [ObservableProperty] private double _editStokAkhir;
    [ObservableProperty] private bool _editAktif = true;
    [ObservableProperty] private string? _editImageUrl;
    [ObservableProperty] private bool _isLowStockWarning;

    [ObservableProperty]
    private IncrementalLoadingCollection<ItemDto>? _items;
    public ObservableCollection<MasterRowModel> Rows { get; } = [];
    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> FilteredGroups { get; } = [new("", "Semua Kelompok")];
    public IReadOnlyList<FilterOption> StockOptions { get; } =
    [
        new("all", "Semua Stok"),
        new("low", "Stok Kritis"),
        new("zero", "Stok Habis"),
        new("over", "Over Stok"),
        new("expiring", "Kadaluarsa")
    ];
    public IReadOnlyList<FilterOption> SortOptions { get; } =
    [
        new("nama_asc", "Nama (A-Z)"),
        new("nama_desc", "Nama (Z-A)"),
        new("stok_asc", "Stok Terendah"),
        new("stok_desc", "Stok Tertinggi"),
        new("harga_asc", "Harga Termurah"),
        new("harga_desc", "Harga Termahal"),
        new("kode_asc", "Kode / SKU")
    ];

    private readonly List<FilterOption> _allGroups = [];
    private CancellationTokenSource? _itemsCts;
    private bool _filtersLoaded;
    private bool _isUpdatingFilters;

    public bool HasActiveFilters =>
        !string.IsNullOrEmpty(SelectedDivisiOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedKelompokOption?.Kode) ||
        (SelectedStockOption?.Kode ?? "all") != "all" ||
        IncludeInactive ||
        (SelectedSortOptionItem?.Kode ?? "nama_asc") != "nama_asc" ||
        !string.IsNullOrWhiteSpace(SearchQuery);

    public bool CanItems => _sessionService.HasMenuAccess("MN0066");
    public bool CanSuppliers => _sessionService.HasMenuAccess("MN0067");
    public bool CanCustomers => _sessionService.HasMenuAccess("MN0068");
    public bool CanEmployeesOrServices => _sessionService.HasAnyMenuAccess("MN0069", "MN0070");
    public bool CanReferences => _sessionService.HasAnyMenuAccess("MN0071", "MN0072", "MN0073", "MN0074", "MN0075", "MN0076", "MN0077");

    public bool IsItemsTab => SelectedTabIndex == 0;
    public bool IsGenericTab => SelectedTabIndex > 0;
    public bool IsEmployeesTab => SelectedTabIndex == 3;
    public bool IsReferencesTab => SelectedTabIndex == 4;

    public MasterPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isUpdatingFilters = true;
        SelectedDivisiOption = Divisions[0];
        SelectedKelompokOption = FilteredGroups[0];
        SelectedStockOption = StockOptions[0];
        SelectedSortOptionItem = SortOptions[0];
        _isUpdatingFilters = false;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        IsDetailOpen = false;
        OnPropertyChanged(nameof(IsItemsTab));
        OnPropertyChanged(nameof(IsGenericTab));
        OnPropertyChanged(nameof(IsEmployeesTab));
        OnPropertyChanged(nameof(IsReferencesTab));
        CurrentPage = 1;
        _ = LoadAsync();
    }

    partial void OnSelectedRefEntityChanged(string value)
    {
        if (IsReferencesTab) _ = LoadAsync();
    }

    partial void OnIsKaryawanModeChanged(bool value)
    {
        if (IsEmployeesTab) _ = LoadAsync();
    }

    partial void OnSelectedDivisiOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _isUpdatingFilters = true;
        try
        {
            RebuildFilteredGroups(value.Kode);
        }
        finally
        {
            _isUpdatingFilters = false;
        }
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedKelompokOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedStockOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedSortOptionItemChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        (SortColumn, SortDescending) = value.Kode switch
        {
            "nama_desc" => ("nama", true),
            "stok_asc" => ("stok", false),
            "stok_desc" => ("stok", true),
            "harga_asc" => ("harga", false),
            "harga_desc" => ("harga", true),
            "kode_asc" => ("kode", false),
            _ => ("nama", false)
        };
        _ = ReloadItemsFromFilterAsync();
    }

    [RelayCommand]
    private async Task SortItemsByAsync(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "stok" or "harga";
        }

        // Sinkronkan dropdown Urutkan bila cocok dengan preset
        var presetKode = (SortColumn, SortDescending) switch
        {
            ("nama", false) => "nama_asc",
            ("nama", true) => "nama_desc",
            ("stok", false) => "stok_asc",
            ("stok", true) => "stok_desc",
            ("harga", false) => "harga_asc",
            ("harga", true) => "harga_desc",
            ("kode", false) => "kode_asc",
            _ => null
        };
        if (presetKode is not null)
        {
            var match = SortOptions.FirstOrDefault(o => o.Kode == presetKode);
            if (match is not null)
            {
                _isUpdatingFilters = true;
                try { SelectedSortOptionItem = match; }
                finally { _isUpdatingFilters = false; }
            }
        }

        await ReloadItemsFromFilterAsync();
    }

    [RelayCommand]
    private void SortGenericBy(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(GenericSortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            GenericSortDescending = !GenericSortDescending;
        else
        {
            GenericSortColumn = columnKey;
            GenericSortDescending = false;
        }

        Func<MasterRowModel, string?> selector = GenericSortColumn switch
        {
            "col1" => r => r.Kode,
            "col2" => r => r.Nama,
            "col3" => r => r.Info1,
            "col4" => r => r.Info3,
            _ => r => r.Nama
        };
        var sorted = NaturalSortHelper.Sort(Rows.ToList(), selector, GenericSortDescending);
        Rows.Clear();
        foreach (var item in sorted)
            Rows.Add(item);
    }

    partial void OnIncludeInactiveChanged(bool value)
    {
        if (_isUpdatingFilters) return;
        _ = ReloadItemsFromFilterAsync();
    }

    private void RebuildFilteredGroups(string? divisiKode = null)
    {
        var currentKode = SelectedKelompokOption?.Kode ?? string.Empty;
        var activeDiv = divisiKode ?? SelectedDivisiOption?.Kode ?? string.Empty;

        FilteredGroups.Clear();
        var allOpt = new FilterOption("", "Semua Kelompok");
        FilteredGroups.Add(allOpt);

        var matches = string.IsNullOrEmpty(activeDiv)
            ? _allGroups
            : _allGroups.Where(g => string.Equals(g.ParentKode, activeDiv, StringComparison.OrdinalIgnoreCase));

        foreach (var g in matches)
            FilteredGroups.Add(g);

        var kept = !string.IsNullOrEmpty(currentKode)
            ? FilteredGroups.FirstOrDefault(g => string.Equals(g.Kode, currentKode, StringComparison.OrdinalIgnoreCase))
            : null;
        SelectedKelompokOption = kept ?? allOpt;
    }

    private async Task ReloadItemsFromFilterAsync()
    {
        if (!IsItemsTab) return;
        CurrentPage = 1;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;
        try
        {
            await LoadItemsAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        _isUpdatingFilters = true;
        try
        {
            SearchQuery = string.Empty;
            SelectedDivisiOption = Divisions[0];
            RebuildFilteredGroups(string.Empty);
            SelectedKelompokOption = FilteredGroups[0];
            SelectedStockOption = StockOptions[0];
            IncludeInactive = false;
            SelectedSortOptionItem = SortOptions[0];
        }
        finally
        {
            _isUpdatingFilters = false;
        }
        await ReloadItemsFromFilterAsync();
    }

    private async Task EnsureFilterOptionsLoadedAsync()
    {
        if (_filtersLoaded) return;

        var divTask = _apiClient.GetRowsAsync("/api/master/divisions");
        var grpTask = _apiClient.GetRowsAsync("/api/master/groups");
        await Task.WhenAll(divTask, grpTask);

        _isUpdatingFilters = true;
        try
        {
            if (divTask.Result.Success && divTask.Result.Data is not null)
            {
                var prevDiv = SelectedDivisiOption?.Kode ?? string.Empty;
                Divisions.Clear();
                var allDiv = new FilterOption("", "Semua Divisi");
                Divisions.Add(allDiv);
                foreach (var r in divTask.Result.Data)
                {
                    var kode = r.GetString("KODE_DIVISI").Trim();
                    var nama = r.GetString("NAMA_DIVISI").Trim();
                    if (!string.IsNullOrEmpty(kode))
                        Divisions.Add(new(kode, string.IsNullOrEmpty(nama) ? kode : nama));
                }
                SelectedDivisiOption = Divisions.FirstOrDefault(d => string.Equals(d.Kode, prevDiv, StringComparison.OrdinalIgnoreCase)) ?? allDiv;
            }

            if (grpTask.Result.Success && grpTask.Result.Data is not null)
            {
                _allGroups.Clear();
                foreach (var r in grpTask.Result.Data)
                {
                    var kode = r.GetString("KODE_KELOMPOK").Trim();
                    var nama = r.GetString("NAMA_KELOMPOK").Trim();
                    var div = r.GetString("KODE_DIVISI").Trim();
                    if (!string.IsNullOrEmpty(kode))
                        _allGroups.Add(new(kode, string.IsNullOrEmpty(nama) ? kode : nama, div));
                }
                RebuildFilteredGroups();
            }

            if (divTask.Result.Success && grpTask.Result.Success)
                _filtersLoaded = true;
        }
        finally
        {
            _isUpdatingFilters = false;
        }
    }

    public void OpenNewItemDetail()
    {
        IsNewItem = true;
        EditKode = string.Empty;
        EditNama = string.Empty;
        EditBarcode = string.Empty;
        EditDivisi = string.Empty;
        EditSatuan = "PCS";
        EditHrgBeli = 0;
        EditHrgJual = 0;
        EditStokMin = 0;
        EditStokAkhir = 0;
        EditAktif = true;
        EditImageUrl = null;
        IsLowStockWarning = false;
        IsDetailOpen = true;
    }

    public void OpenEditItemDetail(ItemDto item)
    {
        IsNewItem = false;
        EditKode = item.KodeBarang;
        EditNama = item.NamaBarang;
        EditBarcode = item.Barcode ?? string.Empty;
        EditDivisi = item.Divisi ?? string.Empty;
        EditSatuan = item.Satuan ?? "PCS";
        EditHrgBeli = (double)item.HrgBeli;
        EditHrgJual = (double)item.HrgJual;
        EditStokMin = (double)item.StokMin;
        EditStokAkhir = (double)item.StokAkhir;
        EditAktif = item.Aktif == 1;
        EditImageUrl = _apiClient.GetItemImageUrl(item.KodeBarang);
        IsLowStockWarning = item.StokAkhir <= item.StokMin;
        IsDetailOpen = true;
    }

    [RelayCommand]
    private void CloseDetail() => IsDetailOpen = false;

    [RelayCommand]
    private async Task SaveDetailItemAsync()
    {
        if (string.IsNullOrWhiteSpace(EditKode))
        {
            ErrorMessage = "Kode barang wajib diisi.";
            return;
        }

        var ok = await SaveItemAsync(new UpsertItemRequest
        {
            KodeBarang = EditKode.Trim(),
            NamaBarang = EditNama.Trim(),
            Barcode = EditBarcode.Trim(),
            Divisi = EditDivisi.Trim(),
            Satuan = EditSatuan.Trim(),
            HrgBeli = double.IsNaN(EditHrgBeli) ? 0 : (decimal)EditHrgBeli,
            HrgJual = double.IsNaN(EditHrgJual) ? 0 : (decimal)EditHrgJual,
            StokMin = double.IsNaN(EditStokMin) ? 0 : (decimal)EditStokMin,
            Aktif = EditAktif ? 1 : 0
        });
        if (ok) IsDetailOpen = false;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;

        try
        {
            switch (SelectedTabIndex)
            {
                case 0: await LoadItemsAsync(); break;
                case 1: await LoadSuppliersAsync(); break;
                case 2: await LoadCustomersAsync(); break;
                case 3: await LoadEmployeesOrServicesAsync(); break;
                case 4: await LoadReferencesAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task PrevPageAsync()
    {
        if (CurrentPage <= 1) return;
        CurrentPage--;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NextPageAsync()
    {
        if (CurrentPage >= TotalPages) return;
        CurrentPage++;
        await LoadAsync();
    }

    private async Task LoadItemsAsync()
    {
        _itemsCts?.Cancel();
        _itemsCts?.Dispose();
        var cts = new CancellationTokenSource();
        _itemsCts = cts;
        var ct = cts.Token;

        await EnsureFilterOptionsLoadedAsync();
        if (ct.IsCancellationRequested) return;

        var divisiKode = SelectedDivisiOption?.Kode;
        var kelompokKode = SelectedKelompokOption?.Kode;
        var stockStatus = SelectedStockOption?.Kode ?? "all";
        var sortBy = string.IsNullOrWhiteSpace(SortColumn) ? "nama" : SortColumn;
        var sortDir = SortDescending ? "desc" : "asc";

        var collection = new IncrementalLoadingCollection<ItemDto>(async (page, limit) =>
        {
            var res = await _apiClient.GetItemsAsync(
                query: SearchQuery,
                page: page,
                limit: limit,
                includeInactive: IncludeInactive,
                divisi: string.IsNullOrWhiteSpace(divisiKode) ? null : divisiKode,
                kelompok: string.IsNullOrWhiteSpace(kelompokKode) ? null : kelompokKode,
                stockStatus: stockStatus,
                sortBy: sortBy,
                sortDir: sortDir,
                ct: ct);

            if (ct.IsCancellationRequested)
                return ([], false);

            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat data barang.";
                return ([], false);
            }

            TotalPages = Math.Max(1, res.Meta?.TotalPages ?? 1);
            TotalItems = res.Meta?.Total ?? res.Data.Count;
            CurrentPage = page;
            PageInfoText = $"Menampilkan bertahap · Total {TotalItems:N0} item";
            SubtitleText = $"Total: {TotalItems:N0} item";
            return (res.Data, res.Meta?.HasMore == true);
        }, pageSize: 25);

        try
        {
            await collection.LoadMoreItemsAsync(25);
            if (!ct.IsCancellationRequested)
                Items = collection;
        }
        catch (OperationCanceledException)
        {
            // Diabaikan ketika pengguna mengganti filter sebelum pemuatan selesai.
        }
    }

    private async Task LoadSuppliersAsync()
    {
        var q = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"?q={Uri.EscapeDataString(SearchQuery.Trim())}";
        var res = await _apiClient.GetRowsAsync($"/api/master/suppliers{q}");
        Rows.Clear();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                Rows.Add(new MasterRowModel(
                    r.GetString("KODE_PEMASOK"),
                    r.GetString("NAMA_PEMASOK"),
                    r.GetString("ALAMAT"),
                    r.GetString("KOTA"),
                    r.GetString("NO_HP"),
                    r.GetInt("AKTIF") == 1 ? "Aktif" : "Nonaktif",
                    r));
            }
            SubtitleText = $"Total: {Rows.Count:N0} pemasok";
        }
        else ErrorMessage = res.Error ?? "Gagal memuat data pemasok.";
    }

    private async Task LoadCustomersAsync()
    {
        var q = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"?q={Uri.EscapeDataString(SearchQuery.Trim())}";
        var res = await _apiClient.GetRowsAsync($"/api/master/customers{q}");
        Rows.Clear();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                Rows.Add(new MasterRowModel(
                    r.GetString("KODE_PELANGGAN"),
                    r.GetString("NAMA_PELANGGAN"),
                    r.GetString("ALAMAT"),
                    $"Level {r.GetInt("PLEVEL")}",
                    r.GetString("NO_HP"),
                    r.GetInt("AKTIF") == 1 ? "Aktif" : "Nonaktif",
                    r));
            }
            SubtitleText = $"Total: {Rows.Count:N0} pelanggan";
        }
        else ErrorMessage = res.Error ?? "Gagal memuat data pelanggan.";
    }

    private async Task LoadEmployeesOrServicesAsync()
    {
        var endpoint = IsKaryawanMode ? "/api/master/employees" : "/api/master/services";
        var res = await _apiClient.GetRowsAsync(endpoint);
        Rows.Clear();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                if (IsKaryawanMode)
                {
                    Rows.Add(new MasterRowModel(
                        r.GetString("KODE_KARYAWAN"),
                        r.GetString("NAMA_KARYAWAN"),
                        r.GetString("JABATAN"),
                        r.GetString("NO_HP"),
                        "-",
                        "Aktif",
                        r));
                }
                else
                {
                    Rows.Add(new MasterRowModel(
                        r.GetString("KODE_SERVICE"),
                        r.GetString("NAMA_SERVICE"),
                        $"Rp {r.GetDecimal("BIAYA").ToString("N0", IdCulture)}",
                        "-",
                        "-",
                        "Aktif",
                        r));
                }
            }
            SubtitleText = $"Total: {Rows.Count:N0} data";
        }
        else ErrorMessage = res.Error ?? "Gagal memuat data.";
    }

    private async Task LoadReferencesAsync()
    {
        var res = await _apiClient.GetRowsAsync($"/api/master/{SelectedRefEntity}");
        Rows.Clear();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                var kode = SelectedRefEntity switch
                {
                    "divisions" => r.GetString("KODE_DIVISI"),
                    "groups" => r.GetString("KODE_KELOMPOK"),
                    "units" => r.GetString("KODE_SATUAN"),
                    "warehouses" => r.GetString("KODE_GUDANG"),
                    "racks" => r.GetString("KODE_RAK"),
                    "banks" => r.GetString("KODE_BANK"),
                    "branches" => r.GetString("KODE_CABANG"),
                    _ => "-"
                };
                var nama = SelectedRefEntity switch
                {
                    "divisions" => r.GetString("NAMA_DIVISI"),
                    "groups" => r.GetString("NAMA_KELOMPOK"),
                    "units" => r.GetString("NAMA_SATUAN"),
                    "warehouses" => r.GetString("NAMA_GUDANG"),
                    "racks" => r.GetString("NAMA_RAK"),
                    "banks" => r.GetString("NAMA_BANK"),
                    "branches" => r.GetString("NAMA_CABANG"),
                    _ => "-"
                };
                var extra = SelectedRefEntity == "groups" ? r.GetString("KODE_DIVISI") : "-";
                Rows.Add(new MasterRowModel(kode, nama, extra, "-", "-", "Aktif", r));
            }
            SubtitleText = $"Total: {Rows.Count:N0} referensi";
        }
        else ErrorMessage = res.Error ?? "Gagal memuat data referensi.";
    }

    public async Task<bool> SaveItemAsync(UpsertItemRequest req)
    {
        var res = await _apiClient.UpsertItemAsync(req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan barang."; return false; }
        StatusMessage = $"Produk {req.KodeBarang} berhasil disimpan.";
        await LoadItemsAsync();
        return true;
    }

    public async Task<bool> DeleteItemAsync(string kode)
    {
        var res = await _apiClient.DeleteItemAsync(kode);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus barang."; return false; }
        StatusMessage = $"Produk {kode} dihapus / dinonaktifkan.";
        IsDetailOpen = false;
        await LoadItemsAsync();
        return true;
    }

    public async Task<bool> SaveGenericAsync(string endpoint, object payload, string label)
    {
        var res = await _apiClient.PostAsync(endpoint, payload);
        if (!res.Success) { ErrorMessage = res.Error ?? $"Gagal menyimpan {label}."; return false; }
        StatusMessage = $"{label} disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteGenericAsync(string endpoint, string label)
    {
        var res = await _apiClient.DeleteAsync(endpoint);
        if (!res.Success) { ErrorMessage = res.Error ?? $"Gagal menghapus {label}."; return false; }
        StatusMessage = $"{label} dihapus / dinonaktifkan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveItemPricingAsync(string kode, ItemPricingRequest req)
    {
        var res = await _apiClient.UpdateItemPricingAsync(kode, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan harga bertingkat."; return false; }
        StatusMessage = $"Harga bertingkat {kode} diperbarui.";
        return true;
    }

    public async Task<bool> AddItemUnitAsync(string kode, UnitConversionRequest req)
    {
        var res = await _apiClient.AddItemUnitAsync(kode, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan konversi satuan."; return false; }
        StatusMessage = $"Satuan {req.KodeSatuan} ditambahkan ke {kode}.";
        return true;
    }

    public async Task<bool> UploadItemImageAsync(string kode, string filePath)
    {
        var res = await _apiClient.UploadItemImageAsync(kode, filePath);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mengunggah gambar."; return false; }
        StatusMessage = $"Foto produk {kode} diperbarui.";
        EditImageUrl = _apiClient.GetItemImageUrl(kode) + $"?t={DateTime.Now.Ticks}";
        await LoadItemsAsync();
        return true;
    }
}
