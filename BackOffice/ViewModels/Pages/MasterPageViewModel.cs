using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;
using BackOffice.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record FilterOption(string Kode, string Nama, string? ParentKode = null)
{
    public override string ToString() => Nama;
}

public sealed record BundleComponentPreviewItem(
    string KodeBarang,
    string NamaBarang,
    string Satuan,
    decimal Jml,
    decimal HrgBeli,
    decimal Stok,
    decimal SubtotalHpp,
    int MaxPackages,
    bool IsBottleneck,
    string QtyText,
    string StokText,
    string SubtotalHppText,
    string StokStatus);

public sealed record MasterRowModel(
    string Kode,
    string Nama,
    string Info1,
    string Info2,
    string Info3,
    string Status,
    DataRowItem? Raw = null);

public partial class MasterPageViewModel : ObservableRecipient, IDisposable
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly INavigationService _navigationService;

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
    private FilterOption? _selectedSatuanOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedRakOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPemasokOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterCount))]
    [NotifyPropertyChangedFor(nameof(HasAdvancedFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterBadge))]
    private FilterOption? _selectedJenisOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterCount))]
    [NotifyPropertyChangedFor(nameof(HasAdvancedFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterBadge))]
    private FilterOption? _selectedKonsinyasiOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterCount))]
    [NotifyPropertyChangedFor(nameof(HasAdvancedFilters))]
    [NotifyPropertyChangedFor(nameof(AdvancedFilterBadge))]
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

    // KPI Strip
    [ObservableProperty] private string _kpiTotalSku = "0";
    [ObservableProperty] private string _kpiTotalAktifSub = "0 aktif";
    [ObservableProperty] private string _kpiLowStock = "0";
    [ObservableProperty] private string _kpiZeroStock = "0";
    [ObservableProperty] private string _kpiKonsinyasi = "0";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KpiAssetDisplayText))]
    [NotifyPropertyChangedFor(nameof(AssetToggleGlyph))]
    [NotifyPropertyChangedFor(nameof(AssetToggleTooltip))]
    private bool _showAssets;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KpiAssetDisplayText))]
    private decimal _kpiAssetHpp;
    [ObservableProperty] private string _kpiAssetSub = "Valuasi HPP aktif";

    public string KpiAssetDisplayText => ShowAssets ? $"Rp {KpiAssetHpp.ToString("N0", IdCulture)}" : "Rp ••••••••";
    public string AssetToggleGlyph => ShowAssets ? "\uED1A" : "\uE890";
    public string AssetToggleTooltip => ShowAssets ? "Sembunyikan total aset" : "Tampilkan total aset (HPP)";

    // Panel Preview Ringkas Produk
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private ItemDto? _selectedItem;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreviewImage))]
    private ImageSource? _previewImageSource;
    public bool HasPreviewImage => PreviewImageSource is not null;
    [ObservableProperty] private string _previewBarcode2 = "-";
    [ObservableProperty] private string _previewLokasi = "-";
    [ObservableProperty] private string _previewPemasok = "-";
    [ObservableProperty] private string _previewStokFlow = "-";
    [ObservableProperty] private string _previewTglBeli = "-";
    [ObservableProperty] private string _previewFlags = "-";
    [ObservableProperty] private bool _isLowStockWarning;

    // Preview Komponen Barang Gabungan
    [ObservableProperty] private bool _isPreviewBundle;
    [ObservableProperty] private bool _hasPreviewBundleComponents;
    [ObservableProperty] private bool _isPreviewBundleEmpty;
    [ObservableProperty] private string _previewBundleHeader = "Komponen Paket (0)";
    [ObservableProperty] private string _previewBundleTotalHpp = "Rp 0";
    [ObservableProperty] private string _previewBundleEstMargin = "-";
    [ObservableProperty] private string _previewBundleMaxPackages = "0 paket";
    public ObservableCollection<BundleComponentPreviewItem> PreviewBundleComponents { get; } = [];
    private int _bundleLoadVersion;

    [ObservableProperty]
    private IncrementalLoadingCollection<ItemDto>? _items;
    public ObservableCollection<MasterRowModel> Rows { get; } = [];
    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> FilteredGroups { get; } = [new("", "Semua Kelompok")];
    public IReadOnlyList<FilterOption> AllGroups => _allGroups;
    public ObservableCollection<FilterOption> Units { get; } = [new("", "Semua Satuan")];
    public ObservableCollection<FilterOption> Racks { get; } = [new("", "Semua Rak")];
    public ObservableCollection<FilterOption> Suppliers { get; } = [new("", "Semua Pemasok")];
    public IReadOnlyList<FilterOption> JenisFilterOptions { get; } =
    [
        new("all", "Semua Jenis"),
        new("Barang", "Barang"),
        new("BHP", "BHP"),
        new("Barang Gabungan", "Gabungan"),
        new("Jasa", "Jasa")
    ];
    public IReadOnlyList<FilterOption> KonsinyasiOptions { get; } =
    [
        new("all", "Semua Status Beli"),
        new("0", "Non-Konsinyasi"),
        new("1", "Konsinyasi")
    ];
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
        new("hrg_beli_desc", "Beli Tertinggi"),
        new("harga_asc", "Jual Termurah"),
        new("harga_desc", "Jual Termahal"),
        new("nilai_desc", "Nilai Stok Terbesar"),
        new("kode_asc", "PLU / Kode")
    ];

    private readonly List<FilterOption> _allGroups = [];
    private readonly Dictionary<string, string> _divisiNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _kelompokNames = new(StringComparer.OrdinalIgnoreCase);
    private CancellationTokenSource? _itemsCts;
    private bool _filtersLoaded;
    private bool _isUpdatingFilters;
    private bool _forceRefreshNext;

    public int AdvancedFilterCount =>
        ((SelectedJenisOption?.Kode ?? "all") != "all" ? 1 : 0) +
        ((SelectedKonsinyasiOption?.Kode ?? "all") != "all" ? 1 : 0) +
        (IncludeInactive ? 1 : 0);

    public void CancelPendingOperations()
    {
        try
        {
            _itemsCts?.Cancel();
            _itemsCts?.Dispose();
            _itemsCts = null;
        }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        CancelPendingOperations();
        GC.SuppressFinalize(this);
    }
    public bool HasAdvancedFilters => AdvancedFilterCount > 0;
    public string AdvancedFilterBadge => AdvancedFilterCount.ToString();

    // Multiple Select State (persisten lintas scroll/pagination, terikat ke filter aktif)
    private readonly HashSet<string> _selectedCodes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ItemDto> _selectedItemsCache = new(StringComparer.OrdinalIgnoreCase);
    private bool _isAllFilteredSelected;
    private string _lastFilterSignature = string.Empty;
    public bool IsAllFilteredSelected => _isAllFilteredSelected;
    public int SelectedCount => _selectedCodes.Count;
    public bool HasSelection => _selectedCodes.Count > 0;
    public string SelectionSummaryText => _isAllFilteredSelected
        ? $"{_selectedCodes.Count:N0} barang dipilih (semua terfilter)"
        : $"{_selectedCodes.Count:N0} barang dipilih";

    public bool IsItemSelected(string? kode) =>
        !string.IsNullOrWhiteSpace(kode) && _selectedCodes.Contains(kode.Trim());

    public void SetItemSelected(ItemDto item, bool isSelected)
    {
        var k = item.KodeBarang?.Trim();
        if (string.IsNullOrEmpty(k)) return;
        if (isSelected)
        {
            _selectedCodes.Add(k);
            _selectedItemsCache[k] = item;
        }
        else
        {
            _selectedCodes.Remove(k);
            _selectedItemsCache.Remove(k);
            _isAllFilteredSelected = false;
        }
        NotifySelectionChanged();
    }

    public async Task SetAllFilteredSelectedAsync(bool selectAll)
    {
        if (!selectAll)
        {
            ClearSelection();
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var divisiKode = SelectedDivisiOption?.Kode;
            var kelompokKode = SelectedKelompokOption?.Kode;
            var satuanKode = SelectedSatuanOption?.Kode;
            var rakKode = SelectedRakOption?.Kode;
            var pemasokKode = SelectedPemasokOption?.Kode;
            var jenisKode = SelectedJenisOption?.Kode;
            var konsiKode = SelectedKonsinyasiOption?.Kode;
            var stockStatus = SelectedStockOption?.Kode ?? "all";
            var sortBy = string.IsNullOrWhiteSpace(SortColumn) ? "nama" : SortColumn;
            var sortDir = SortDescending ? "desc" : "asc";

            var res = await _apiClient.GetAllFilteredItemsAsync(
                query: SearchQuery,
                includeInactive: IncludeInactive,
                divisi: string.IsNullOrWhiteSpace(divisiKode) ? null : divisiKode,
                kelompok: string.IsNullOrWhiteSpace(kelompokKode) ? null : kelompokKode,
                jenis: jenisKode is null or "all" ? null : jenisKode,
                konsinyasi: konsiKode is null or "all" ? null : konsiKode,
                stockStatus: stockStatus,
                sortBy: sortBy,
                sortDir: sortDir,
                satuan: string.IsNullOrWhiteSpace(satuanKode) ? null : satuanKode,
                rak: string.IsNullOrWhiteSpace(rakKode) ? null : rakKode,
                pemasok: string.IsNullOrWhiteSpace(pemasokKode) ? null : pemasokKode);

            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat seluruh data terfilter.";
                return;
            }

            _selectedCodes.Clear();
            _selectedItemsCache.Clear();
            foreach (var item in res.Data)
            {
                var k = item.KodeBarang?.Trim();
                if (string.IsNullOrEmpty(k)) continue;
                _selectedCodes.Add(k);
                _selectedItemsCache[k] = item;
            }
            _isAllFilteredSelected = _selectedCodes.Count > 0;
            NotifySelectionChanged();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public List<string> GetSelectedCodes() => _selectedCodes.ToList();

    public List<ItemDto> GetSelectedItems() => _selectedItemsCache.Values.ToList();

    [RelayCommand]
    public void ClearSelection()
    {
        _selectedCodes.Clear();
        _selectedItemsCache.Clear();
        _isAllFilteredSelected = false;
        NotifySelectionChanged();
    }

    private void NotifySelectionChanged()
    {
        OnPropertyChanged(nameof(IsAllFilteredSelected));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionSummaryText));
    }

    public bool HasActiveFilters =>
        !string.IsNullOrEmpty(SelectedDivisiOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedKelompokOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedSatuanOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedRakOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedPemasokOption?.Kode) ||
        (SelectedJenisOption?.Kode ?? "all") != "all" ||
        (SelectedKonsinyasiOption?.Kode ?? "all") != "all" ||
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
    public bool IsSuppliersTab => SelectedTabIndex == 1;
    public bool IsCustomersTab => SelectedTabIndex == 2;
    public bool IsEmployeesTab => SelectedTabIndex == 3;
    public bool IsReferencesTab => SelectedTabIndex == 4;
    public bool IsGenericTab => SelectedTabIndex == 4;

    public MasterPageViewModel(IKasirApiClient apiClient, ISessionService sessionService, INavigationService navigationService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isUpdatingFilters = true;
        SelectedDivisiOption = Divisions[0];
        SelectedKelompokOption = FilteredGroups[0];
        SelectedSatuanOption = Units[0];
        SelectedRakOption = Racks[0];
        SelectedPemasokOption = Suppliers[0];
        SelectedJenisOption = JenisFilterOptions[0];
        SelectedKonsinyasiOption = KonsinyasiOptions[0];
        SelectedStockOption = StockOptions[0];
        SelectedSortOptionItem = SortOptions[0];
        _isUpdatingFilters = false;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        IsDetailOpen = false;
        OnPropertyChanged(nameof(IsItemsTab));
        OnPropertyChanged(nameof(IsSuppliersTab));
        OnPropertyChanged(nameof(IsCustomersTab));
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
        try { RebuildFilteredGroups(value.Kode); }
        finally { _isUpdatingFilters = false; }
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedKelompokOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedSatuanOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedRakOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedPemasokOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedJenisOptionChanged(FilterOption? value)
    {
        if (_isUpdatingFilters || value is null) return;
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnSelectedKonsinyasiOptionChanged(FilterOption? value)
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
            "hrg_beli_desc" => ("hrg_beli", true),
            "harga_asc" => ("harga", false),
            "harga_desc" => ("harga", true),
            "nilai_desc" => ("nilai_stok", true),
            "kode_asc" => ("kode", false),
            _ => ("nama", false)
        };
        _ = ReloadItemsFromFilterAsync();
    }

    partial void OnIncludeInactiveChanged(bool value)
    {
        if (_isUpdatingFilters) return;
        _ = ReloadItemsFromFilterAsync();
    }

    [RelayCommand]
    private void ToggleAssets() => ShowAssets = !ShowAssets;

    [RelayCommand]
    private void NavigateToPdfReports() =>
        _navigationService.NavigateTo(
            typeof(PdfReportsPageViewModel).FullName!,
            new PdfReportNavigationRequest(
                "posisi-stok",
                "today",
                DateTimeOffset.Now,
                DateTimeOffset.Now,
                SelectedDivisiOption?.Kode ?? "",
                SelectedKelompokOption?.Kode ?? "",
                "30",
                SearchQuery ?? "",
                false));

    public void NavigateToPurchasing(string supplierCode, string? noTrans = null) =>
        _navigationService.NavigateTo(typeof(PurchasingPageViewModel).FullName!, new PurchasingNavigationArgs(supplierCode, noTrans, true));

    public void NavigateToSales(string? customerCode = null, string? cashierCode = null, string? noTrans = null) =>
        _navigationService.NavigateTo(typeof(SalesPageViewModel).FullName!, new SalesNavigationArgs(customerCode, cashierCode, noTrans, true));

    public void NavigateToInventoryKartuStok(string kodeBarang) =>
        _navigationService.NavigateTo(typeof(InventoryPageViewModel).FullName!, new InventoryNavigationArgs(kodeBarang, 1));

    [RelayCommand]
    private void QuickFilterStock(string? status)
    {
        if (string.IsNullOrWhiteSpace(status)) return;
        var opt = StockOptions.FirstOrDefault(o => string.Equals(o.Kode, status, StringComparison.OrdinalIgnoreCase));
        if (opt is not null) SelectedStockOption = opt;
    }

    [RelayCommand]
    private void QuickFilterKonsinyasi()
    {
        var target = (SelectedKonsinyasiOption?.Kode ?? "all") == "1" ? "all" : "1";
        SelectedKonsinyasiOption = KonsinyasiOptions.FirstOrDefault(o => o.Kode == target) ?? KonsinyasiOptions[0];
    }

    [RelayCommand]
    private async Task SortItemsByAsync(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            SortDescending = !SortDescending;
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "stok" or "harga" or "hrg_beli" or "nilai_stok";
        }

        var presetKode = (SortColumn, SortDescending) switch
        {
            ("nama", false) => "nama_asc",
            ("nama", true) => "nama_desc",
            ("stok", false) => "stok_asc",
            ("stok", true) => "stok_desc",
            ("hrg_beli", true) => "hrg_beli_desc",
            ("harga", false) => "harga_asc",
            ("harga", true) => "harga_desc",
            ("nilai_stok", true) => "nilai_desc",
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
        try { await LoadItemsAsync(); }
        finally { IsBusy = false; }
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
            SelectedSatuanOption = Units[0];
            SelectedRakOption = Racks[0];
            SelectedPemasokOption = Suppliers[0];
            SelectedJenisOption = JenisFilterOptions[0];
            SelectedKonsinyasiOption = KonsinyasiOptions[0];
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

    private async Task EnsureFilterOptionsLoadedAsync(bool forceRefresh = false)
    {
        if (_filtersLoaded && !forceRefresh) return;

        var res = await _apiClient.GetMasterLookupsAsync(forceRefresh);
        if (!res.Success || res.Data is null) return;

        _isUpdatingFilters = true;
        try
        {
            var prevDiv = SelectedDivisiOption?.Kode ?? string.Empty;
            _divisiNames.Clear();
            Divisions.Clear();
            var allDiv = new FilterOption("", "Semua Divisi");
            Divisions.Add(allDiv);
            foreach (var d in res.Data.Divisions)
            {
                if (!string.IsNullOrEmpty(d.Kode))
                {
                    var label = string.IsNullOrEmpty(d.Nama) ? d.Kode : d.Nama;
                    _divisiNames[d.Kode] = label;
                    Divisions.Add(new(d.Kode, label));
                }
            }
            SelectedDivisiOption = Divisions.FirstOrDefault(d => string.Equals(d.Kode, prevDiv, StringComparison.OrdinalIgnoreCase)) ?? allDiv;

            _allGroups.Clear();
            _kelompokNames.Clear();
            foreach (var g in res.Data.Groups)
            {
                if (!string.IsNullOrEmpty(g.Kode))
                {
                    var label = string.IsNullOrEmpty(g.Nama) ? g.Kode : g.Nama;
                    _kelompokNames[g.Kode] = label;
                    _allGroups.Add(new(g.Kode, label, g.ParentKode));
                }
            }
            RebuildFilteredGroups();

            var prevSat = SelectedSatuanOption?.Kode ?? string.Empty;
            Units.Clear();
            var allSat = new FilterOption("", "Semua Satuan");
            Units.Add(allSat);
            foreach (var u in res.Data.Units)
            {
                if (!string.IsNullOrEmpty(u.Kode))
                    Units.Add(new(u.Kode, string.IsNullOrEmpty(u.Nama) ? u.Kode : u.Nama));
            }
            SelectedSatuanOption = Units.FirstOrDefault(x => string.Equals(x.Kode, prevSat, StringComparison.OrdinalIgnoreCase)) ?? allSat;

            var prevRak = SelectedRakOption?.Kode ?? string.Empty;
            Racks.Clear();
            var allRak = new FilterOption("", "Semua Rak");
            Racks.Add(allRak);
            foreach (var r in res.Data.Racks)
            {
                if (!string.IsNullOrEmpty(r.Kode))
                    Racks.Add(new(r.Kode, string.IsNullOrEmpty(r.Nama) ? r.Kode : r.Nama));
            }
            SelectedRakOption = Racks.FirstOrDefault(x => string.Equals(x.Kode, prevRak, StringComparison.OrdinalIgnoreCase)) ?? allRak;

            var prevSup = SelectedPemasokOption?.Kode ?? string.Empty;
            Suppliers.Clear();
            var allSup = new FilterOption("", "Semua Pemasok");
            Suppliers.Add(allSup);
            foreach (var s in res.Data.Suppliers)
            {
                if (!string.IsNullOrEmpty(s.Kode))
                    Suppliers.Add(new(s.Kode, string.IsNullOrEmpty(s.Nama) ? s.Kode : s.Nama));
            }
            SelectedPemasokOption = Suppliers.FirstOrDefault(x => string.Equals(x.Kode, prevSup, StringComparison.OrdinalIgnoreCase)) ?? allSup;

            _filtersLoaded = true;
        }
        finally
        {
            _isUpdatingFilters = false;
        }
        OnPropertyChanged(nameof(SelectedDivisiOption));
        OnPropertyChanged(nameof(SelectedKelompokOption));
        OnPropertyChanged(nameof(SelectedSatuanOption));
        OnPropertyChanged(nameof(SelectedRakOption));
        OnPropertyChanged(nameof(SelectedPemasokOption));
    }

    public void SelectItemForPreview(ItemDto item)
    {
        SelectedItem = item;
        PreviewImageSource = string.IsNullOrWhiteSpace(item.Gambar)
            ? null
            : SafeImageHelper.FromUrlOrPath($"{_apiClient.GetItemImageUrl(item.KodeBarang)}?t={DateTime.Now.Ticks}");
        PreviewBarcode2 = string.IsNullOrWhiteSpace(item.Barcode2) ? "-" : item.Barcode2;

        var divLabel = !string.IsNullOrWhiteSpace(item.Divisi) && _divisiNames.TryGetValue(item.Divisi, out var dn) ? dn : (item.Divisi ?? "-");
        var kelLabel = !string.IsNullOrWhiteSpace(item.Kelompok) && _kelompokNames.TryGetValue(item.Kelompok, out var kn) ? kn : (item.Kelompok ?? "-");
        var rakLabel = string.IsNullOrWhiteSpace(item.KodeRak) ? "-" : item.KodeRak;
        PreviewLokasi = $"{divLabel} / {kelLabel} · Rak {rakLabel}";
        PreviewPemasok = string.IsNullOrWhiteSpace(item.Pemasok) ? "-" : item.Pemasok;
        PreviewStokFlow = $"Awal {item.StokAwal:N0} · Masuk {item.StokMasuk:N0} · Keluar {item.StokKeluar:N0} · Opn {item.StokOpname:N0}";
        PreviewTglBeli = item.TglBeliAkhir.HasValue ? item.TglBeliAkhir.Value.ToString("dd MMM yyyy", IdCulture) : "-";

        var flags = new List<string>();
        if (item.CekFisik == 1) flags.Add("Cek Fisik");
        if (item.StPoin == 1) flags.Add("Poin");
        if (item.DptVoucher == 1) flags.Add("Voucher");
        if (item.Konsinyasi == 1) flags.Add("Konsinyasi");
        PreviewFlags = flags.Count > 0 ? string.Join(" · ", flags) : "-";

        IsLowStockWarning = item.StokMin > 0 && item.StokAkhir <= item.StokMin;
        IsDetailOpen = true;

        bool isBundle = !string.IsNullOrWhiteSpace(item.Jenis) && item.Jenis.Contains("Gabungan", StringComparison.OrdinalIgnoreCase);
        IsPreviewBundle = isBundle;
        PreviewBundleComponents.Clear();
        HasPreviewBundleComponents = false;
        IsPreviewBundleEmpty = isBundle;
        PreviewBundleHeader = "Komponen Paket (0)";
        PreviewBundleTotalHpp = "Rp 0";
        PreviewBundleEstMargin = "-";
        PreviewBundleMaxPackages = "0 paket";

        if (isBundle)
            _ = LoadBundlePreviewAsync(item);
    }

    public async Task LoadBundlePreviewAsync(ItemDto item)
    {
        int ver = ++_bundleLoadVersion;
        var res = await _apiClient.GetItemDetailAsync(item.KodeBarang);
        if (ver != _bundleLoadVersion || !res.Success || res.Data is null) return;

        PreviewBundleComponents.Clear();
        decimal totalHpp = 0m;
        int? minPkg = null;
        string? bottleneckName = null;

        foreach (var raw in res.Data.BundleComponents)
        {
            string kd = GetDictStr(raw, "kodeBarang", "KODE_BARANG");
            string nm = GetDictStr(raw, "namaBarang", "NAMA_BARANG");
            string sat = GetDictStr(raw, "satuan", "SATUAN");
            if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
            decimal jml = GetDictDec(raw, "jml", "JML");
            if (jml <= 0) jml = 1;
            decimal hpp = GetDictDec(raw, "hrgBeli", "HPP");
            if (hpp <= 0) hpp = GetDictDec(raw, "HRG_BELI", "HRG_BELI");
            decimal stok = GetDictDec(raw, "stok", "STOK_AKHIR");
            decimal subHpp = GetDictDec(raw, "subtotalHpp", "SUBTOTAL_HPP");
            if (subHpp <= 0 && hpp > 0) subHpp = Math.Round(jml * hpp, 2);
            int maxPkg = jml > 0 ? (int)Math.Floor(Math.Max(0m, stok) / jml) : 0;

            totalHpp += subHpp;
            if (minPkg is null || maxPkg < minPkg.Value)
            {
                minPkg = maxPkg;
                bottleneckName = string.IsNullOrWhiteSpace(nm) ? kd : nm;
            }

            string stokStatus = stok <= 0 ? "Habis" : maxPkg <= 3 ? "Menipis" : "Cukup";
            PreviewBundleComponents.Add(new BundleComponentPreviewItem(
                KodeBarang: kd,
                NamaBarang: string.IsNullOrWhiteSpace(nm) ? kd : nm,
                Satuan: sat,
                Jml: jml,
                HrgBeli: hpp,
                Stok: stok,
                SubtotalHpp: subHpp,
                MaxPackages: maxPkg,
                IsBottleneck: false,
                QtyText: $"×{jml:0.##} {sat}",
                StokText: $"Stok {stok:N0}",
                SubtotalHppText: $"Rp {subHpp.ToString("N0", IdCulture)}",
                StokStatus: stokStatus));
        }

        int cnt = PreviewBundleComponents.Count;
        HasPreviewBundleComponents = cnt > 0;
        IsPreviewBundleEmpty = IsPreviewBundle && cnt == 0;
        PreviewBundleHeader = $"Komponen Paket ({cnt})";
        PreviewBundleTotalHpp = $"Rp {totalHpp.ToString("N0", IdCulture)}";

        decimal estProfit = item.HrgJual - totalHpp;
        decimal estMargin = totalHpp > 0m ? Math.Round(estProfit / totalHpp * 100m, 1) : 0m;
        PreviewBundleEstMargin = $"Rp {estProfit.ToString("N0", IdCulture)} ({estMargin:0.#}%)";
        int effMax = minPkg ?? 0;
        PreviewBundleMaxPackages = cnt > 0
            ? $"{effMax:N0} paket{(string.IsNullOrWhiteSpace(bottleneckName) ? "" : $" (batas: {bottleneckName})")}"
            : "0 paket";
    }

    public async Task<bool> SaveBundleComponentsAsync(string kodeBarang, List<BundleComponentRequest> components, bool syncHpp)
    {
        var res = await _apiClient.UpdateItemBundleAsync(kodeBarang, components, syncHpp);
        if (!res.Success)
        {
            ErrorMessage = res.Error ?? "Gagal menyimpan komponen barang gabungan.";
            return false;
        }
        StatusMessage = $"Komponen paket {kodeBarang} berhasil disimpan ({components.Count} komponen{(syncHpp ? ", HPP disinkronkan" : "")}).";
        if (SelectedItem is not null && string.Equals(SelectedItem.KodeBarang, kodeBarang, StringComparison.OrdinalIgnoreCase))
            await LoadBundlePreviewAsync(SelectedItem);
        if (syncHpp)
            await LoadAsync();
        return true;
    }

    public async Task<List<ItemDto>> SearchItemsForBundleAsync(string query)
    {
        var res = await _apiClient.GetItemsAsync(query: query, page: 1, limit: 25, includeInactive: false);
        return res.Success && res.Data is not null ? res.Data : [];
    }

    private static string GetDictStr(Dictionary<string, object?> dict, string key1, string key2)
    {
        foreach (var k in new[] { key1, key2 })
        {
            if (dict.TryGetValue(k, out var val) && val is not null)
            {
                if (val is System.Text.Json.JsonElement je)
                    return je.ValueKind == System.Text.Json.JsonValueKind.String ? (je.GetString()?.Trim() ?? "") : je.ToString();
                return val.ToString()?.Trim() ?? "";
            }
        }
        return string.Empty;
    }

    private static decimal GetDictDec(Dictionary<string, object?> dict, string key1, string key2)
    {
        foreach (var k in new[] { key1, key2 })
        {
            if (dict.TryGetValue(k, out var val) && val is not null)
            {
                if (val is System.Text.Json.JsonElement je)
                {
                    if (je.ValueKind == System.Text.Json.JsonValueKind.Number && je.TryGetDecimal(out var d)) return d;
                    if (decimal.TryParse(je.ToString(), out var pd)) return pd;
                }
                else if (decimal.TryParse(val.ToString(), out var pd2))
                {
                    return pd2;
                }
            }
        }
        return 0m;
    }

    [RelayCommand]
    private void CloseDetail() => IsDetailOpen = false;

    [RelayCommand]
    public async Task RefreshAsync()
    {
        _filtersLoaded = false;
        _forceRefreshNext = true;
        await LoadAsync();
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

    public async Task ReloadAfterEditorAsync(string? updatedKode = null)
    {
        _filtersLoaded = false;
        _forceRefreshNext = true;
        await LoadAsync();
        if (!string.IsNullOrWhiteSpace(updatedKode) && Items is not null)
        {
            var found = Items.FirstOrDefault(i => string.Equals(i.KodeBarang, updatedKode, StringComparison.OrdinalIgnoreCase));
            if (found is not null)
                SelectItemForPreview(found);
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

        bool forceRefresh = _forceRefreshNext;
        _forceRefreshNext = false;

        await EnsureFilterOptionsLoadedAsync(forceRefresh);
        if (ct.IsCancellationRequested) return;

        var divisiKode = SelectedDivisiOption?.Kode;
        var kelompokKode = SelectedKelompokOption?.Kode;
        var satuanKode = SelectedSatuanOption?.Kode;
        var rakKode = SelectedRakOption?.Kode;
        var pemasokKode = SelectedPemasokOption?.Kode;
        var jenisKode = SelectedJenisOption?.Kode;
        var konsiKode = SelectedKonsinyasiOption?.Kode;
        var stockStatus = SelectedStockOption?.Kode ?? "all";
        var sortBy = string.IsNullOrWhiteSpace(SortColumn) ? "nama" : SortColumn;
        var sortDir = SortDescending ? "desc" : "asc";

        // Bersihkan pilihan jika filter atau pencarian berubah (keamanan aksi massal)
        var filterSig = $"{SearchQuery?.Trim()}|{IncludeInactive}|{divisiKode}|{kelompokKode}|{satuanKode}|{rakKode}|{pemasokKode}|{jenisKode}|{konsiKode}|{stockStatus}";
        if (!string.Equals(_lastFilterSignature, filterSig, StringComparison.OrdinalIgnoreCase))
        {
            _lastFilterSignature = filterSig;
            if (_selectedCodes.Count > 0 || _isAllFilteredSelected)
                ClearSelection();
        }

        // Muat KPI summary secara paralel agar cepat
        var summaryTask = _apiClient.GetItemsSummaryAsync(
            query: SearchQuery,
            includeInactive: IncludeInactive,
            divisi: string.IsNullOrWhiteSpace(divisiKode) ? null : divisiKode,
            kelompok: string.IsNullOrWhiteSpace(kelompokKode) ? null : kelompokKode,
            jenis: jenisKode is null or "all" ? null : jenisKode,
            konsinyasi: konsiKode is null or "all" ? null : konsiKode,
            stockStatus: stockStatus,
            refresh: forceRefresh,
            ct: ct,
            satuan: string.IsNullOrWhiteSpace(satuanKode) ? null : satuanKode,
            rak: string.IsNullOrWhiteSpace(rakKode) ? null : rakKode,
            pemasok: string.IsNullOrWhiteSpace(pemasokKode) ? null : pemasokKode);

        var collection = new IncrementalLoadingCollection<ItemDto>(async (page, limit) =>
        {
            var res = await _apiClient.GetItemsAsync(
                query: SearchQuery,
                page: page,
                limit: limit,
                includeInactive: IncludeInactive,
                divisi: string.IsNullOrWhiteSpace(divisiKode) ? null : divisiKode,
                kelompok: string.IsNullOrWhiteSpace(kelompokKode) ? null : kelompokKode,
                jenis: jenisKode is null or "all" ? null : jenisKode,
                konsinyasi: konsiKode is null or "all" ? null : konsiKode,
                stockStatus: stockStatus,
                sortBy: sortBy,
                sortDir: sortDir,
                refresh: forceRefresh && page == 1,
                ct: ct,
                satuan: string.IsNullOrWhiteSpace(satuanKode) ? null : satuanKode,
                rak: string.IsNullOrWhiteSpace(rakKode) ? null : rakKode,
                pemasok: string.IsNullOrWhiteSpace(pemasokKode) ? null : pemasokKode);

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
        }, pageSize: 30);

        try
        {
            await Task.WhenAll(collection.LoadMoreItemsAsync(30).AsTask(), summaryTask);
            if (!ct.IsCancellationRequested)
            {
                Items = collection;
                if (summaryTask.Result.Success && summaryTask.Result.Data is { } s)
                {
                    KpiTotalSku = s.TotalSku.ToString("N0", IdCulture);
                    KpiTotalAktifSub = $"{s.TotalAktif:N0} aktif";
                    KpiLowStock = s.LowStockCount.ToString("N0", IdCulture);
                    KpiZeroStock = s.ZeroStockCount.ToString("N0", IdCulture);
                    KpiKonsinyasi = s.KonsinyasiCount.ToString("N0", IdCulture);
                    KpiAssetHpp = s.TotalAssetHpp;
                    KpiAssetSub = $"Positif: Rp {s.TotalAssetPositiveHpp.ToString("N0", IdCulture)}";
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Diabaikan ketika pengguna mengganti filter sebelum selesai.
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
                    "services" => r.GetString("KODE_SERVICE"),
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
                    "services" => r.GetString("NAMA_SERVICE"),
                    _ => "-"
                };
                var extra = SelectedRefEntity switch
                {
                    "groups" => r.GetString("KODE_DIVISI"),
                    "services" => $"Rp {r.GetDecimal("BIAYA").ToString("N0", IdCulture)}",
                    _ => "-"
                };
                Rows.Add(new MasterRowModel(kode, nama, extra, "-", "-", "Aktif", r));
            }
            SubtitleText = $"Total: {Rows.Count:N0} referensi";
        }
        else ErrorMessage = res.Error ?? "Gagal memuat data referensi.";
    }

    public async Task<bool> DeleteItemAsync(string kode)
    {
        var res = await _apiClient.DeleteItemAsync(kode);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus barang."; return false; }
        StatusMessage = $"Produk {kode} dihapus / dinonaktifkan.";
        if (SelectedItem is not null && string.Equals(SelectedItem.KodeBarang, kode, StringComparison.OrdinalIgnoreCase))
        {
            SelectedItem = null;
            IsDetailOpen = false;
        }
        await LoadItemsAsync();
        return true;
    }

    public async Task<bool> SaveGenericAsync(string endpoint, object payload, string label)
    {
        var res = await _apiClient.PostAsync(endpoint, payload);
        if (!res.Success) { ErrorMessage = res.Error ?? $"Gagal menyimpan {label}."; return false; }
        StatusMessage = $"{label} disimpan.";
        if (SelectedTabIndex == 4) _filtersLoaded = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteGenericAsync(string endpoint, string label)
    {
        var res = await _apiClient.DeleteAsync(endpoint);
        if (!res.Success) { ErrorMessage = res.Error ?? $"Gagal menghapus {label}."; return false; }
        StatusMessage = $"{label} dihapus / dinonaktifkan.";
        if (SelectedTabIndex == 4) _filtersLoaded = false;
        await LoadAsync();
        return true;
    }

    public Task<ApiResponse<ItemDetailResponse>> GetItemDetailAsync(string kode) =>
        _apiClient.GetItemDetailAsync(kode);

    public Task<ApiResponse<object>> SavePromoQtyAsync(PromoQtyRequest req) =>
        _apiClient.PostAsync("/api/inventory/promos/qty", req);

    public IKasirApiClient ApiClient => _apiClient;

    public async Task BulkSetStatusAsync(bool aktif)
    {
        var codes = GetSelectedCodes();
        if (codes.Count == 0) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.BulkUpdateItemStatusAsync(new BulkItemStatusRequest { Codes = codes, Aktif = aktif });
            if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memperbarui status massal."; return; }
            StatusMessage = $"{res.Data.Affected} barang berhasil {(aktif ? "diaktifkan" : "dinonaktifkan")} (tercatat di USR_LOG).";
            ClearSelection();
            _forceRefreshNext = true;
            await LoadItemsAsync();
        }
        finally { IsBusy = false; }
    }

    public async Task BulkApplyAttributesAsync(BulkItemAttributesRequest req)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.BulkUpdateItemAttributesAsync(req);
            if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal mengubah atribut massal."; return; }
            StatusMessage = $"{res.Data.Affected} barang berhasil diperbarui atributnya (tercatat di USR_LOG).";
            ClearSelection();
            _forceRefreshNext = true;
            await LoadItemsAsync();
        }
        finally { IsBusy = false; }
    }

    public async Task BulkDeleteSelectedAsync()
    {
        var codes = GetSelectedCodes();
        if (codes.Count == 0) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.BulkDeleteItemsAsync(new BulkDeleteRequest { Codes = codes });
            if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal menghapus massal."; return; }
            StatusMessage = $"Selesai: {res.Data.Deleted} dihapus, {res.Data.Deactivated} dinonaktifkan (riwayat transaksi aman, tercatat di USR_LOG).";
            ClearSelection();
            _forceRefreshNext = true;
            await LoadItemsAsync();
        }
        finally { IsBusy = false; }
    }

    public async Task<string?> ExportSelectedPdfAsync()
    {
        var codes = GetSelectedCodes();
        if (codes.Count == 0) return null;
        var res = await _apiClient.DownloadSelectedItemsPdfAsync(new ItemsExportPdfRequest { Codes = codes, Title = "Daftar Barang Terpilih" });
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal mengekspor PDF."; return null; }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"katalog_terpilih_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(path, res.Data);
        return path;
    }

    public async Task<string?> ExportSelectedCsvAsync()
    {
        var items = GetSelectedItems();
        if (items.Count == 0) return null;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("PLU,Barcode,Nama Barang,Satuan,Divisi,Kelompok,Rak,Pemasok,Hrg Beli,Hrg Jual,Stok,Nilai Stok,Status");
        foreach (var i in items)
        {
            static string Esc(string? s) => $"\"{(s ?? "").Replace("\"", "\"\"")}\"";
            sb.AppendLine(string.Join(",",
                Esc(i.KodeBarang),
                Esc(i.Barcode),
                Esc(i.NamaBarang),
                Esc(i.Satuan),
                Esc(i.Divisi),
                Esc(i.Kelompok),
                Esc(i.KodeRak),
                Esc(i.Pemasok),
                i.HrgBeli.ToString("0.##", CultureInfo.InvariantCulture),
                i.HrgJual.ToString("0.##", CultureInfo.InvariantCulture),
                i.StokAkhir.ToString("0.##", CultureInfo.InvariantCulture),
                i.NilaiStok.ToString("0.##", CultureInfo.InvariantCulture),
                i.Aktif == 1 ? "Aktif" : "Nonaktif"));
        }
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"barang_terpilih_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
        return path;
    }

    public Task<ApiResponse<object>> GetBarcodePayloadAsync(string kode, int copies) =>
        _apiClient.PostAsync("/api/pos/barcode-payload", new { items = new[] { new { kodeBarang = kode, copies } } });
}
