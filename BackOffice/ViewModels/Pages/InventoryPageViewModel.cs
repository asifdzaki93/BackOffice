using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;
using BackOffice.Models;

namespace BackOffice.ViewModels.Pages;

public sealed partial class InventoryRowModel : ObservableObject
{
    public string Col1 { get; init; } = string.Empty;
    public string Col2 { get; init; } = string.Empty;
    public string Col3 { get; init; } = string.Empty;
    public string Col4 { get; init; } = string.Empty;
    public string Col5 { get; init; } = string.Empty;
    public string Col6 { get; init; } = string.Empty;
    public string Col7 { get; init; } = string.Empty;
    public string StatusText { get; init; } = string.Empty;
    public string Kind { get; init; } = string.Empty;
    public string Key { get; init; } = string.Empty;
    public decimal RawStok { get; init; }
    public decimal RawStokMin { get; init; }
    public decimal RawStokMaks { get; init; }
    public decimal RawJmlReorder { get; init; }
    public decimal RawHrgBeli { get; init; }
    public decimal RawUnitCost { get; init; }
    public decimal RawNilaiStok { get; init; }
    public string RawSatuan { get; init; } = "PCS";
    public string RawGudang { get; init; } = "UTAMA";
    public string RawExpDate { get; init; } = string.Empty;
    public string RawDivisi { get; init; } = string.Empty;
    public string RawKelompok { get; init; } = string.Empty;
    public bool CanSelect { get; init; }

    [ObservableProperty]
    private bool _isSelected;
}

public sealed record WarehouseStockBreakdownItem(string KodeGudang, string NamaGudang, string StokText);
public sealed record KartuStokLineItem(string Tanggal, string NoTrans, string Jenis, string MasukText, string KeluarText, string SaldoText);
public sealed record InventoryDocDetailLine(
    string KodeBarang,
    string NamaBarang,
    string QtyInfo,
    string ExtraText,
    decimal StokAsli = 0m,
    decimal StokFisik = 0m,
    decimal Selisih = 0m,
    decimal Hpp = 0m,
    decimal NilaiSelisih = 0m);

