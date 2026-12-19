using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Media;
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

    [ObservableProperty]
    private IncrementalLoadingCollection<ItemDto>? _items;
    public ObservableCollection<MasterRowModel> Rows { get; } = [];
    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> FilteredGroups { get; } = [new("", "Semua Kelompok")];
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
    public bool HasAdvancedFilters => AdvancedFilterCount > 0;
    public string AdvancedFilterBadge => AdvancedFilterCount.ToString();

    public bool HasActiveFilters =>
        !string.IsNullOrEmpty(SelectedDivisiOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedKelompokOption?.Kode) ||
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
    public bool IsGenericTab => SelectedTabIndex > 0;
    public bool IsEmployeesTab => SelectedTabIndex == 3;
    public bool IsReferencesTab => SelectedTabIndex == 4;

    public MasterPageViewModel(IKasirApiClient apiClient, ISessionService sessionService, INavigationService navigationService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isUpdatingFilters = true;
        SelectedDivisiOption = Divisions[0];
        SelectedKelompokOption = FilteredGroups[0];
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
    private void NavigateToPdfReports() => _navigationService.NavigateTo(typeof(PdfReportsPageViewModel).FullName!);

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
            _filtersLoaded = true;
        }
        finally
        {
            _isUpdatingFilters = false;
        }
        OnPropertyChanged(nameof(SelectedDivisiOption));
        OnPropertyChanged(nameof(SelectedKelompokOption));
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
        var jenisKode = SelectedJenisOption?.Kode;
        var konsiKode = SelectedKonsinyasiOption?.Kode;
        var stockStatus = SelectedStockOption?.Kode ?? "all";
        var sortBy = string.IsNullOrWhiteSpace(SortColumn) ? "nama" : SortColumn;
        var sortDir = SortDescending ? "desc" : "asc";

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
            ct: ct);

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

    public Task<ApiResponse<object>> GetBarcodePayloadAsync(string kode, int copies) =>
        _apiClient.PostAsync("/api/pos/barcode-payload", new { items = new[] { new { kodeBarang = kode, copies } } });
}