public partial class InventoryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private bool _lookupsLoaded;

    // 6 Tab Terfokus:
    // 0 = Stok Gudang (default, Kartu Stok di panel detail kanan)
    // 1 = Kadaluarsa (Expired)
    // 2 = Histori Opname (detail barang di panel kanan)
    // 3 = Mutasi Gudang (detail barang di panel kanan)
    // 4 = Mutasi Cabang
    // 5 = Promo & Voucher (sub-toggle Promo | Voucher)
    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private int _promoSubModeIndex; // 0 = Promo, 1 = Voucher

    [ObservableProperty] private string _searchOrCode = string.Empty;
    [ObservableProperty] private string _warehouseCode = string.Empty;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;

    [ObservableProperty] private IncrementalLoadingCollection<InventoryRowModel>? _rows;
    [ObservableProperty] private InventoryRowModel? _selectedRow;

    // Sorting & Dynamic Column Headers
    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending;
    [ObservableProperty] private string _col1Header = "Kode";
    [ObservableProperty] private string _col2Header = "Nama Barang";
    [ObservableProperty] private string _col3Header = "Gudang";
    [ObservableProperty] private string _col4Header = "Stok Akhir";
    [ObservableProperty] private string _col5Header = "Min / Maks";
    [ObservableProperty] private string _col6Header = "Nilai Stok";
    [ObservableProperty] private string _col7Header = "Expired";
    [ObservableProperty] private string _statusHeader = "Status";

    // 5 KPI Strip Interaktif
    [ObservableProperty] private string _kpiTotalSku = "0";
    [ObservableProperty] private string _kpiLowStock = "0";
    [ObservableProperty] private string _kpiEmptyStock = "0";
    [ObservableProperty] private string _kpiExpiringSoon = "0";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KpiTotalValueDisplayText))]
    [NotifyPropertyChangedFor(nameof(KpiTotalValueSubText))]
    [NotifyPropertyChangedFor(nameof(AssetToggleGlyph))]
    [NotifyPropertyChangedFor(nameof(AssetToggleTooltip))]
    private bool _showAssets;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KpiTotalValueDisplayText))]
    private decimal _kpiTotalValueHpp;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(KpiTotalValueSubText))]
    private decimal _kpiTotalValuePositiveHpp;

    public string KpiTotalValueDisplayText => ShowAssets ? $"Rp {KpiTotalValueHpp.ToString("N0", IdCulture)}" : "Rp ••••••••";
    public string KpiTotalValueSubText => ShowAssets ? $"Positif: Rp {KpiTotalValuePositiveHpp.ToString("N0", IdCulture)}" : "Positif: Rp ••••••••";
    public string AssetToggleGlyph => ShowAssets ? "\uED1A" : "\uE890";
    public string AssetToggleTooltip => ShowAssets ? "Sembunyikan total aset" : "Tampilkan total aset (HPP)";

    [RelayCommand]
    private void ToggleAssets() => ShowAssets = !ShowAssets;

    [ObservableProperty] private string _tableFooterText = string.Empty;

    // Filter Options
    public ObservableCollection<FilterOption> Warehouses { get; } = [new("", "Semua Gudang")];
    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> Groups { get; } = [new("", "Semua Kelompok")];
    public ObservableCollection<FilterOption> StockStatusOptions { get; } =
    [
        new("", "Semua Status"),
        new("low", "Stok Kritis"),
        new("empty", "Kosong / Minus"),
        new("over", "Over Stok"),
        new("expiring", "Akan Expired ≤30 Hr")
    ];
    public ObservableCollection<FilterOption> ExpiryDayOptions { get; } =
    [
        new("7", "≤ 7 Hari & Lewat"),
        new("30", "≤ 30 Hari & Lewat"),
        new("60", "≤ 60 Hari & Lewat"),
        new("90", "≤ 90 Hari & Lewat"),
        new("365", "≤ 1 Tahun & Lewat")
    ];

    public ObservableCollection<FilterOption> OpnameJenisOptions { get; } =
    [
        new("opname", "Opname Saja"),
        new("all", "Semua Penyesuaian"),
        new("consignment", "Konsinyasi (KN/KR)")
    ];

    [ObservableProperty] private FilterOption? _selectedWarehouseOption;
    [ObservableProperty] private FilterOption? _selectedDivisionOption;
    [ObservableProperty] private FilterOption? _selectedGroupOption;
    [ObservableProperty] private FilterOption? _selectedStockStatusOption;
    [ObservableProperty] private FilterOption? _selectedExpiryDaysOption;
    [ObservableProperty] private FilterOption? _selectedOpnameJenisOption;

    // Multi-Selection Bulk Action
    private readonly Dictionary<string, InventoryRowModel> _selectedMap = new(StringComparer.OrdinalIgnoreCase);
    private List<InventoryRowModel> _lastExpiringRows = [];
    [ObservableProperty] private bool _hasSelection;
    [ObservableProperty] private string _selectionSummaryText = string.Empty;

    // Panel Detail Kanan Kontekstual
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private bool _isDetailBusy;
    [ObservableProperty] private string? _detailError;
    [ObservableProperty] private string _detailTitle = string.Empty;
    [ObservableProperty] private string _detailSubtitle = string.Empty;
    [ObservableProperty] private string _detailStatus = string.Empty;
    [ObservableProperty] private string _detailStokAkhir = "0";
    [ObservableProperty] private string _detailStokMinMax = "-";
    [ObservableProperty] private string _detailNilaiStok = "Rp 0";
    [ObservableProperty] private string _detailExpDate = "-";
    [ObservableProperty] private string _detailOpnameSkuText = "0 SKU";
    [ObservableProperty] private string _detailOpnameSurplusText = "+Rp 0";
    [ObservableProperty] private string _detailOpnameSusutText = "-Rp 0";
    [ObservableProperty] private string _detailOpnameNetoText = "Rp 0";
    [ObservableProperty] private bool _onlyChangedOpnameItems;
    [ObservableProperty] private DateTimeOffset _kartuStokFromDate = DateTimeOffset.Now.AddDays(-90);
    [ObservableProperty] private DateTimeOffset _kartuStokToDate = DateTimeOffset.Now;
    [ObservableProperty] private bool _isKartuStokEmpty;
    [ObservableProperty] private bool _isDocDetailEmpty;

    private List<InventoryDocDetailLine> _allDocDetailLines = [];
    public ObservableCollection<WarehouseStockBreakdownItem> DetailWarehouses { get; } = [];
    public ObservableCollection<KartuStokLineItem> KartuStokLines { get; } = [];
    public ObservableCollection<InventoryDocDetailLine> DetailDocLines { get; } = [];
    public IReadOnlyList<InventoryDocDetailLine> AllDocDetailLines => _allDocDetailLines;

    // Menu Permissions
    public bool CanKartuStok => _sessionService.HasMenuAccess("MN0128");
    public bool CanOpname => _sessionService.HasMenuAccess("MN0047");
    public bool CanWarehouseMut => _sessionService.HasMenuAccess("MN0042");
    public bool CanBranchMut => _sessionService.HasMenuAccess("MN0043");
    public bool CanPromo => _sessionService.HasMenuAccess("MN0048");
    public bool CanVoucher => _sessionService.HasMenuAccess("MN0049");
    public bool CanPromoOrVoucher => CanPromo || CanVoucher;

    // Tab State Visibility Helpers
    public bool IsStockTab => SelectedTabIndex == 0;
    public bool IsExpiringTab => SelectedTabIndex == 1;
    public bool IsOpnameHistoryTab => SelectedTabIndex == 2;
    public bool IsWarehouseMutTab => SelectedTabIndex == 3;
    public bool IsBranchMutTab => SelectedTabIndex == 4;
    public bool IsPromoVoucherTab => SelectedTabIndex == 5;
    public bool ShowKpiStrip => SelectedTabIndex is 0 or 1;
    public bool ShowStockFilters => SelectedTabIndex == 0;
    public bool ShowExpiryFilter => SelectedTabIndex == 1;
    public bool ShowOpnameFilter => SelectedTabIndex == 2;
    public bool ShowFilterBar => SelectedTabIndex is 0 or 1 or 2;
    public bool ShowExtraColumns => SelectedTabIndex is 0 or 1 or 2;
    public bool ShowCheckboxColumn => SelectedTabIndex is 0 or 1;
    public bool ShowStatusColumn => SelectedTabIndex is 0 or 1 or 2 or 4 or 5;
    public bool IsStockDetailMode => IsDetailOpen && SelectedTabIndex is 0 or 1;
    public bool IsDocDetailMode => IsDetailOpen && SelectedTabIndex is 2 or 3;
    public bool IsOpnameDetailMode => IsDetailOpen && SelectedTabIndex == 2;
    public bool CanAddInTab => SelectedTabIndex is 4 or 5;
    public bool CanReceiveSelectedBranch => SelectedTabIndex == 4 && SelectedRow is not null && !string.Equals(SelectedRow.StatusText, "Diterima", StringComparison.OrdinalIgnoreCase);
    public bool CanEditSelectedPromoOrVoucher => SelectedTabIndex == 5 && SelectedRow is not null;

    private InventoryNavigationArgs? _pendingNavArgs;
    private bool _suppressFilterReload;

    public InventoryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        SelectedWarehouseOption = Warehouses[0];
        SelectedDivisionOption = Divisions[0];
        SelectedGroupOption = Groups[0];
        SelectedStockStatusOption = StockStatusOptions[0];
        SelectedExpiryDaysOption = ExpiryDayOptions[1]; // default <= 30 hari
        SelectedOpnameJenisOption = OpnameJenisOptions[0]; // default Opname Saja
        ApplyTabHeaders(0);
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is InventoryNavigationArgs args)
            _pendingNavArgs = args;
    }

    public void OnNavigatedFrom() { }

    public async Task<bool> ApplyPendingNavigationIfAnyAsync()
    {
        if (_pendingNavArgs is not { } args) return false;
        _pendingNavArgs = null;

        SearchOrCode = args.KodeBarang;
        // Map legacy Kartu Stok (tabIndex=1) into Stok Gudang (0) + auto-open right detail panel!
        SelectedTabIndex = args.TabIndex == 1 ? 0 : Math.Clamp(args.TabIndex, 0, 5);
        ApplyTabHeaders(SelectedTabIndex);
        await LoadAsync();

        if (!string.IsNullOrWhiteSpace(args.KodeBarang) && SelectedTabIndex == 0 && Rows is not null)
        {
            var match = Rows.FirstOrDefault(r => string.Equals(r.Col1, args.KodeBarang.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                await OpenRowDetailAsync(match);
        }
        return true;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        SelectedRow = null;
        IsDetailOpen = false;
        ClearSelection();
        NotifyTabProperties();
        SortColumn = value == 1 ? "col3" : (value is 2 or 3 or 4 ? "col1" : "col2");
        SortDescending = value is 2 or 3 or 4;
        ApplyTabHeaders(value);
        _ = LoadAsync();
    }

    partial void OnPromoSubModeIndexChanged(int value)
    {
        if (SelectedTabIndex != 5) return;
        SelectedRow = null;
        NotifyTabProperties();
        ApplyTabHeaders(5);
        _ = LoadAsync();
    }

    partial void OnSelectedWarehouseOptionChanged(FilterOption? value)
    {
        WarehouseCode = value?.Kode ?? string.Empty;
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 0)
            _ = LoadAsync();
    }

    partial void OnSelectedDivisionOptionChanged(FilterOption? value)
    {
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 0)
            _ = LoadAsync();
    }

    partial void OnSelectedGroupOptionChanged(FilterOption? value)
    {
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 0)
            _ = LoadAsync();
    }

    partial void OnSelectedStockStatusOptionChanged(FilterOption? value)
    {
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 0)
            _ = LoadAsync();
    }

    partial void OnSelectedExpiryDaysOptionChanged(FilterOption? value)
    {
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 1)
            _ = LoadAsync();
    }

    partial void OnSelectedOpnameJenisOptionChanged(FilterOption? value)
    {
        if (!_suppressFilterReload && _lookupsLoaded && SelectedTabIndex == 2)
            _ = LoadAsync();
    }

    partial void OnOnlyChangedOpnameItemsChanged(bool value) => ApplyDocDetailFilter();

    partial void OnSelectedRowChanged(InventoryRowModel? value)
    {
        OnPropertyChanged(nameof(CanReceiveSelectedBranch));
        OnPropertyChanged(nameof(CanEditSelectedPromoOrVoucher));
    }

    private void NotifyTabProperties()
    {
        OnPropertyChanged(nameof(IsStockTab));
        OnPropertyChanged(nameof(IsExpiringTab));
        OnPropertyChanged(nameof(IsOpnameHistoryTab));
        OnPropertyChanged(nameof(IsWarehouseMutTab));
        OnPropertyChanged(nameof(IsBranchMutTab));
        OnPropertyChanged(nameof(IsPromoVoucherTab));
        OnPropertyChanged(nameof(ShowKpiStrip));
        OnPropertyChanged(nameof(ShowStockFilters));
        OnPropertyChanged(nameof(ShowExpiryFilter));
        OnPropertyChanged(nameof(ShowOpnameFilter));
        OnPropertyChanged(nameof(ShowFilterBar));
        OnPropertyChanged(nameof(ShowExtraColumns));
        OnPropertyChanged(nameof(ShowCheckboxColumn));
        OnPropertyChanged(nameof(ShowStatusColumn));
        OnPropertyChanged(nameof(IsStockDetailMode));
        OnPropertyChanged(nameof(IsDocDetailMode));
        OnPropertyChanged(nameof(IsOpnameDetailMode));
        OnPropertyChanged(nameof(CanAddInTab));
        OnPropertyChanged(nameof(CanReceiveSelectedBranch));
        OnPropertyChanged(nameof(CanEditSelectedPromoOrVoucher));
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        if (tabIndex == 5)
        {
            (Col1Header, Col2Header, Col3Header, Col4Header, Col5Header, Col6Header, Col7Header, StatusHeader) = PromoSubModeIndex == 1
                ? ("Kode Voucher", "Nilai", "Kuota", "Masa Berlaku", "", "", "", "Status")
                : ("Kode / Barang", "Detail", "Syarat / Periode", "Tipe", "", "", "", "Status");
            return;
        }

        (Col1Header, Col2Header, Col3Header, Col4Header, Col5Header, Col6Header, Col7Header, StatusHeader) = tabIndex switch
        {
            0 => ("Kode", "Nama Barang", "Gudang", "Stok Akhir", "Min / Maks", "Nilai Stok", "Expired", "Status"),
            1 => ("Kode", "Nama Barang", "Tgl Expired", "Sisa Hari", "Stok Akhir", "Nilai Risiko", "Hrg Beli", "Status"),
            2 => ("No. Dokumen", "Keterangan", "Tanggal", "Jml SKU", "Selisih Qty", "Dampak (HPP)", "Petugas", "Status"),
            3 => ("Kode Mutasi", "Tanggal", "Asal -> Tujuan", "Petugas", "Catatan", "", "", ""),
            4 => ("No. Mutasi", "Tanggal", "Jenis", "Rute Cabang", "", "", "", "Status"),
            _ => ("Kode", "Keterangan", "Info", "Detail", "", "", "", "Status")
        };
    }

    [RelayCommand]
    private async Task QuickFilterStockAsync(string? status)
    {
        if (string.Equals(status, "expiring", StringComparison.OrdinalIgnoreCase))
        {
            SelectedTabIndex = 1;
            return;
        }

        _suppressFilterReload = true;
        try
        {
            var target = status ?? string.Empty;
            SelectedStockStatusOption = StockStatusOptions.FirstOrDefault(o => string.Equals(o.Kode, target, StringComparison.OrdinalIgnoreCase))
                ?? StockStatusOptions[0];
        }
        finally
        {
            _suppressFilterReload = false;
        }

        if (SelectedTabIndex != 0)
            SelectedTabIndex = 0;
        else
            await LoadAsync();
    }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        _suppressFilterReload = true;
        try
        {
            SearchOrCode = string.Empty;
            SelectedWarehouseOption = Warehouses.FirstOrDefault();
            SelectedDivisionOption = Divisions.FirstOrDefault();
            SelectedGroupOption = Groups.FirstOrDefault();
            SelectedStockStatusOption = StockStatusOptions.FirstOrDefault();
            SelectedExpiryDaysOption = ExpiryDayOptions[1];
            SelectedOpnameJenisOption = OpnameJenisOptions[0];
        }
        finally
        {
            _suppressFilterReload = false;
        }
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SortByAsync(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            SortDescending = !SortDescending;
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "col4" or "col6" && SelectedTabIndex == 0;
        }
        await LoadAsync();
    }

    private async Task EnsureLookupsLoadedAsync()
    {
        if (_lookupsLoaded) return;
        _lookupsLoaded = true;
        _suppressFilterReload = true;
        try
        {
            var wTask = _apiClient.GetRowsAsync("/api/master/warehouses");
            var dTask = _apiClient.GetRowsAsync("/api/master/divisions");
            var gTask = _apiClient.GetRowsAsync("/api/master/groups");
            await Task.WhenAll(wTask, dTask, gTask);

            if (wTask.Result.Success && wTask.Result.Data is not null)
            {
                foreach (var w in wTask.Result.Data)
                {
                    var kode = w.GetString("KODE_GUDANG");
                    var nama = w.GetString("NAMA_GUDANG", kode);
                    if (!string.IsNullOrWhiteSpace(kode))
                        Warehouses.Add(new FilterOption(kode, string.IsNullOrWhiteSpace(nama) ? kode : $"{kode} - {nama}"));
                }
            }
            if (dTask.Result.Success && dTask.Result.Data is not null)
            {
                foreach (var d in dTask.Result.Data)
                {
                    var kode = d.GetString("KODE_DIVISI");
                    var nama = d.GetString("NAMA_DIVISI", kode);
                    if (!string.IsNullOrWhiteSpace(kode))
                        Divisions.Add(new FilterOption(kode, string.IsNullOrWhiteSpace(nama) ? kode : nama));
                }
            }
            if (gTask.Result.Success && gTask.Result.Data is not null)
            {
                foreach (var g in gTask.Result.Data)
                {
                    var kode = g.GetString("KODE_KELOMPOK");
                    var nama = g.GetString("NAMA_KELOMPOK", kode);
                    if (!string.IsNullOrWhiteSpace(kode))
                        Groups.Add(new FilterOption(kode, string.IsNullOrWhiteSpace(nama) ? kode : nama));
                }
            }
        }
        catch { /* graceful fallback to defaults */ }
        finally
        {
            _suppressFilterReload = false;
        }
    }

    private async Task LoadKpiSummaryAsync()
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(WarehouseCode)) parts.Add($"gudang={Uri.EscapeDataString(WarehouseCode.Trim())}");
        if (!string.IsNullOrWhiteSpace(SearchOrCode)) parts.Add($"q={Uri.EscapeDataString(SearchOrCode.Trim())}");
        if (!string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode)) parts.Add($"divisi={Uri.EscapeDataString(SelectedDivisionOption.Kode)}");
        if (!string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode)) parts.Add($"kelompok={Uri.EscapeDataString(SelectedGroupOption.Kode)}");
        if (!string.IsNullOrWhiteSpace(SelectedStockStatusOption?.Kode)) parts.Add($"stockStatus={Uri.EscapeDataString(SelectedStockStatusOption.Kode)}");
        var qs = parts.Count == 0 ? "" : "?" + string.Join("&", parts);
        var res = await _apiClient.GetRowAsync($"/api/inventory/gudang-summary{qs}");
        if (!res.Success || res.Data is null) return;

        KpiTotalSku = res.Data.GetInt("totalSku").ToString("N0", IdCulture);
        KpiLowStock = res.Data.GetInt("lowStock").ToString("N0", IdCulture);
        KpiEmptyStock = res.Data.GetInt("emptyOrMinusStock").ToString("N0", IdCulture);
        KpiExpiringSoon = res.Data.GetInt("expiring30Days").ToString("N0", IdCulture);
        KpiTotalValueHpp = res.Data.GetDecimal("totalStockValue");
        KpiTotalValuePositiveHpp = res.Data.GetDecimal("totalStockValuePositive");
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
            await EnsureLookupsLoadedAsync();

            if (SelectedTabIndex is 0 or 1)
                _ = LoadKpiSummaryAsync();

            switch (SelectedTabIndex)
            {
                case 0: await LoadGudangStockAsync(); break;
                case 1: await LoadExpiringItemsAsync(); break;
                case 2: await LoadAdjustmentsHistoryAsync(); break;
                case 3: await LoadWarehouseMutationsHistoryAsync(); break;
                case 4: await LoadBranchMutationsAsync(); break;
                case 5:
                    if (PromoSubModeIndex == 1) await LoadVouchersAsync();
                    else await LoadPromosAsync();
                    break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private string BuildGudangStockQueryString()
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(WarehouseCode)) parts.Add($"gudang={Uri.EscapeDataString(WarehouseCode.Trim())}");
        if (!string.IsNullOrWhiteSpace(SearchOrCode)) parts.Add($"q={Uri.EscapeDataString(SearchOrCode.Trim())}");
        if (!string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode)) parts.Add($"divisi={Uri.EscapeDataString(SelectedDivisionOption.Kode)}");
        if (!string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode)) parts.Add($"kelompok={Uri.EscapeDataString(SelectedGroupOption.Kode)}");
        if (!string.IsNullOrWhiteSpace(SelectedStockStatusOption?.Kode)) parts.Add($"stockStatus={Uri.EscapeDataString(SelectedStockStatusOption.Kode)}");
        if (!string.IsNullOrWhiteSpace(SortColumn)) parts.Add($"sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}");
        return string.Join("&", parts);
    }

    private InventoryRowModel MapGudangStockRow(DataRowItem r)
    {
        var kode = r.GetString("KODE_BARANG");
        var nama = r.GetString("NAMA_BARANG", kode);
        var gudang = r.GetString("KODE_GUDANG", "UTAMA");
        var stok = r.GetDecimal("STOK_AKHIR");
        var stokMin = r.GetDecimal("STOK_MIN");
        var stokMaks = r.GetDecimal("STOK_MAKS");
        var jmlReorder = r.GetDecimal("JML_REORDER");
        var hrgBeli = r.GetDecimal("HRG_BELI");
        var unitCost = r.GetDecimal("UNIT_COST");
        if (unitCost <= 0) unitCost = hrgBeli;
        var nilai = r.GetDecimal("NILAI_STOK");
        if (nilai == 0 && stok != 0 && unitCost > 0) nilai = stok * unitCost;
        var satuan = r.GetString("SATUAN", "PCS");
        var expRaw = r.GetString("EXP_DATE").Split('T')[0];
        var status = r.GetString("STATUS_STOK");
        if (string.IsNullOrWhiteSpace(status))
        {
            status = stok <= 0 ? "Habis" : (stokMin > 0 && stok <= stokMin ? "Kritis" : (stokMaks > 0 && stok > stokMaks ? "Over" : "Aman"));
        }

        return new InventoryRowModel
        {
            Col1 = kode,
            Col2 = nama,
            Col3 = gudang,
            Col4 = $"{stok.ToString("N2", IdCulture)} {satuan}",
            Col5 = $"{stokMin:N0} / {stokMaks:N0}",
            Col6 = $"Rp {nilai.ToString("N0", IdCulture)}",
            Col7 = string.IsNullOrWhiteSpace(expRaw) ? "-" : expRaw,
            StatusText = status,
            Kind = "stock",
            Key = kode,
            RawStok = stok,
            RawStokMin = stokMin,
            RawStokMaks = stokMaks,
            RawJmlReorder = jmlReorder,
            RawHrgBeli = hrgBeli,
            RawUnitCost = unitCost,
            RawNilaiStok = nilai,
            RawSatuan = satuan,
            RawGudang = gudang,
            RawExpDate = expRaw,
            RawDivisi = r.GetString("KODE_DIVISI"),
            RawKelompok = r.GetString("KODE_KELOMPOK"),
            CanSelect = true,
            IsSelected = _selectedMap.ContainsKey(kode)
        };
    }

    private async Task LoadGudangStockAsync()
    {
        var baseQs = BuildGudangStockQueryString();

        var loadedCount = 0;
        var collection = new IncrementalLoadingCollection<InventoryRowModel>(async (page, limit) =>
        {
            var qs = string.IsNullOrEmpty(baseQs) ? $"page={page}&limit={limit}" : $"page={page}&limit={limit}&{baseQs}";
            var res = await _apiClient.GetRowsAsync($"/api/inventory/gudang-stock?{qs}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat stok gudang.";
                return ([], false);
            }

            var list = new List<InventoryRowModel>(res.Data.Count);
            foreach (var r in res.Data)
                list.Add(MapGudangStockRow(r));
            loadedCount += list.Count;
            var total = res.Meta?.Total ?? loadedCount;
            var hasMore = res.Meta?.HasMore == true;
            TableFooterText = hasMore
                ? $"Menampilkan {loadedCount:N0} dari {total:N0} barang · Scroll ke bawah untuk memuat data berikutnya."
                : $"Menampilkan seluruh {total:N0} barang.";
            return (list, hasMore);
        }, pageSize: 60);

        await collection.LoadMoreItemsAsync(60);
        Rows = collection;
    }

    private async Task LoadExpiringItemsAsync()
    {
        int days = int.TryParse(SelectedExpiryDaysOption?.Kode, out var d) ? d : 30;
        var res = await _apiClient.GetExpiringReportAsync(days);
        if (!res.Success || res.Data is null)
        {
            ErrorKind = res.ErrorKind;
            ErrorMessage = res.Error ?? "Gagal memuat data barang kadaluarsa.";
            return;
        }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var kode = r.GetString("KODE_BARANG", r.GetString("kode_Barang"));
            var nama = r.GetString("NAMA_BARANG", r.GetString("nama_Barang", kode));
            if (!Matches(kode, nama)) continue;

            var expRaw = r.GetString("expDate", r.GetString("EXP_DATE")).Split('T')[0];
            var sisa = r.GetInt("sisaHari");
            if (sisa == 0 && !r.Fields.ContainsKey("sisaHari")) sisa = r.GetInt("SISA_HARI");
            var stok = r.GetDecimal("stokAkhir");
            if (stok == 0 && !r.Fields.ContainsKey("stokAkhir")) stok = r.GetDecimal("STOK_AKHIR");
            var hrg = r.GetDecimal("hrgBeli");
            if (hrg == 0 && !r.Fields.ContainsKey("hrgBeli")) hrg = r.GetDecimal("HRG_BELI");
            var risiko = stok > 0 ? stok * hrg : 0m;
            var status = sisa < 0 ? "Lewat" : sisa <= 7 ? "≤ 7 Hr" : sisa <= 30 ? "≤ 30 Hr" : "≤ 90 Hr";

            list.Add(new InventoryRowModel
            {
                Col1 = kode,
                Col2 = nama,
                Col3 = string.IsNullOrWhiteSpace(expRaw) ? "-" : expRaw,
                Col4 = sisa < 0 ? $"Lewat {Math.Abs(sisa)} hr" : $"{sisa} hari lagi",
                Col5 = stok.ToString("N0", IdCulture),
                Col6 = $"Rp {risiko.ToString("N0", IdCulture)}",
                Col7 = $"Rp {hrg.ToString("N0", IdCulture)}",
                StatusText = status,
                Kind = "stock",
                Key = kode,
                RawStok = stok,
                RawHrgBeli = hrg,
                RawExpDate = expRaw,
                CanSelect = true,
                IsSelected = _selectedMap.ContainsKey(kode)
            });
        }

        list = SortInventoryRows(list);
        _lastExpiringRows = list;
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 200);
        await Rows.LoadMoreItemsAsync(200);
    }

    private async Task LoadAdjustmentsHistoryAsync()
    {
        var jenis = SelectedOpnameJenisOption?.Kode ?? "opname";
        var qParam = string.IsNullOrWhiteSpace(SearchOrCode) ? "" : $"&q={Uri.EscapeDataString(SearchOrCode.Trim())}";
        var res = await _apiClient.GetRowsAsync($"/api/inventory/adjustments?jenis={Uri.EscapeDataString(jenis)}&limit=200{qParam}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat histori opname."; return; }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var ket = r.GetString("KETERANGAN", "-");
            var petugas = r.GetString("NAMA_KARYAWAN", "-");
            var tgl = r.GetString("TGL_TRANS").Split('T')[0];
            var skuCount = r.GetInt("ITEM_COUNT");
            var selQty = r.GetDecimal("SELISIH_QTY");
            var dampak = r.GetDecimal("DAMPAK_NILAI");
            var qtyText = selQty > 0 ? $"+{selQty:N0}" : selQty.ToString("N0", IdCulture);
            var nilaiText = dampak > 0 ? $"+Rp {dampak.ToString("N0", IdCulture)}" : (dampak < 0 ? $"-Rp {Math.Abs(dampak).ToString("N0", IdCulture)}" : "Rp 0");
            var status = dampak > 0 || selQty > 0 ? "Surplus" : (dampak < 0 || selQty < 0 ? "Susut" : "Seimbang");

            list.Add(new InventoryRowModel
            {
                Col1 = no,
                Col2 = ket,
                Col3 = tgl,
                Col4 = $"{skuCount:N0} SKU",
                Col5 = qtyText,
                Col6 = nilaiText,
                Col7 = petugas,
                StatusText = status,
                Kind = "opname",
                Key = no
            });
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 200);
        await Rows.LoadMoreItemsAsync(200);
    }

    private async Task LoadWarehouseMutationsHistoryAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/warehouse-mutations");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat histori mutasi gudang."; return; }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var km = r.GetString("KODE_MUTASI");
            var ket = r.GetString("CATATAN");
            if (!Matches(km, ket)) continue;
            list.Add(new InventoryRowModel
            {
                Col1 = km,
                Col2 = r.GetString("TGL_MUTASI").Split('T')[0],
                Col3 = $"{r.GetString("GUDANG_ASAL")} -> {r.GetString("GUDANG_TUJUAN")}",
                Col4 = r.GetString("MUSER"),
                Col5 = ket,
                Kind = "wmut",
                Key = km
            });
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    private async Task LoadBranchMutationsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/branch-mutations");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat mutasi cabang."; return; }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("KODE_MUTASI");
            if (string.IsNullOrWhiteSpace(no)) no = r.GetString("NOTRANS");
            var tgl = r.GetString("TGL_MUTASI");
            if (string.IsNullOrWhiteSpace(tgl)) tgl = r.GetString("TGL_TRANS");
            var st = r.GetString("STATUS", "Selesai");
            list.Add(new InventoryRowModel
            {
                Col1 = no,
                Col2 = tgl.Split('T')[0],
                Col3 = r.GetString("JENIS"),
                Col4 = $"{r.GetString("CABANG_ASAL")} -> {r.GetString("CABANG_TUJUAN")}",
                StatusText = st,
                Kind = "branch",
                Key = no
            });
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    private async Task LoadPromosAsync()
    {
        var res = await _apiClient.GetRowAsync("/api/inventory/promos");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat daftar promo."; return; }

        var list = new List<InventoryRowModel>();
        if (res.Data.Fields.TryGetValue("diskonJumlah", out var dj) && dj.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in dj.EnumerateArray())
            {
                var kb = item.TryGetProperty("KODE_BARANG", out var p1) ? p1.GetString()?.Trim() ?? "-" : "-";
                var jns = item.TryGetProperty("JENIS_DISKON", out var p2) ? p2.GetString()?.Trim() ?? "Diskon Qty" : "Diskon Qty";
                var op = item.TryGetProperty("OPERATOR", out var p3) ? p3.GetString()?.Trim() ?? ">=" : ">=";
                var jml = item.TryGetProperty("JUMLAH", out var p4) ? p4.ToString() : "0";
                var st = item.TryGetProperty("STATUS", out var p5) && p5.TryGetInt32(out var s) && s == 1 ? "Aktif" : "Nonaktif";
                list.Add(new InventoryRowModel { Col1 = kb, Col2 = jns, Col3 = $"{op} {jml}", Col4 = "Diskon Jumlah", StatusText = st, Kind = "qty", Key = kb });
            }
        }
        if (res.Data.Fields.TryGetValue("diskonPromo", out var dp) && dp.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in dp.EnumerateArray())
            {
                var kd = item.TryGetProperty("KODE_PROMO", out var p1) ? p1.GetString()?.Trim() ?? "-" : "-";
                var jp = item.TryGetProperty("JENIS_PERIODE", out var p2) ? p2.GetString()?.Trim() ?? "Per Tanggal" : "Per Tanggal";
                var dt = item.TryGetProperty("DARI_TGL", out var p3) ? (p3.GetString() ?? "").Split('T')[0] : "";
                var st = item.TryGetProperty("STATUS", out var p5) && p5.TryGetInt32(out var s) && s == 1 ? "Aktif" : "Nonaktif";
                list.Add(new InventoryRowModel { Col1 = kd, Col2 = jp, Col3 = dt, Col4 = "Promo Periode", StatusText = st, Kind = "promo", Key = kd });
            }
        }
        if (res.Data.Fields.TryGetValue("diskonTotal", out var dtot) && dtot.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in dtot.EnumerateArray())
            {
                var kd = item.TryGetProperty("KODE_PROMO", out var p1) ? p1.GetString()?.Trim() ?? "-" : "-";
                var op = item.TryGetProperty("OPERATOR", out var p2) ? p2.GetString()?.Trim() ?? ">=" : ">=";
                var nom = item.TryGetProperty("NOMINAL", out var p3) ? p3.ToString() : "0";
                var st = item.TryGetProperty("STATUS", out var p5) && p5.TryGetInt32(out var s) && s == 1 ? "Aktif" : "Nonaktif";
                list.Add(new InventoryRowModel { Col1 = kd, Col2 = "Total Belanja", Col3 = $"{op} Rp {nom}", Col4 = "Promo Total", StatusText = st, Kind = "total", Key = kd });
            }
        }
        if (res.Data.Fields.TryGetValue("barangBonus", out var bb) && bb.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in bb.EnumerateArray())
            {
                var kb = item.TryGetProperty("KODE_BARANG", out var p1) ? p1.GetString()?.Trim() ?? "-" : "-";
                var bonus = item.TryGetProperty("KODE_BARANG_BONUS", out var p2) ? p2.GetString()?.Trim() ?? "-" : "-";
                var op = item.TryGetProperty("OPERATOR", out var p3) ? p3.GetString()?.Trim() ?? ">=" : ">=";
                var jml = item.TryGetProperty("JUMLAH", out var p4) ? p4.ToString() : "0";
                var st = item.TryGetProperty("STATUS", out var p5) && p5.TryGetInt32(out var s) && s == 1 ? "Aktif" : "Nonaktif";
                list.Add(new InventoryRowModel { Col1 = kb, Col2 = $"Bonus: {bonus}", Col3 = $"{op} {jml}", Col4 = "Promo Bonus", StatusText = st, Kind = "bonus", Key = kb });
            }
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    private async Task LoadVouchersAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/vouchers");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat daftar voucher."; return; }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var kv = r.GetString("KODE_VOUCHER");
            list.Add(new InventoryRowModel
            {
                Col1 = kv,
                Col2 = $"Rp {r.GetDecimal("NILAI").ToString("N0", IdCulture)}",
                Col3 = $"Kuota: {r.GetInt("JML")}",
                Col4 = $"{r.GetString("TGL_MULAI").Split('T')[0]} s/d {r.GetString("TGL_AKHIR").Split('T')[0]}",
                StatusText = r.GetInt("STATUS") == 1 ? "Aktif" : "Nonaktif",
                Kind = "voucher",
                Key = kv
            });
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    // ==================== PANEL DETAIL KANAN (KARTU STOK, OPNAME, MUTASI) ====================
    public async Task OpenRowDetailAsync(InventoryRowModel row)
    {
        SelectedRow = row;
        if (SelectedTabIndex is 0 or 1)
        {
            IsDetailOpen = true;
            OnPropertyChanged(nameof(IsStockDetailMode));
            OnPropertyChanged(nameof(IsDocDetailMode));

            DetailTitle = row.Col2;
            DetailSubtitle = $"{row.Col1} · {row.RawGudang}";
            DetailStatus = string.IsNullOrWhiteSpace(row.StatusText) ? "Aman" : row.StatusText;
            DetailStokAkhir = $"{row.RawStok.ToString("N2", IdCulture)} {row.RawSatuan}";
            DetailStokMinMax = $"{row.RawStokMin:N0} / {row.RawStokMaks:N0}";
            var detailNilai = row.RawNilaiStok != 0 ? row.RawNilaiStok : row.RawStok * (row.RawUnitCost > 0 ? row.RawUnitCost : row.RawHrgBeli);
            DetailNilaiStok = $"Rp {detailNilai.ToString("N0", IdCulture)}";
            DetailExpDate = string.IsNullOrWhiteSpace(row.RawExpDate) ? "-" : row.RawExpDate;

            await Task.WhenAll(LoadItemWarehousesAsync(row.Col1), LoadKartuStokDetailAsync(row.Col1));
        }
        else if (SelectedTabIndex == 2)
        {
            IsDetailOpen = true;
            OnPropertyChanged(nameof(IsStockDetailMode));
            OnPropertyChanged(nameof(IsDocDetailMode));
            OnPropertyChanged(nameof(IsOpnameDetailMode));
            DetailTitle = $"Opname {row.Col1}";
            DetailSubtitle = $"{row.Col3} · {row.Col7}";
            DetailStatus = string.IsNullOrWhiteSpace(row.StatusText) ? "SO" : row.StatusText;
            await LoadDocDetailAsync(isOpname: true, row.Key);
        }
        else if (SelectedTabIndex == 3)
        {
            IsDetailOpen = true;
            OnPropertyChanged(nameof(IsStockDetailMode));
            OnPropertyChanged(nameof(IsDocDetailMode));
            OnPropertyChanged(nameof(IsOpnameDetailMode));
            DetailTitle = $"Mutasi {row.Col1}";
            DetailSubtitle = $"{row.Col2} · {row.Col3}";
            DetailStatus = "Mutasi";
            await LoadDocDetailAsync(isOpname: false, row.Key);
        }
    }

    private async Task LoadItemWarehousesAsync(string kodeBarang)
    {
        DetailWarehouses.Clear();
        var res = await _apiClient.GetRowsAsync($"/api/inventory/item-warehouses/{Uri.EscapeDataString(kodeBarang)}");
        if (!res.Success || res.Data is null) return;
        foreach (var r in res.Data)
        {
            DetailWarehouses.Add(new WarehouseStockBreakdownItem(
                r.GetString("KODE_GUDANG"),
                r.GetString("NAMA_GUDANG", r.GetString("KODE_GUDANG")),
                $"{r.GetDecimal("STOK_AKHIR").ToString("N2", IdCulture)}"));
        }
    }

    [RelayCommand]
    public async Task ReloadKartuStokAsync()
    {
        if (SelectedRow is null || SelectedTabIndex is not (0 or 1)) return;
        await LoadKartuStokDetailAsync(SelectedRow.Col1);
    }

    private async Task LoadKartuStokDetailAsync(string kodeBarang)
    {
        IsDetailBusy = true;
        DetailError = null;
        KartuStokLines.Clear();
        IsKartuStokEmpty = false;
        try
        {
            var from = KartuStokFromDate.ToString("yyyy-MM-dd");
            var to = KartuStokToDate.ToString("yyyy-MM-dd");
            var res = await _apiClient.GetRowsAsync($"/api/inventory/kartu-stok/{Uri.EscapeDataString(kodeBarang)}?page=1&limit=80&from={from}&to={to}");
            if (!res.Success || res.Data is null)
            {
                DetailError = res.Error ?? "Gagal memuat kartu stok.";
                return;
            }
            foreach (var r in res.Data)
            {
                var masuk = r.GetDecimal("STOK_MASUK");
                if (masuk == 0) masuk = r.GetDecimal("MASUK");
                var keluar = r.GetDecimal("STOK_KELUAR");
                if (keluar == 0) keluar = r.GetDecimal("KELUAR");
                KartuStokLines.Add(new KartuStokLineItem(
                    r.GetString("TGL_TRANS").Split('T')[0],
                    r.GetString("NOTRANS", r.GetString("NO_TRANS")),
                    r.GetString("JENIS_TRANS", r.GetString("KODE_PERIODE", "-")),
                    masuk > 0 ? $"+{masuk:N0}" : "-",
                    keluar > 0 ? $"-{keluar:N0}" : "-",
                    r.GetDecimal("STOK_AKHIR").ToString("N0", IdCulture)));
            }
            IsKartuStokEmpty = KartuStokLines.Count == 0;
        }
        finally
        {
            IsDetailBusy = false;
        }
    }

    private static decimal JsonDec(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.Number && p.TryGetDecimal(out var d))
                return d;
        }
        return 0m;
    }

    private static string JsonStr(JsonElement el, params string[] names)
    {
        foreach (var n in names)
        {
            if (el.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String)
                return p.GetString()?.Trim() ?? string.Empty;
        }
        return string.Empty;
    }

    private void ApplyDocDetailFilter()
    {
        DetailDocLines.Clear();
        IEnumerable<InventoryDocDetailLine> src = _allDocDetailLines;
        if (SelectedTabIndex == 2 && OnlyChangedOpnameItems)
            src = src.Where(l => l.Selisih != 0m);
        foreach (var line in src)
            DetailDocLines.Add(line);
        IsDocDetailEmpty = DetailDocLines.Count == 0;
    }

    private async Task LoadDocDetailAsync(bool isOpname, string key)
    {
        IsDetailBusy = true;
        DetailError = null;
        _allDocDetailLines.Clear();
        DetailDocLines.Clear();
        IsDocDetailEmpty = false;
        DetailOpnameSkuText = "0 SKU";
        DetailOpnameSurplusText = "+Rp 0";
        DetailOpnameSusutText = "-Rp 0";
        DetailOpnameNetoText = "Rp 0";
        try
        {
            var res = isOpname
                ? await _apiClient.GetStockAdjustmentDetailAsync(key)
                : await _apiClient.GetWarehouseMutationDetailAsync(key);
            if (!res.Success || res.Data is null)
            {
                DetailError = res.Error ?? "Gagal memuat rincian dokumen.";
                return;
            }

            decimal totalSurplus = 0m, totalSusut = 0m;
            int changedCount = 0;

            if (res.Data.Fields.TryGetValue("items", out var itemsElem) && itemsElem.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in itemsElem.EnumerateArray())
                {
                    var kd = JsonStr(it, "KODE_BARANG", "kode_Barang");
                    if (string.IsNullOrEmpty(kd)) kd = "-";
                    var nm = JsonStr(it, "NAMA_BARANG", "nama_Barang");
                    if (string.IsNullOrEmpty(nm)) nm = kd;

                    if (isOpname)
                    {
                        var asli = JsonDec(it, "STOK_ASLI", "stok_Asli");
                        var masuk = JsonDec(it, "STOK_MASUK", "stok_Masuk");
                        var keluar = JsonDec(it, "STOK_KELUAR", "stok_Keluar");
                        var selisih = masuk - keluar;
                        var fisik = asli + selisih;
                        var hpp = JsonDec(it, "HPP", "hpp");
                        var nilai = selisih * hpp;

                        if (selisih != 0m) changedCount++;
                        totalSurplus += masuk * hpp;
                        totalSusut += keluar * hpp;

                        var selStr = selisih > 0 ? $"+{selisih:N0}" : selisih.ToString("N0", IdCulture);
                        var valStr = nilai > 0 ? $"+Rp {nilai.ToString("N0", IdCulture)}" : (nilai < 0 ? $"-Rp {Math.Abs(nilai).ToString("N0", IdCulture)}" : "Rp 0");
                        _allDocDetailLines.Add(new InventoryDocDetailLine(
                            kd, nm,
                            $"Sis {asli:N0} → Fis {fisik:N0} ({selStr})",
                            $"HPP Rp {hpp:N0} · {valStr}",
                            asli, fisik, selisih, hpp, nilai));
                    }
                    else
                    {
                        var qty = JsonDec(it, "QTY", "JUMLAH", "qty", "jumlah");
                        _allDocDetailLines.Add(new InventoryDocDetailLine(kd, nm, $"Qty: {qty:N0}", ""));
                    }
                }
            }

            if (isOpname)
            {
                var neto = totalSurplus - totalSusut;
                DetailOpnameSkuText = $"{_allDocDetailLines.Count:N0} ({changedCount:N0} beda)";
                DetailOpnameSurplusText = $"+Rp {totalSurplus.ToString("N0", IdCulture)}";
                DetailOpnameSusutText = $"-Rp {totalSusut.ToString("N0", IdCulture)}";
                DetailOpnameNetoText = neto > 0 ? $"+Rp {neto.ToString("N0", IdCulture)}" : (neto < 0 ? $"-Rp {Math.Abs(neto).ToString("N0", IdCulture)}" : "Rp 0");
            }

            ApplyDocDetailFilter();
        }
        finally
        {
            IsDetailBusy = false;
        }
    }

    [RelayCommand]
    private void CloseDetail()
    {
        IsDetailOpen = false;
        OnPropertyChanged(nameof(IsStockDetailMode));
        OnPropertyChanged(nameof(IsDocDetailMode));
        OnPropertyChanged(nameof(IsOpnameDetailMode));
    }

    [RelayCommand]
    private async Task PrintOpnamePdfAsync()
    {
        if (SelectedRow is null || SelectedTabIndex != 2) return;
        IsDetailBusy = true;
        DetailError = null;
        try
        {
            var endpoint = $"/api/inventory/adjustments/{Uri.EscapeDataString(SelectedRow.Key)}/pdf";
            var res = await _apiClient.DownloadBytesAsync(endpoint);
            if (!res.Success || res.Data is null || res.Data.Length < 4)
            {
                DetailError = res.Error ?? "Gagal membuat PDF Berita Acara Opname.";
                return;
            }
            var viewer = Ioc.Default.GetRequiredService<IPdfViewerService>();
            viewer.OpenPdfBytes(res.Data, $"Berita Acara Opname — {SelectedRow.Key}", $"berita_acara_opname_{SelectedRow.Key}.pdf", PdfPrintProfile.DocumentA4, $"opname:{SelectedRow.Key}");
        }
        catch (Exception ex)
        {
            DetailError = ex.Message;
        }
        finally
        {
            IsDetailBusy = false;
        }
    }

    [RelayCommand]
    private async Task PrintKartuStokPdfAsync()
    {
        if (SelectedRow is null) return;
        IsDetailBusy = true;
        DetailError = null;
        try
        {
            var from = KartuStokFromDate.ToString("yyyy-MM-dd");
            var to = KartuStokToDate.ToString("yyyy-MM-dd");
            var endpoint = $"/api/reports/pdf/item-history?from={from}&to={to}&q={Uri.EscapeDataString(SelectedRow.Col1)}";
            var res = await _apiClient.DownloadBytesAsync(endpoint);
            if (!res.Success || res.Data is null || res.Data.Length < 4)
            {
                DetailError = res.Error ?? "Gagal membuat PDF Kartu Stok.";
                return;
            }
            var viewer = Ioc.Default.GetRequiredService<IPdfViewerService>();
            viewer.OpenPdfBytes(res.Data, $"Kartu Stok — {SelectedRow.Col2}", $"kartu_stok_{SelectedRow.Col1}_{DateTime.Now:yyyyMMdd}.pdf", PdfPrintProfile.DocumentA4, $"kartu-stok:{SelectedRow.Col1}");
        }
        catch (Exception ex)
        {
            DetailError = ex.Message;
        }
        finally
        {
            IsDetailBusy = false;
        }
    }

    // ==================== MULTI-SELECT BULK HELPERS ====================
    public void ToggleSelectRow(InventoryRowModel row)
    {
        if (!row.CanSelect) return;
        if (row.IsSelected)
            _selectedMap[row.Key] = row;
        else
            _selectedMap.Remove(row.Key);
        UpdateSelectionSummary();
    }

    public async Task SetAllFilteredSelectedAsync(bool selectAll)
    {
        if (!selectAll)
        {
            ClearSelection();
            return;
        }

        if (SelectedTabIndex == 1)
        {
            _selectedMap.Clear();
            foreach (var row in _lastExpiringRows)
            {
                if (!row.CanSelect || string.IsNullOrEmpty(row.Key)) continue;
                row.IsSelected = true;
                _selectedMap[row.Key] = row;
            }
            if (Rows is not null)
            {
                foreach (var r in Rows)
                    if (r.CanSelect) r.IsSelected = _selectedMap.ContainsKey(r.Key);
            }
            UpdateSelectionSummary();
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var qs = BuildGudangStockQueryString();
            var url = string.IsNullOrEmpty(qs)
                ? "/api/inventory/gudang-stock/all"
                : $"/api/inventory/gudang-stock/all?{qs}";

            var res = await _apiClient.GetRowsAsync(url);
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat seluruh data terfilter.";
                return;
            }

            _selectedMap.Clear();
            foreach (var r in res.Data)
            {
                var row = MapGudangStockRow(r);
                if (string.IsNullOrEmpty(row.Key)) continue;
                row.IsSelected = true;
                _selectedMap[row.Key] = row;
            }

            if (Rows is not null)
            {
                foreach (var r in Rows)
                {
                    if (!r.CanSelect) continue;
                    r.IsSelected = _selectedMap.ContainsKey(r.Key);
                }
            }

            UpdateSelectionSummary();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void ClearSelection()
    {
        foreach (var r in _selectedMap.Values) r.IsSelected = false;
        _selectedMap.Clear();
        if (Rows is not null)
        {
            foreach (var r in Rows)
                r.IsSelected = false;
        }
        UpdateSelectionSummary();
    }

    public IReadOnlyList<InventoryRowModel> GetSelectedRows() => [.. _selectedMap.Values];

    private void UpdateSelectionSummary()
    {
        HasSelection = _selectedMap.Count > 0;
        SelectionSummaryText = $"{_selectedMap.Count} barang terpilih";
    }

    private List<InventoryRowModel> SortInventoryRows(List<InventoryRowModel> list)
    {
        Func<InventoryRowModel, string?> selector = SortColumn switch
        {
            "col1" => r => r.Col1,
            "col2" => r => r.Col2,
            "col3" => r => r.Col3,
            "col4" => r => r.Col4,
            "col5" => r => r.Col5,
            "col6" => r => r.Col6,
            "col7" => r => r.Col7,
            "status" => r => r.StatusText,
            _ => r => r.Col1
        };
        return NaturalSortHelper.Sort(list, selector, SortDescending);
    }

    private bool Matches(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(SearchOrCode)) return true;
        var q = SearchOrCode.Trim();
        return a.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    // ==================== CRUD ACTIONS (PRESERVED) ====================
    public async Task<bool> SaveOpnameAsync(StockAdjustmentRequest req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/adjustments", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan stok opname."; return false; }
        StatusMessage = "Stok opname berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveWarehouseMutationAsync(WarehouseMutationRequest req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/warehouse-mutations", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan mutasi gudang."; return false; }
        StatusMessage = "Mutasi antar gudang berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> BulkUpdateThresholdsAsync(IReadOnlyList<string> kodes, decimal? stokMin, decimal? stokMaks, decimal? jmlReorder)
    {
        var payload = new { kodeBarangs = kodes, stokMin, stokMaks, jmlReorder };
        var res = await _apiClient.PostAsync("/api/inventory/bulk-stock-thresholds", payload);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal memperbarui Stok Min/Maks/Reorder."; return false; }
        StatusMessage = $"Berhasil memperbarui batas stok untuk {kodes.Count} barang.";
        ClearSelection();
        await LoadAsync();
        return true;
    }

    public async Task<bool> BulkUpdateExpiryAsync(IReadOnlyList<string> kodes, DateTime? expDate, bool clearExpiry)
    {
        var payload = new { kodeBarangs = kodes, expDate, clearExpiry };
        var res = await _apiClient.PostAsync("/api/inventory/bulk-expiry", payload);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal memperbarui tanggal expired."; return false; }
        StatusMessage = clearExpiry
            ? $"Berhasil mengosongkan tanggal expired untuk {kodes.Count} barang."
            : $"Berhasil mengatur tanggal expired ({expDate:dd MMM yyyy}) untuk {kodes.Count} barang.";
        ClearSelection();
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveBranchMutationAsync(BranchMutationRequest req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/branch-mutations", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan mutasi cabang."; return false; }
        StatusMessage = "Mutasi cabang berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SavePromoQtyAsync(PromoQtyRequest req, bool isEdit = false)
    {
        var res = isEdit
            ? await _apiClient.PutAsync($"/api/inventory/promos/qty/{Uri.EscapeDataString(req.KodeBarang)}", req)
            : await _apiClient.PostAsync("/api/inventory/promos/qty", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan promo."; return false; }
        StatusMessage = "Aturan promo berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SavePromoPeriodAsync(object req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/promos/promo", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan promo periode."; return false; }
        StatusMessage = "Promo periode berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SavePromoTotalAsync(object req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/promos/total", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan promo total."; return false; }
        StatusMessage = "Promo total belanja berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SavePromoBonusAsync(object req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/promos/bonus", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan promo bonus."; return false; }
        StatusMessage = "Promo bonus barang berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeletePromoAsync(string kind, string key)
    {
        var res = await _apiClient.DeleteAsync($"/api/inventory/promos/{kind}/{Uri.EscapeDataString(key)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus promo."; return false; }
        StatusMessage = $"Promo {key} berhasil dihapus.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> ReceiveBranchMutationAsync(string kodeMutasi)
    {
        var res = await _apiClient.PutAsync($"/api/inventory/branch-mutations/{Uri.EscapeDataString(kodeMutasi)}/receive", new { });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal konfirmasi terima mutasi cabang."; return false; }
        StatusMessage = $"Mutasi cabang {kodeMutasi} dikonfirmasi Diterima.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveVoucherAsync(VoucherRequest req, bool isEdit = false)
    {
        var res = isEdit
            ? await _apiClient.PutAsync($"/api/inventory/vouchers/{Uri.EscapeDataString(req.KodeVoucher)}", req)
            : await _apiClient.PostAsync("/api/inventory/vouchers", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan voucher."; return false; }
        StatusMessage = $"Voucher {req.KodeVoucher} disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteVoucherAsync(string kodeVoucher)
    {
        var res = await _apiClient.DeleteAsync($"/api/inventory/vouchers/{Uri.EscapeDataString(kodeVoucher)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus voucher."; return false; }
        StatusMessage = $"Voucher {kodeVoucher} berhasil dihapus.";
        await LoadAsync();
        return true;
    }
}
