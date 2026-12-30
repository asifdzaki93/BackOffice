using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Contracts.Services;
using BackOffice.Controls;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record TransactionChildItemRow(
    string Sku,
    string NamaBarang,
    string QtySatuan,
    string Harga,
    string Diskon,
    string Subtotal);

public sealed partial class ReportTableRow : ObservableObject
{
    public string Col1 { get; }
    public string Col2 { get; }
    public string Col3 { get; }
    public string Col4 { get; }
    public string Col5 { get; }
    public string Col6 { get; }
    public string StatusText { get; }
    public bool ShowCol5 { get; }
    public bool ShowCol6 { get; }
    public bool ShowStatus { get; }
    public string RawKey { get; }
    public string Col7 { get; }
    public bool ShowCol7 { get; }
    public bool Col3Right { get; }
    public bool IsExpandable { get; }
    public bool ShowCol3Left => !Col3Right;

    public ObservableCollection<TransactionChildItemRow> ChildItems { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ExpandGlyph))]
    private bool _isExpanded;

    [ObservableProperty]
    private bool _isLoadingChildren;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChildError))]
    private string? _childError;

    public bool HasChildError => !string.IsNullOrWhiteSpace(ChildError);

    public string ExpandGlyph => IsExpanded ? "\uE70D" : "\uE76C";

    public ReportTableRow(
        string col1,
        string col2,
        string col3,
        string col4,
        string col5,
        string col6,
        string statusText = "",
        bool showCol5 = true,
        bool showCol6 = true,
        bool showStatus = false,
        string rawKey = "",
        string col7 = "",
        bool showCol7 = false,
        bool col3Right = false,
        bool isExpandable = false)
    {
        Col1 = col1;
        Col2 = col2;
        Col3 = col3;
        Col4 = col4;
        Col5 = col5;
        Col6 = col6;
        StatusText = statusText;
        ShowCol5 = showCol5;
        ShowCol6 = showCol6;
        ShowStatus = showStatus;
        RawKey = rawKey;
        Col7 = col7;
        ShowCol7 = showCol7;
        Col3Right = col3Right;
        IsExpandable = isExpandable;
    }
}

public sealed record ProductTransactionItem(
    string Notrans,
    string TanggalJam,
    string PelangganKasir,
    string Metode,
    string QtyHarga,
    string DiskonText,
    string Subtotal,
    string Tipe,
    bool HasDiskon);

public sealed record DivisionRankItem(
    string Name,
    string Subtitle,
    string AmountText,
    string PercentText,
    double ProgressPercent);

public sealed record GroupFilterRecord(string Kode, string Nama, string KodeDivisi);

public partial class ReportsPageViewModel : ObservableRecipient, IDisposable
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly HashSet<string> PdfReportKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "profit-loss", "profit-loss-monthly", "posisi-stok", "sales-by-hour", "sales-by-division",
        "sales-by-payment", "sales-by-card", "sales-by-product", "sales-detail",
        "top-items", "top-revenue", "low-stock", "over-stock",
        "zero-stock", "dead-stock", "stock-valuation",
        "sales-by-group", "salesman-commission", "loyalty-redemptions",
        "item-history", "service-orders", "expiring", "forecast", "consignment-sales",
        "purchasing-summary", "purchasing-by-supplier", "purchasing-returns"
    };

    private static readonly Dictionary<string, FilterOption[]> HubModesMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sales-products"] =
        [
            new("sales-by-product", "Per Produk"),
            new("sales-by-division", "Per Divisi"),
            new("sales-by-group", "Per Kelompok"),
            new("sales-detail", "Detail Transaksi")
        ],
        ["profit-loss"] =
        [
            new("profit-loss", "Harian"),
            new("profit-loss-monthly", "Bulanan")
        ],
        ["time-payment"] =
        [
            new("sales-by-hour", "Per Jam"),
            new("sales-by-payment", "Per Cara Bayar"),
            new("sales-by-card", "Detail Kartu")
        ],
        ["stock-health"] =
        [
            new("posisi-stok", "Semua"),
            new("low-stock", "Minimum"),
            new("over-stock", "Over Stok"),
            new("zero-stock", "Kosong"),
            new("dead-stock", "Dead Stock"),
            new("stock-valuation", "Nilai Modal"),
            new("expiring", "Akan Expired"),
            new("forecast", "Forecast")
        ],
        ["purchasing"] =
        [
            new("purchasing-summary", "Transaksi Pembelian"),
            new("purchasing-by-supplier", "Per Pemasok"),
            new("purchasing-returns", "Retur Pembelian")
        ],
        ["consignment-team"] =
        [
            new("consignment-sales", "Konsinyasi"),
            new("salesman-commission", "Komisi Salesman")
        ]
    };

    public IReadOnlyList<FilterOption> HubOptions { get; } =
    [
        new("sales-products", "Penjualan & Performa Produk"),
        new("profit-loss", "Laba, Rugi & Tren"),
        new("time-payment", "Waktu & Metode Bayar"),
        new("stock-health", "Kesehatan Stok & Restock"),
        new("purchasing", "Pembelian & Belanja Pemasok"),
        new("consignment-team", "Konsinyasi & Kinerja Tim")
    ];

    public ObservableCollection<FilterOption> ModeOptions { get; } = [];

    [ObservableProperty] private FilterOption? _selectedHubOption;
    public bool ShowModeSelector => ModeOptions.Count > 1;

    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly INavigationService _navigationService;
    private CancellationTokenSource? _loadCts;
    private CancellationTokenSource? _detailCts;
    private bool _divisionsLoaded;
    private bool _groupsLoaded;
    private readonly List<GroupFilterRecord> _allGroups = [];
    private bool _isInitializing;

    public void CancelPendingOperations()
    {
        try
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
        }
        catch (ObjectDisposedException) { }
        try
        {
            _detailCts?.Cancel();
            _detailCts?.Dispose();
            _detailCts = null;
        }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        CancelPendingOperations();
        GC.SuppressFinalize(this);
    }

    public IReadOnlyList<FilterOption> ReportOptions { get; } =
    [
        new("profit-loss", "Laba / Rugi Harian"),
        new("posisi-stok", "Posisi Stok"),
        new("sales-by-hour", "Penjualan per Jam"),
        new("sales-by-division", "Penjualan per Divisi"),
        new("sales-by-payment", "Penjualan per Cara Bayar"),
        new("sales-by-card", "Penjualan per Kartu"),
        new("sales-by-product", "Penjualan per Produk"),
        new("top-items", "Barang Terlaris (Qty)"),
        new("top-revenue", "Barang Omzet Tertinggi"),
        new("low-stock", "Stok Minimum"),
        new("over-stock", "Over Stok"),
        new("zero-stock", "Stok Kosong"),
        new("dead-stock", "Dead Stock"),
        new("stock-valuation", "Nilai Persediaan"),
        new("salesman-commission", "Komisi Salesman"),
        new("loyalty-redemptions", "Penukaran Poin, Voucher & Hadiah"),
        new("item-history", "Histori Transaksi Barang"),
        new("service-orders", "Laporan Jasa / Service"),
        new("expiring", "Barang Akan Expired"),
        new("forecast", "Forecast & Reorder"),
        new("sales-by-group", "Penjualan per Kelompok"),
        new("consignment-sales", "Penjualan & Settlement Konsinyasi")
    ];

    public IReadOnlyList<FilterOption> PeriodOptions { get; } =
    [
        new("today", "Hari Ini"),
        new("7d", "7 Hari"),
        new("30d", "30 Hari"),
        new("month", "Bulan Ini"),
        new("year", "Tahun Ini"),
        new("custom", "Kustom")
    ];

    public IReadOnlyList<FilterOption> DeadStockDayOptions { get; } =
    [
        new("30", "30 Hari"),
        new("60", "60 Hari"),
        new("90", "90 Hari"),
        new("180", "180 Hari")
    ];

    public ObservableCollection<FilterOption> Divisions { get; } = [new("", "Semua Divisi")];
    public ObservableCollection<FilterOption> Groups { get; } = [new("", "Semua Kelompok")];
    [ObservableProperty]
    private IncrementalLoadingCollection<ReportTableRow>? _rows;
    public ObservableCollection<DivisionRankItem> Breakdowns { get; } = [];
    public ObservableCollection<ProductTransactionItem> ProductTransactions { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedReportKey))]
    [NotifyPropertyChangedFor(nameof(IsDateFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsDivisionFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsGroupFilterVisible))]
    [NotifyPropertyChangedFor(nameof(ShowSecondaryFilterRow))]
    [NotifyPropertyChangedFor(nameof(IsSearchFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsDeadStockDaysVisible))]
    [NotifyPropertyChangedFor(nameof(IsProductSalesReport))]
    [NotifyPropertyChangedFor(nameof(ShowLeftPanel))]
    [NotifyPropertyChangedFor(nameof(HasPdfReport))]
    private FilterOption? _selectedReportOption;

    [ObservableProperty] private FilterOption? _selectedPeriodOption;
    [ObservableProperty] private FilterOption? _selectedDivisionOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SelectedCategoryKey))]
    private FilterOption? _selectedGroupOption;
    [ObservableProperty] private FilterOption? _selectedDeadStockDaysOption;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.Date;
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now.Date;

    // Filter khusus Penjualan per Produk
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasProductSearchQuery))]
    private string _productSearchQuery = string.Empty;
    [ObservableProperty] private bool _includeZeroSales;

    // Panel Samping Kanan Drill-down Produk
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLeftPanel))]
    private bool _isProductDetailOpen;
    [ObservableProperty] private bool _isProductDetailBusy;
    [ObservableProperty] private string? _productDetailError;
    [ObservableProperty] private string _detailKode = string.Empty;
    [ObservableProperty] private string _detailBarcode = string.Empty;
    [ObservableProperty] private string _detailNama = string.Empty;
    [ObservableProperty] private string _detailMetaLine = string.Empty;
    [ObservableProperty] private string _detailHrgBeli = "Rp 0";
    [ObservableProperty] private string _detailHrgJual = "Rp 0";
    [ObservableProperty] private string _detailQtyJual = "0";
    [ObservableProperty] private string _detailQtyRetur = "0";
    [ObservableProperty] private string _detailQtyBersih = "0";
    [ObservableProperty] private string _detailDiskon = "Rp 0";
    [ObservableProperty] private string _detailOmzet = "Rp 0";
    [ObservableProperty] private string _detailHpp = "Rp 0";
    [ObservableProperty] private string _detailLaba = "Rp 0";
    [ObservableProperty] private string _detailMargin = "0%";
    [ObservableProperty] private string _detailTxFooter = string.Empty;
    [ObservableProperty] private bool _isProductDetailEmpty;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _userLabel = "Admin";
    [ObservableProperty] private string _reportSubtitle = "Analisis penjualan, stok & performa bisnis";

    // 4 Dynamic KPI Cards
    [ObservableProperty] private string _kpi1Title = "Omzet Bersih";
    [ObservableProperty] private string _kpi1Value = "Rp 0";
    [ObservableProperty] private string _kpi1Sub = string.Empty;
    [ObservableProperty] private string _kpi2Title = "HPP Bersih";
    [ObservableProperty] private string _kpi2Value = "Rp 0";
    [ObservableProperty] private string _kpi2Sub = string.Empty;
    [ObservableProperty] private string _kpi3Title = "Laba Kotor";
    [ObservableProperty] private string _kpi3Value = "Rp 0";
    [ObservableProperty] private string _kpi3Sub = string.Empty;
    [ObservableProperty] private double _kpi3Progress;
    [ObservableProperty] private bool _showKpi3Progress;
    [ObservableProperty] private string _kpi4Title = "Rata-rata Struk";
    [ObservableProperty] private string _kpi4Value = "Rp 0";
    [ObservableProperty] private string _kpi4Sub = string.Empty;

    // Contextual Chart
    [ObservableProperty] private bool _hasChart;
    [ObservableProperty] private string _chartTitle = "Tren Laporan";
    [ObservableProperty] private string _chartSubtitle = string.Empty;
    [ObservableProperty] private string _primarySeriesLabel = "Omzet";
    [ObservableProperty] private string _secondarySeriesLabel = "Laba";
    [ObservableProperty] private bool _showLineSeries = true;
    [ObservableProperty] private bool _isCurrencyChart = true;
    [ObservableProperty] private IList<ComboPointItem> _chartPoints = [];

    // Breakdown Panel
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLeftPanel))]
    private bool _hasBreakdowns;
    [ObservableProperty] private string _breakdownTitle = "Ringkasan Komposisi";
    [ObservableProperty] private string _footnote = string.Empty;

    // Category Pie Chart (bawah Kontribusi Divisi)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowLeftPanel))]
    private bool _hasCategoryPie;
    [ObservableProperty] private string _categoryPieTitle = "Komposisi Kelompok Kategori";
    [ObservableProperty] private IList<CategoryPieSliceItem> _categoryPieItems = [];

    // Dynamic Table Columns
    [ObservableProperty] private string _tableTitle = "Data Laporan Terpilih";
    [ObservableProperty] private string _col1Header = "Kode";
    [ObservableProperty] private string _col2Header = "Keterangan";
    [ObservableProperty] private string _col3Header = "Info";
    [ObservableProperty] private string _col4Header = "Nilai 1";
    [ObservableProperty] private string _col5Header = "Nilai 2";
    [ObservableProperty] private string _col6Header = "Nilai 3";
    [ObservableProperty] private string _col7Header = "Laba";
    [ObservableProperty] private string _statusHeader = "Status";
    [ObservableProperty] private bool _showCol5 = true;
    [ObservableProperty] private bool _showCol6 = true;
    [ObservableProperty] private bool _showCol7;
    [ObservableProperty] private bool _showStatusCol;
    [ObservableProperty] private bool _isCol3RightAligned;
    [ObservableProperty] private string _tableFooterText = string.Empty;
    [ObservableProperty] private string _tableBadgeText = "Memuat bertahap · CSV lengkap";
    [ObservableProperty] private bool _isEmpty;
    [ObservableProperty] private string _sortColumn = string.Empty;
    [ObservableProperty] private bool _sortDescending;
    private bool _forceServerRefresh = true;

    public string SelectedReportKey => SelectedReportOption?.Kode ?? "profit-loss";
    public string SelectedCategoryKey => SelectedGroupOption?.Kode ?? string.Empty;

    public bool IsProductSalesReport => SelectedReportKey == "sales-by-product";
    public bool HasProductSearchQuery => !string.IsNullOrWhiteSpace(ProductSearchQuery);

    public bool IsDateFilterVisible => SelectedReportKey is
        "profit-loss" or "profit-loss-monthly" or "sales-by-hour" or "sales-by-division" or
        "sales-by-payment" or "sales-by-card" or "sales-by-product" or "sales-detail" or
        "top-items" or "top-revenue" or "sales-by-group" or
        "salesman-commission" or "loyalty-redemptions" or "service-orders" or
        "consignment-sales" or "purchasing-summary" or "purchasing-by-supplier" or "purchasing-returns";

    public bool IsDivisionFilterVisible => SelectedReportKey is
        "profit-loss" or "profit-loss-monthly" or "posisi-stok" or "sales-by-product" or
        "top-items" or "top-revenue" or
        "low-stock" or "over-stock" or "zero-stock" or
        "dead-stock" or "stock-valuation" or "expiring" or "forecast";

    public bool IsGroupFilterVisible => IsDivisionFilterVisible;
    public bool IsSearchFilterVisible => SelectedReportKey is
        "sales-by-product" or "sales-detail" or "purchasing-summary" or "purchasing-by-supplier" or "purchasing-returns" or "consignment-sales";
    public bool ShowSecondaryFilterRow => IsDivisionFilterVisible || IsSearchFilterVisible || IsDeadStockDaysVisible;
    public bool IsDeadStockDaysVisible => SelectedReportKey is "dead-stock" or "expiring" or "forecast";
    public bool ShowLeftPanel => (HasBreakdowns || HasCategoryPie) && !(IsProductSalesReport && IsProductDetailOpen);

    public bool CanExportCsv => true;
    public bool HasPdfReport => PdfReportKeys.Contains(SelectedReportKey);

    public ReportsPageViewModel(IKasirApiClient apiClient, ISessionService sessionService, INavigationService navigationService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isInitializing = true;
        SelectedHubOption = HubOptions[0];
        PopulateModesForHub(SelectedHubOption.Kode);
        SelectedReportOption = ModeOptions[0]; // sales-by-product (Default)
        SelectedPeriodOption = PeriodOptions[0]; // Hari Ini
        SelectedDivisionOption = Divisions[0];
        SelectedGroupOption = Groups[0];
        SelectedDeadStockDaysOption = DeadStockDayOptions[0]; // 30 Hari
        ApplyColumnHeaders(SelectedReportKey);
        _isInitializing = false;
    }

    private void PopulateModesForHub(string hubKey)
    {
        ModeOptions.Clear();
        if (HubModesMap.TryGetValue(hubKey, out var modes))
        {
            foreach (var m in modes) ModeOptions.Add(m);
        }
        OnPropertyChanged(nameof(ShowModeSelector));
    }

    partial void OnSelectedHubOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        _isInitializing = true;
        try
        {
            PopulateModesForHub(value.Kode);
            SelectedReportOption = ModeOptions.FirstOrDefault();
            if (SelectedReportOption is not null)
                ApplyColumnHeaders(SelectedReportOption.Kode);
            SortColumn = string.Empty;
            SortDescending = false;
            _forceServerRefresh = true;
            CloseProductDetail();
            if (!IsProductSalesReport) IncludeZeroSales = false;
            if (!IsSearchFilterVisible) ProductSearchQuery = string.Empty;
            // Default periode: 30 hari untuk hub Pembelian / Laba-Rugi / Tim agar data langsung bermakna
            if (value.Kode is "purchasing" or "consignment-team" or "profit-loss" && SelectedPeriodOption?.Kode == "today")
            {
                SelectedPeriodOption = PeriodOptions[2]; // 30 Hari
                FromDate = DateTimeOffset.Now.Date.AddDays(-29);
                ToDate = DateTimeOffset.Now.Date;
            }
        }
        finally
        {
            _isInitializing = false;
        }
        OnPropertyChanged(nameof(SelectedReportKey));
        OnPropertyChanged(nameof(IsDateFilterVisible));
        OnPropertyChanged(nameof(IsDivisionFilterVisible));
        OnPropertyChanged(nameof(IsGroupFilterVisible));
        OnPropertyChanged(nameof(IsSearchFilterVisible));
        OnPropertyChanged(nameof(ShowSecondaryFilterRow));
        OnPropertyChanged(nameof(IsDeadStockDaysVisible));
        OnPropertyChanged(nameof(IsProductSalesReport));
        OnPropertyChanged(nameof(HasPdfReport));
        _ = LoadAsync();
    }

    private (string PdfKey, string SubMode) ResolvePdfTarget() => SelectedReportKey switch
    {
        "profit-loss-monthly" => ("profit-loss", "monthly"),
        "purchasing-by-supplier" => ("purchasing-summary", "by-supplier"),
        "purchasing-returns" => ("purchasing-summary", "returns"),
        "purchasing-summary" => ("purchasing-summary", "transactions"),
        _ => (SelectedReportKey, string.Empty)
    };

    [RelayCommand]
    private void OpenPdfReport()
    {
        if (!HasPdfReport) return;
        var (pdfKey, subMode) = ResolvePdfTarget();
        var request = new PdfReportNavigationRequest(
            ReportKey: pdfKey,
            PeriodKey: SelectedPeriodOption?.Kode ?? "today",
            FromDate: FromDate,
            ToDate: ToDate,
            DivisionKey: SelectedDivisionOption?.Kode ?? string.Empty,
            GroupKey: SelectedGroupOption?.Kode ?? string.Empty,
            DeadStockDaysKey: SelectedDeadStockDaysOption?.Kode ?? "30",
            SearchQuery: ProductSearchQuery?.Trim() ?? string.Empty,
            IncludeZeroSales: IncludeZeroSales,
            SortBy: SortColumn,
            SortDescending: SortDescending,
            SubMode: subMode);
        _navigationService.NavigateTo(typeof(PdfReportsPageViewModel).FullName!, request);
    }

    [RelayCommand]
    private async Task QuickOpenPdfInViewerAsync()
    {
        if (!HasPdfReport) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var (pdfKey, subMode) = ResolvePdfTarget();
            var parts = new List<string>();
            if (IsDateFilterVisible)
            {
                parts.Add($"from={FromDate:yyyy-MM-dd}");
                parts.Add($"to={ToDate:yyyy-MM-dd}");
            }
            if (IsDivisionFilterVisible && !string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode))
                parts.Add($"divisi={Uri.EscapeDataString(SelectedDivisionOption.Kode)}");
            if (IsGroupFilterVisible && !string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode))
                parts.Add($"kelompok={Uri.EscapeDataString(SelectedGroupOption.Kode)}");
            if (IsSearchFilterVisible && !string.IsNullOrWhiteSpace(ProductSearchQuery))
                parts.Add($"q={Uri.EscapeDataString(ProductSearchQuery.Trim())}");
            if (IsProductSalesReport && IncludeZeroSales)
                parts.Add("includeZeroSales=true");
            if (IsDeadStockDaysVisible)
                parts.Add($"days={SelectedDeadStockDaysOption?.Kode ?? "30"}");
            if (!string.IsNullOrWhiteSpace(subMode))
                parts.Add($"subMode={Uri.EscapeDataString(subMode)}");
            if (!string.IsNullOrWhiteSpace(SortColumn))
                parts.Add($"sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}");

            var endpoint = $"/api/reports/pdf/{pdfKey}?{string.Join("&", parts)}";
            var res = await _apiClient.DownloadBytesAsync(endpoint);
            if (!res.Success || res.Data is null || res.Data.Length < 4)
            {
                ErrorMessage = res.Error ?? "Gagal memuat PDF laporan.";
                return;
            }
            var viewer = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetRequiredService<IPdfViewerService>();
            var title = $"{SelectedReportOption?.Nama ?? pdfKey}";
            viewer.OpenPdfBytes(res.Data, title, $"{pdfKey}_{DateTime.Now:yyyyMMdd_HHmm}.pdf", PdfPrintProfile.DocumentA4, $"report:{pdfKey}:{subMode}");
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task ToggleRowExpandAsync(ReportTableRow? row)
    {
        if (row is null || !row.IsExpandable || string.IsNullOrWhiteSpace(row.RawKey)) return;
        row.IsExpanded = !row.IsExpanded;
        if (!row.IsExpanded || row.ChildItems.Count > 0) return;

        row.IsLoadingChildren = true;
        row.ChildError = null;
        try
        {
            var key = SelectedReportKey;
            var notrans = Uri.EscapeDataString(row.RawKey.Trim());
            var ep = key switch
            {
                "sales-detail" => $"/api/pos/sales/{notrans}",
                "purchasing-returns" => $"/api/purchasing/returns/{notrans}",
                _ => $"/api/purchasing/receipts/{notrans}"
            };

            var res = await _apiClient.GetRowAsync(ep);
            if (!res.Success || res.Data is null)
            {
                row.ChildError = res.Error ?? "Gagal memuat rincian barang.";
                return;
            }

            JsonElement itemsEl = default;
            bool found = TryGetProp(res.Data.Fields, "items", out itemsEl) || TryGetProp(res.Data.Fields, "details", out itemsEl);
            if (!found || itemsEl.ValueKind != JsonValueKind.Array)
            {
                row.ChildError = "Tidak ada rincian barang pada transaksi ini.";
                return;
            }

            foreach (var it in itemsEl.EnumerateArray())
            {
                var sku = GetJsonStr(it, "KODE_BARANG");
                var nama = GetJsonStr(it, "NAMA_BARANG");
                if (string.IsNullOrWhiteSpace(nama)) nama = sku;
                var sat = GetJsonStr(it, "SATUAN");
                if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
                decimal qty = GetJsonDec(it, "QTY");
                if (qty == 0) qty = GetJsonDec(it, "JML");
                decimal hrg = key == "sales-detail" ? GetJsonDec(it, "HRG_JUAL") : GetJsonDec(it, "HRG_BELI");
                if (hrg == 0) hrg = GetJsonDec(it, "HARGA");
                decimal disc = GetJsonDec(it, "DISKON");
                if (disc == 0) disc = GetJsonDec(it, "POTONGAN");
                decimal sub = GetJsonDec(it, "TOTAL");
                if (sub == 0) sub = (qty * hrg) - disc;

                row.ChildItems.Add(new TransactionChildItemRow(
                    string.IsNullOrWhiteSpace(sku) ? "-" : sku,
                    nama,
                    $"{Num(qty)} {sat}".Trim(),
                    Rp(hrg),
                    disc > 0 ? Rp(disc) : "-",
                    Rp(sub)));
            }
        }
        catch (Exception ex)
        {
            row.ChildError = ex.Message;
        }
        finally
        {
            row.IsLoadingChildren = false;
        }
    }

    partial void OnSelectedReportOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        SortColumn = string.Empty;
        SortDescending = false;
        _forceServerRefresh = true;
        CloseProductDetail();
        if (value.Kode != "sales-by-product")
        {
            _isInitializing = true;
            ProductSearchQuery = string.Empty;
            IncludeZeroSales = false;
            _isInitializing = false;
        }
        ApplyColumnHeaders(value.Kode);
        _ = LoadAsync();
    }

    partial void OnSelectedPeriodOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        var today = DateTimeOffset.Now.Date;
        switch (value.Kode)
        {
            case "today": FromDate = today; ToDate = today; break;
            case "7d": FromDate = today.AddDays(-6); ToDate = today; break;
            case "30d": FromDate = today.AddDays(-29); ToDate = today; break;
            case "month": FromDate = new DateTimeOffset(new DateTime(today.Year, today.Month, 1)); ToDate = today; break;
            case "year": FromDate = new DateTimeOffset(new DateTime(today.Year, 1, 1)); ToDate = today; break;
            default: return;
        }
        SortColumn = string.Empty;
        SortDescending = false;
        _forceServerRefresh = true;
        if (IsDateFilterVisible) _ = LoadAsync();
    }

    partial void OnSelectedDivisionOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        RefreshCascadingGroups();
        SortColumn = string.Empty;
        SortDescending = false;
        _forceServerRefresh = !IsProductSalesReport;
        if (IsDivisionFilterVisible) _ = LoadFromFilterChangeAsync(_forceServerRefresh);
    }

    partial void OnSelectedGroupOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        SortColumn = string.Empty;
        SortDescending = false;
        _forceServerRefresh = !IsProductSalesReport;
        if (IsGroupFilterVisible) _ = LoadFromFilterChangeAsync(_forceServerRefresh);
    }

    [RelayCommand]
    private async Task SelectCategorySliceAsync(string? kodeKelompok)
    {
        if (!IsGroupFilterVisible || string.IsNullOrWhiteSpace(kodeKelompok) || kodeKelompok == "__OTHER__")
            return;

        string target = string.Equals(SelectedGroupOption?.Kode, kodeKelompok, StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : kodeKelompok;

        var opt = Groups.FirstOrDefault(g => string.Equals(g.Kode, target, StringComparison.OrdinalIgnoreCase));
        if (opt is null && target == "-")
        {
            // Bila belum ada opsi "Tanpa Kelompok", tambahkan agar filter & reset tetap sinkron
            opt = new FilterOption("-", "Tanpa Kelompok");
            Groups.Add(opt);
        }
        opt ??= Groups.FirstOrDefault() ?? new FilterOption("", "Semua Kelompok");

        if (ReferenceEquals(SelectedGroupOption, opt) || string.Equals(SelectedGroupOption?.Kode, opt.Kode, StringComparison.OrdinalIgnoreCase))
            return;

        _isInitializing = true;
        SelectedGroupOption = opt;
        _isInitializing = false;
        SortColumn = string.Empty;
        SortDescending = false;
        await LoadFromFilterChangeAsync(forceRefresh: !IsProductSalesReport);
    }

    private void RefreshCascadingGroups()
    {
        var divKode = SelectedDivisionOption?.Kode ?? string.Empty;
        var prevKel = SelectedGroupOption?.Kode ?? string.Empty;
        _isInitializing = true;
        try
        {
            Groups.Clear();
            var allOpt = new FilterOption("", "Semua Kelompok");
            Groups.Add(allOpt);
            foreach (var g in _allGroups)
            {
                if (string.IsNullOrEmpty(divKode) ||
                    string.IsNullOrEmpty(g.KodeDivisi) ||
                    string.Equals(g.KodeDivisi, divKode, StringComparison.OrdinalIgnoreCase))
                {
                    Groups.Add(new FilterOption(g.Kode, g.Nama));
                }
            }
            SelectedGroupOption = Groups.FirstOrDefault(g => string.Equals(g.Kode, prevKel, StringComparison.OrdinalIgnoreCase)) ?? allOpt;
        }
        finally
        {
            _isInitializing = false;
        }
    }

    partial void OnIncludeZeroSalesChanged(bool value)
    {
        if (_isInitializing || !IsProductSalesReport) return;
        SortColumn = string.Empty;
        SortDescending = false;
        _ = LoadFromFilterChangeAsync(forceRefresh: false);
    }

    [RelayCommand]
    private async Task ApplyProductSearchAsync()
    {
        if (!IsSearchFilterVisible) return;
        SortColumn = string.Empty;
        SortDescending = false;
        await LoadFromFilterChangeAsync(forceRefresh: false);
    }

    [RelayCommand]
    private async Task ClearProductSearchAsync()
    {
        if (string.IsNullOrEmpty(ProductSearchQuery)) return;
        ProductSearchQuery = string.Empty;
        if (IsSearchFilterVisible)
            await LoadFromFilterChangeAsync(forceRefresh: false);
    }

    private async Task LoadFromFilterChangeAsync(bool forceRefresh)
    {
        _forceServerRefresh = forceRefresh;
        try
        {
            await LoadAsync();
        }
        finally
        {
            _forceServerRefresh = true;
        }
    }

    [RelayCommand]
    private void CloseProductDetail()
    {
        _detailCts?.Cancel();
        _detailCts?.Dispose();
        _detailCts = null;
        IsProductDetailOpen = false;
        IsProductDetailBusy = false;
        ProductDetailError = null;
    }

    [RelayCommand]
    public async Task OpenProductDetailAsync(ReportTableRow? row)
    {
        if (!IsProductSalesReport || row is null || string.IsNullOrWhiteSpace(row.RawKey)) return;

        _detailCts?.Cancel();
        _detailCts?.Dispose();
        var cts = new CancellationTokenSource();
        _detailCts = cts;
        var ct = cts.Token;

        var kode = row.RawKey;
        DetailKode = kode;
        DetailNama = row.Col2;
        DetailBarcode = string.Empty;
        DetailMetaLine = string.Empty;
        DetailHrgBeli = row.Col3;
        DetailHrgJual = row.Col4;
        DetailQtyJual = "0";
        DetailQtyRetur = "0";
        DetailQtyBersih = row.Col5;
        DetailDiskon = "Rp 0";
        DetailOmzet = row.Col6;
        DetailHpp = "Rp 0";
        DetailLaba = row.Col7;
        DetailMargin = "-";
        DetailTxFooter = string.Empty;
        ProductDetailError = null;
        IsProductDetailEmpty = false;
        ProductTransactions.Clear();
        IsProductDetailOpen = true;
        IsProductDetailBusy = true;

        try
        {
            var from = FromDate.ToString("yyyy-MM-dd");
            var to = ToDate.ToString("yyyy-MM-dd");
            var ep = $"/api/reports/sales-by-product/{Uri.EscapeDataString(kode)}/transactions?from={from}&to={to}&limit=150";
            var res = await _apiClient.GetRowAsync(ep, ct);
            if (ct.IsCancellationRequested) return;

            if (!res.Success || res.Data is null)
            {
                ProductDetailError = res.Error ?? "Gagal memuat rincian transaksi produk.";
                return;
            }

            if (TryGetProp(res.Data.Fields, "summary", out var sumEl) && sumEl.ValueKind == JsonValueKind.Object)
            {
                var nama = GetJsonStr(sumEl, "namaBarang");
                if (!string.IsNullOrWhiteSpace(nama)) DetailNama = nama;
                var barcode = GetJsonStr(sumEl, "barcode");
                var divisi = GetJsonStr(sumEl, "namaDivisi");
                var sat = GetJsonStr(sumEl, "satuan");
                decimal stok = GetJsonDec(sumEl, "stokAkhir");
                DetailBarcode = barcode;
                bool showBarcode = !string.IsNullOrWhiteSpace(barcode)
                    && !string.Equals(barcode, kode, StringComparison.OrdinalIgnoreCase);
                DetailMetaLine = showBarcode
                    ? $"{divisi} · {barcode} · Stok {Num(stok)} {sat}".Trim()
                    : $"{divisi} · Stok {Num(stok)} {sat}".Trim();

                DetailHrgBeli = Rp(GetJsonDec(sumEl, "hrgBeli"));
                DetailHrgJual = Rp(GetJsonDec(sumEl, "hrgJual"));
                DetailQtyJual = $"{Num(GetJsonDec(sumEl, "qtyJual"))} {sat}".Trim();
                DetailQtyRetur = $"{Num(GetJsonDec(sumEl, "qtyRetur"))} {sat}".Trim();
                DetailQtyBersih = $"{Num(GetJsonDec(sumEl, "qtyBersih"))} {sat}".Trim();
                DetailDiskon = Rp(GetJsonDec(sumEl, "totalDiskon"));
                DetailOmzet = Rp(GetJsonDec(sumEl, "omzetBersih"));
                DetailHpp = Rp(GetJsonDec(sumEl, "hppBersih"));
                DetailLaba = Rp(GetJsonDec(sumEl, "labaKotor"));
                DetailMargin = Pct(GetJsonDec(sumEl, "marginPersen"));

                int totalBaris = GetJsonInt(sumEl, "totalBaris");
                int displayed = GetJsonInt(sumEl, "displayed");
                int totalTx = GetJsonInt(sumEl, "totalTransaksi");
                DetailTxFooter = totalBaris > displayed
                    ? $"Menampilkan {displayed:N0} terbaru dari {totalBaris:N0} baris ({totalTx:N0} struk)"
                    : $"{totalBaris:N0} baris pada {totalTx:N0} struk";
            }

            if (TryGetProp(res.Data.Fields, "transactions", out var txArr) && txArr.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in txArr.EnumerateArray())
                {
                    var no = GetJsonStr(it, "notrans");
                    var tgl = GetJsonStr(it, "tanggal");
                    var jam = GetJsonStr(it, "jam");
                    var tipe = GetJsonStr(it, "tipe");
                    var pel = GetJsonStr(it, "pelanggan");
                    var kasir = GetJsonStr(it, "kasir");
                    var metode = GetJsonStr(it, "caraBayar");
                    decimal qty = GetJsonDec(it, "qty");
                    decimal hrg = GetJsonDec(it, "hargaJual");
                    decimal disc = GetJsonDec(it, "diskon");
                    decimal sub = GetJsonDec(it, "subtotal");

                    ProductTransactions.Add(new ProductTransactionItem(
                        no,
                        string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} · {jam}",
                        $"{pel} · Kasir: {kasir}",
                        metode,
                        $"{Num(qty)} × {Rp(hrg)}",
                        disc > 0 ? $"Diskon -{Rp(disc)}" : string.Empty,
                        sub < 0 ? $"-{Rp(Math.Abs(sub))}" : Rp(sub),
                        string.IsNullOrWhiteSpace(tipe) ? "Jual" : tipe,
                        disc > 0));
                }
            }

            IsProductDetailEmpty = ProductTransactions.Count == 0;
        }
        catch (OperationCanceledException)
        {
            // Klik baris berpindah sebelum permintaan selesai.
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                ProductDetailError = ex.Message;
        }
        finally
        {
            if (!ct.IsCancellationRequested)
                IsProductDetailBusy = false;
        }
    }

    private static bool TryGetProp(IReadOnlyDictionary<string, JsonElement> dict, string key, out JsonElement value)
    {
        if (dict.TryGetValue(key, out value)) return true;
        foreach (var kv in dict)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = kv.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private static string GetJsonStr(JsonElement el, string prop)
    {
        foreach (var p in el.EnumerateObject())
        {
            if (string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase))
                return p.Value.ValueKind == JsonValueKind.Null ? string.Empty : p.Value.ToString();
        }
        return string.Empty;
    }

    private static decimal GetJsonDec(JsonElement el, string prop)
    {
        foreach (var p in el.EnumerateObject())
        {
            if (string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase))
            {
                if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDecimal(out var d)) return d;
                if (p.Value.ValueKind == JsonValueKind.String && decimal.TryParse(p.Value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var s)) return s;
                return 0m;
            }
        }
        return 0m;
    }

    private static int GetJsonInt(JsonElement el, string prop)
    {
        foreach (var p in el.EnumerateObject())
        {
            if (string.Equals(p.Name, prop, StringComparison.OrdinalIgnoreCase))
            {
                if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetInt32(out var i)) return i;
                if (p.Value.ValueKind == JsonValueKind.String && int.TryParse(p.Value.GetString(), out var s)) return s;
                return 0;
            }
        }
        return 0;
    }

    partial void OnSelectedDeadStockDaysOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        SortColumn = string.Empty;
        SortDescending = false;
        _forceServerRefresh = true;
        if (IsDeadStockDaysVisible) _ = LoadAsync();
    }

    [RelayCommand]
    private async Task SortByAsync(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
        {
            SortDescending = !SortDescending;
        }
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "col4" or "col5" or "col6" or "col7"
                || (columnKey == "col3" && SelectedReportKey is
                    "sales-by-product" or "posisi-stok" or "top-items" or
                    "top-revenue" or "dead-stock" or "stock-valuation");
        }
        _forceServerRefresh = false;
        try
        {
            await LoadAsync();
        }
        finally
        {
            _forceServerRefresh = true;
        }
    }

    private string BuildEndpoint(string key, int page, int limit, bool asCsv)
    {
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
        var div = SelectedDivisionOption?.Kode ?? string.Empty;
        var divQs = string.IsNullOrWhiteSpace(div) ? "" : $"&divisi={Uri.EscapeDataString(div)}";
        var kel = SelectedGroupOption?.Kode ?? string.Empty;
        var kelQs = string.IsNullOrWhiteSpace(kel) ? "" : $"&kelompok={Uri.EscapeDataString(kel)}";
        var scopeQs = $"{divQs}{kelQs}";
        var days = SelectedDeadStockDaysOption?.Kode ?? "30";

        var tail = asCsv ? "format=csv" : $"page={page}&limit={limit}";
        if (!string.IsNullOrWhiteSpace(SortColumn))
            tail += $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";
        if (!asCsv && page == 1 && _forceServerRefresh)
            tail += "&refresh=true";

        return key switch
        {
            "profit-loss" => $"/api/reports/profit-loss?from={from}&to={to}&{tail}{scopeQs}",
            "profit-loss-monthly" => $"/api/reports/analytics/profit-loss-monthly?from={from}&to={to}&{tail}{scopeQs}",
            "sales-by-hour" => $"/api/reports/sales-by-hour?from={from}&to={to}&{tail}",
            "sales-by-division" => $"/api/reports/sales-by-division?from={from}&to={to}&{tail}",
            "sales-by-payment" => $"/api/reports/sales-by-payment?from={from}&to={to}&{tail}",
            "sales-by-card" => $"/api/reports/sales-by-card?from={from}&to={to}&{tail}",
            "sales-by-product" => $"/api/reports/sales-by-product?from={from}&to={to}&{tail}{scopeQs}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}") +
                (IncludeZeroSales ? "&includeZeroSales=true" : ""),
            "sales-detail" => $"/api/reports/analytics/sales-detail?from={from}&to={to}&{tail}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "top-items" => $"/api/reports/top-items?from={from}&to={to}&{tail}{scopeQs}",
            "top-revenue" => $"/api/reports/top-revenue?from={from}&to={to}&{tail}{scopeQs}",
            "posisi-stok" => $"/api/reports/posisi-stok?{tail}{scopeQs}",
            "low-stock" => $"/api/reports/low-stock?{tail}{scopeQs}",
            "over-stock" => $"/api/reports/over-stock?{tail}{scopeQs}",
            "zero-stock" => $"/api/reports/zero-stock?{tail}{scopeQs}",
            "dead-stock" => $"/api/reports/dead-stock?days={days}&{tail}{scopeQs}",
            "stock-valuation" => $"/api/reports/stock-valuation?{tail}{scopeQs}",
            "salesman-commission" => $"/api/reports/analytics/salesman-commission?from={from}&to={to}&{tail}",
            "expiring" => $"/api/reports/analytics/expiring?days={days}&{tail}{scopeQs}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "forecast" => $"/api/reports/analytics/forecast?days={days}&{tail}{scopeQs}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "sales-by-group" => $"/api/reports/analytics/sales-by-group?from={from}&to={to}&{tail}",
            "consignment-sales" => $"/api/reports/analytics/consignment-sales?from={from}&to={to}&{tail}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "purchasing-summary" => $"/api/reports/analytics/purchasing?from={from}&to={to}&subMode=transactions&{tail}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "purchasing-by-supplier" => $"/api/reports/analytics/purchasing?from={from}&to={to}&subMode=by-supplier&{tail}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            "purchasing-returns" => $"/api/reports/analytics/purchasing?from={from}&to={to}&subMode=returns&{tail}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}"),
            _ => $"/api/reports/profit-loss?from={from}&to={to}&{tail}{scopeQs}"
        };
    }

    private async Task EnsureFiltersLoadedAsync(CancellationToken ct)
    {
        if (!_divisionsLoaded)
        {
            var res = await _apiClient.GetRowsAsync("/api/master/divisions", ct);
            if (!ct.IsCancellationRequested && res.Success && res.Data is not null)
            {
                var prev = SelectedDivisionOption?.Kode ?? string.Empty;
                _isInitializing = true;
                try
                {
                    Divisions.Clear();
                    var allOpt = new FilterOption("", "Semua Divisi");
                    Divisions.Add(allOpt);
                    foreach (var r in res.Data)
                    {
                        var kode = r.GetString("KODE_DIVISI", "").Trim();
                        var nama = r.GetString("NAMA_DIVISI", "").Trim();
                        if (!string.IsNullOrEmpty(kode))
                            Divisions.Add(new(kode, string.IsNullOrEmpty(nama) ? kode : nama));
                    }
                    SelectedDivisionOption = Divisions.FirstOrDefault(d => string.Equals(d.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? allOpt;
                    _divisionsLoaded = true;
                }
                finally
                {
                    _isInitializing = false;
                }
            }
        }

        if (!_groupsLoaded)
        {
            var gRes = await _apiClient.GetRowsAsync("/api/master/groups", ct);
            if (!ct.IsCancellationRequested && gRes.Success && gRes.Data is not null)
            {
                _allGroups.Clear();
                foreach (var r in gRes.Data)
                {
                    var kode = r.GetString("KODE_KELOMPOK", "").Trim();
                    var nama = r.GetString("NAMA_KELOMPOK", "").Trim();
                    var divKode = r.GetString("KODE_DIVISI", "").Trim();
                    if (!string.IsNullOrEmpty(kode))
                        _allGroups.Add(new GroupFilterRecord(kode, string.IsNullOrEmpty(nama) ? kode : nama, divKode));
                }
                _groupsLoaded = true;
                RefreshCascadingGroups();
            }
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        var cts = new CancellationTokenSource();
        _loadCts = cts;
        var ct = cts.Token;

        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;
        StatusMessage = null;

        try
        {
            var key = SelectedReportKey;
            ApplyColumnHeaders(key);

            if (IsDivisionFilterVisible && (!_divisionsLoaded || !_groupsLoaded))
                await EnsureFiltersLoadedAsync(ct);

            bool firstPageFailed = false;

            var collection = new IncrementalLoadingCollection<ReportTableRow>(async (page, limit) =>
            {
                var endpoint = BuildEndpoint(key, page, limit, asCsv: false);
                var res = await _apiClient.GetRowsAsync(endpoint, ct);
                if (ct.IsCancellationRequested)
                    return ([], false);

                if (!res.Success || res.Data is null)
                {
                    if (page == 1)
                    {
                        firstPageFailed = true;
                        ErrorKind = res.ErrorKind;
                        ErrorMessage = res.Error ?? "Gagal memuat data laporan.";
                        HasChart = false;
                        HasBreakdowns = false;
                        HasCategoryPie = false;
                        Breakdowns.Clear();
                        CategoryPieItems = [];
                        ChartPoints = [];
                        IsEmpty = true;
                        TableBadgeText = "Gagal memuat";
                        TableFooterText = "Gagal memuat data.";
                    }
                    return ([], false);
                }

                var batch = res.Data.Select(r => MapRowForReport(key, r)).ToList();
                var meta = res.Meta;
                int total = meta?.Total > 0 ? meta.Total : ((page - 1) * limit + batch.Count);
                int loaded = Math.Min(total, (page - 1) * limit + batch.Count);
                bool hasMore = meta?.HasMore == true && batch.Count > 0;

                if (page == 1)
                {
                    Breakdowns.Clear();
                    IsEmpty = batch.Count == 0;

                    if (meta is not null)
                    {
                        ReportSubtitle = string.IsNullOrWhiteSpace(meta.Subtitle)
                            ? (SelectedReportOption?.Nama ?? "Laporan & Analisis")
                            : meta.Subtitle;

                        Kpi1Title = meta.Kpi1Title ?? "Metrik 1";
                        Kpi1Value = meta.Kpi1Value ?? "-";
                        Kpi1Sub = meta.Kpi1Sub ?? string.Empty;

                        Kpi2Title = meta.Kpi2Title ?? "Metrik 2";
                        Kpi2Value = meta.Kpi2Value ?? "-";
                        Kpi2Sub = meta.Kpi2Sub ?? string.Empty;

                        Kpi3Title = meta.Kpi3Title ?? "Metrik 3";
                        Kpi3Value = meta.Kpi3Value ?? "-";
                        Kpi3Sub = meta.Kpi3Sub ?? string.Empty;
                        Kpi3Progress = meta.Kpi3Progress;
                        ShowKpi3Progress = meta.ShowKpi3Progress;

                        Kpi4Title = meta.Kpi4Title ?? "Metrik 4";
                        Kpi4Value = meta.Kpi4Value ?? "-";
                        Kpi4Sub = meta.Kpi4Sub ?? string.Empty;

                        var pts = meta.ChartPoints?.Select(p => new ComboPointItem(p.Label, p.BarValue, p.LineValue)).ToList() ?? [];
                        HasChart = pts.Count > 0;
                        ChartTitle = meta.ChartTitle ?? "Visualisasi Grafik";
                        ChartSubtitle = meta.ChartSubtitle ?? string.Empty;
                        PrimarySeriesLabel = meta.PrimarySeriesLabel ?? "Omzet";
                        SecondarySeriesLabel = meta.SecondarySeriesLabel ?? "Laba";
                        ShowLineSeries = meta.ShowLineSeries;
                        IsCurrencyChart = meta.IsCurrencyChart;
                        ChartPoints = pts;

                        BreakdownTitle = meta.BreakdownTitle ?? "Ringkasan Komposisi";
                        Footnote = meta.Footnote ?? string.Empty;
                        if (meta.Breakdowns is not null)
                        {
                            foreach (var b in meta.Breakdowns)
                            {
                                Breakdowns.Add(new DivisionRankItem(
                                    b.Name,
                                    b.Subtitle,
                                    b.AmountText,
                                    b.PercentText,
                                    b.ProgressPercent));
                            }
                        }
                        HasBreakdowns = Breakdowns.Count > 0;

                        var pieSlices = meta.CategoryPie?.Select(p => new CategoryPieSliceItem(
                            p.Key, p.Label, p.Value, p.ValueText, p.PercentText, p.Percent, p.IsOther)).ToList() ?? [];
                        CategoryPieTitle = string.IsNullOrWhiteSpace(meta.CategoryPieTitle)
                            ? "Komposisi Kelompok Kategori"
                            : meta.CategoryPieTitle;
                        CategoryPieItems = pieSlices;
                        HasCategoryPie = pieSlices.Count > 0;
                    }
                    else
                    {
                        HasChart = false;
                        HasBreakdowns = false;
                        HasCategoryPie = false;
                        CategoryPieItems = [];
                        ChartPoints = [];
                    }
                }

                TableBadgeText = total > 0 ? $"{loaded:N0} / {total:N0} baris · CSV lengkap" : "0 baris";
                TableFooterText = hasMore
                    ? $"Menampilkan {loaded:N0} dari {total:N0} baris · Scroll ke bawah untuk memuat data berikutnya."
                    : $"Menampilkan seluruh {total:N0} baris data lengkap.";

                return (batch, hasMore);
            }, pageSize: 50);

            await collection.LoadMoreItemsAsync(50);
            if (!ct.IsCancellationRequested)
                Rows = firstPageFailed ? null : collection;
        }
        catch (OperationCanceledException)
        {
            // Permintaan lama dibatalkan karena filter berubah.
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                ErrorMessage = ex.Message;
        }
        finally
        {
            if (!ct.IsCancellationRequested)
                IsBusy = false;
        }
    }

    public async Task<string?> GetCsvContentAsync()
    {
        try
        {
            return await _apiClient.DownloadCsvAsync(BuildEndpoint(SelectedReportKey, 1, 50, asCsv: true));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Gagal mengekspor CSV: {ex.Message}";
            return null;
        }
    }

    private void ApplyColumnHeaders(string key)
    {
        TableTitle = SelectedReportOption?.Nama ?? "Rincian Laporan";
        switch (key)
        {
            case "profit-loss":
            case "profit-loss-monthly":
                SetHeaders(key == "profit-loss-monthly" ? "Bulan" : "Tanggal", "Transaksi", "Margin", "Omzet Bersih", "HPP Bersih", "Laba Kotor", "", true, true, false);
                break;
            case "sales-detail":
                SetHeaders("No. Transaksi", "Tanggal & Pelanggan", "Cara Bayar", "Total Nilai", "Item", "", "Jenis", true, false, true);
                break;
            case "purchasing-summary":
                SetHeaders("No. PO / Trans", "Pemasok", "Tanggal", "Total Belanja", "Item", "Sisa Hutang", "Status", true, true, true);
                break;
            case "purchasing-by-supplier":
                SetHeaders("Kode", "Nama Pemasok", "Transaksi", "Total Belanja", "Sisa Hutang", "Porsi", "", true, true, false);
                break;
            case "purchasing-returns":
                SetHeaders("No. Retur", "Pemasok", "Ref. PO", "Total Retur", "Item", "Tanggal", "Status", true, true, true);
                break;
            case "posisi-stok":
                SetHeaders("SKU", "Nama Barang", "Hrg Beli", "Stok", "Harga Jual", "", "Status", true, false, true, col3Right: true);
                break;
            case "sales-by-hour":
                SetHeaders("Jam", "Segmen", "Transaksi", "Total Omzet", "Rata Struk", "Porsi", "", true, true, false);
                break;
            case "sales-by-division":
                SetHeaders("Kode", "Nama Divisi", "Struk / Unit", "Omzet Bersih", "Laba Kotor", "Porsi", "", true, true, false);
                break;
            case "sales-by-payment":
                SetHeaders("Cara Bayar", "Transaksi", "Porsi", "Total Nilai", "Rata Nilai", "", "Kategori", true, false, true);
                break;
            case "sales-by-card":
                SetHeaders("Bank / Kanal", "Jenis", "Transaksi", "Biaya Admin", "Total Nilai", "Porsi", "", true, true, false);
                break;
            case "sales-by-product":
                SetHeaders("SKU", "Nama Produk", "Hrg Beli", "Hrg Jual", "Qty", "Omzet Bersih", "Status", true, true, true,
                    col7: "Laba (Margin)", show7: true, col3Right: true);
                break;
            case "top-items":
                SetHeaders("Rank / SKU", "Nama Barang", "Margin", "Qty Terjual", "Omzet Bersih", "Laba Kotor", "", true, true, false, col3Right: true);
                break;
            case "top-revenue":
                SetHeaders("Rank / SKU", "Nama Barang", "Margin", "Qty", "Omzet Bersih", "Laba Kotor", "", true, true, false, col3Right: true);
                break;
            case "low-stock":
                SetHeaders("SKU", "Nama Barang", "Pemasok", "Stok / Min", "Saran PO", "Est. Modal", "Status", true, true, true);
                break;
            case "over-stock":
                SetHeaders("SKU", "Nama Barang", "Sisa Hari", "Stok / Maks", "Kelebihan", "Nilai Over", "", true, true, false);
                break;
            case "zero-stock":
                SetHeaders("SKU", "Nama Barang", "Pemasok", "Terakhir Jual", "Stok", "", "Status", true, false, true);
                break;
            case "dead-stock":
                SetHeaders("SKU", "Nama Barang", "Hrg Beli", "Terakhir Jual", "Stok", "Modal Mengendap", "", true, true, false, col3Right: true);
                break;
            case "stock-valuation":
                SetHeaders("SKU", "Nama Barang", "Porsi", "Stok", "Harga Beli", "Nilai Modal", "", true, true, false, col3Right: true);
                break;
            case "salesman-commission":
                SetHeaders("Kode", "Nama Salesman", "Jml Komisi", "Total Komisi", "Porsi", "", "", true, false, false);
                break;
            case "sales-by-group":
                SetHeaders("Kode", "Nama Kelompok", "Qty Terjual", "Omzet Bersih", "Laba Kotor", "Porsi", "", true, true, false, col3Right: true);
                break;
            case "consignment-sales":
                SetHeaders("SKU", "Nama Barang", "Nama Pemasok", "Stok / Terjual", "Hak Pemasok", "", "", true, false, false);
                break;
            case "expiring":
                SetHeaders("SKU", "Nama Barang", "Tgl Exp", "Stok", "Sisa Hari", "Nilai Risiko", "", true, true, false);
                break;
            case "forecast":
                SetHeaders("SKU", "Nama Barang", "Avg / Hari", "Stok", "Saran Order", "Est. Biaya", "", true, true, false, col3Right: true);
                break;
            case "loyalty-redemptions":
                SetHeaders("Jenis", "No. Trans", "Pelanggan", "Tanggal", "Nilai", "Keterangan", "", true, true, false);
                break;
            case "item-history":
                SetHeaders("Tanggal", "No. Trans", "Kode Barang", "Nama Barang", "Masuk / Keluar", "Saldo", "", true, true, false);
                break;
            case "service-orders":
                SetHeaders("No. Order", "Pelanggan", "Tgl Terima", "Jml Bayar", "Status", "", "", true, false, false);
                break;
            default:
                SetHeaders("Kolom 1", "Kolom 2", "Kolom 3", "Kolom 4", "", "", "", false, false, false);
                break;
        }
    }

    private void SetHeaders(
        string c1, string c2, string c3, string c4, string c5, string c6, string st,
        bool show5, bool show6, bool showSt,
        string col7 = "", bool show7 = false, bool col3Right = false)
    {
        Col1Header = c1;
        Col2Header = c2;
        Col3Header = c3;
        Col4Header = c4;
        Col5Header = c5;
        Col6Header = c6;
        Col7Header = col7;
        StatusHeader = st;
        ShowCol5 = show5;
        ShowCol6 = show6;
        ShowCol7 = show7;
        ShowStatusCol = showSt;
        IsCol3RightAligned = col3Right;
    }

    private static string Rp(decimal value) => $"Rp {Math.Round(value, 0).ToString("N0", IdCulture)}";
    private static string Num(decimal value) => value.ToString(value % 1 == 0 ? "N0" : "N2", IdCulture);
    private static string Num(int value) => value.ToString("N0", IdCulture);
    private static string Pct(decimal value) => $"{value.ToString("N1", IdCulture)}%";

    private static ReportTableRow MapRowForReport(string key, DataRowItem r) => key switch
    {
        "profit-loss" or "profit-loss-monthly" => new(
            r.GetString("TGL_TRANS"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx" + (r.GetInt("JML_RETUR") > 0 ? $" · {Num(r.GetInt("JML_RETUR"))} ret" : ""),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            Rp(r.GetDecimal("OMZET_BERSIH")),
            Rp(r.GetDecimal("TOTAL_HPP")),
            Rp(r.GetDecimal("LABA_KOTOR"))),

        "sales-detail" => new(
            r.GetString("NOTRANS"),
            $"{r.GetString("TGL_TRANS")} · {r.GetString("NAMA_PELANGGAN", "Umum")}",
            r.GetString("CARA_BAYAR", "Tunai"),
            Rp(r.GetDecimal("TOTAL_TRANS")),
            $"{Num(r.GetInt("JML_ITEM"))} item",
            "",
            r.GetString("STATUS", "Penjualan"),
            showCol5: true, showCol6: false, showStatus: true,
            rawKey: r.GetString("NOTRANS"),
            isExpandable: true),

        "purchasing-summary" => new(
            r.GetString("NOTRANS"),
            r.GetString("NAMA_PEMASOK", "Pemasok Umum"),
            r.GetString("TGL_TRANS"),
            Rp(r.GetDecimal("TOTAL_TRANS")),
            $"{Num(r.GetInt("JML_ITEM"))} item",
            Rp(r.GetDecimal("SISA_HUTANG")),
            r.GetString("STATUS", "Lunas"),
            showCol5: true, showCol6: true, showStatus: true,
            rawKey: r.GetString("NOTRANS"),
            isExpandable: true),

        "purchasing-by-supplier" => new(
            r.GetString("KODE_PEMASOK"),
            r.GetString("NAMA_PEMASOK", "Pemasok Umum"),
            $"{Num(r.GetInt("JML_TRANS"))} trx",
            Rp(r.GetDecimal("TOTAL_BELANJA")),
            Rp(r.GetDecimal("TOTAL_HUTANG")),
            Pct(r.GetDecimal("PORSI_PERSEN"))),

        "purchasing-returns" => new(
            r.GetString("NOTRANS"),
            r.GetString("NAMA_PEMASOK", "Pemasok Umum"),
            r.GetString("NOREF", "-"),
            Rp(r.GetDecimal("TOTAL_TRANS")),
            $"{Num(r.GetInt("JML_ITEM"))} item",
            r.GetString("TGL_TRANS"),
            r.GetString("STATUS", "Retur"),
            showCol5: true, showCol6: true, showStatus: true,
            rawKey: r.GetString("NOTRANS"),
            isExpandable: true),

        "posisi-stok" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Rp(r.GetDecimal("HRG_BELI")),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("HRG_JUAL")),
            "",
            r.GetString("STATUS_STOK", "Aman"),
            showCol5: true, showCol6: false, showStatus: true,
            col3Right: true),

        "sales-by-hour" => new(
            r.GetString("JAM"),
            r.GetString("SEGMEN"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx",
            Rp(r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("RATA_STRUK")),
            Pct(r.GetDecimal("PORSI_PERSEN"))),

        "sales-by-division" => new(
            r.GetString("KODE_DIVISI"),
            r.GetString("NAMA_DIVISI"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx · {Num(r.GetDecimal("QTY_TERJUAL"))} pcs",
            Rp(r.GetDecimal("TOTAL")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            Pct(r.GetDecimal("PORSI_PERSEN"))),

        "sales-by-payment" => new(
            r.GetString("CARA_BAYAR"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx",
            Pct(r.GetDecimal("PORSI_PERSEN")),
            Rp(r.GetDecimal("TOTAL")),
            Rp(r.GetDecimal("RATA_NILAI")),
            "",
            r.GetString("KATEGORI", "Non-Cash"),
            showCol5: true, showCol6: false, showStatus: true),

        "sales-by-card" => new(
            r.GetString("NAMA_BANK"),
            r.GetString("JENIS_KARTU"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx",
            Rp(r.GetDecimal("BIAYA_ADMIN")),
            Rp(r.GetDecimal("TOTAL_NILAI")),
            Pct(r.GetDecimal("PORSI_PERSEN"))),

        "sales-by-product" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Rp(r.GetDecimal("HRG_BELI")),
            Rp(r.GetDecimal("HRG_JUAL")),
            $"{Num(r.GetDecimal("QTY_BERSIH"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("OMZET_BERSIH")),
            r.GetString("STATUS", "Terjual"),
            showCol5: true, showCol6: true, showStatus: true,
            rawKey: r.GetString("KODE_BARANG"),
            col7: $"{Rp(r.GetDecimal("LABA_KOTOR"))} ({Pct(r.GetDecimal("MARGIN_PERSEN"))})",
            showCol7: true,
            col3Right: true),

        "salesman-commission" => new(
            r.GetString("KODE_KARYAWAN"),
            r.GetString("NAMA_KARYAWAN", r.GetString("KODE_KARYAWAN")),
            $"{Num(r.GetInt("JML_KOMISI"))} komisi",
            Rp(r.GetDecimal("TOTAL_KOMISI")),
            Pct(r.GetDecimal("PORSI")),
            "",
            showCol5: true, showCol6: false),

        "loyalty-redemptions" => new(
            r.GetString("JENIS"),
            r.GetString("NOTRANS"),
            r.GetString("PELANGGAN", r.GetString("KODE_PELANGGAN")),
            r.GetString("TGL").Split('T')[0],
            Rp(r.GetDecimal("NILAI")),
            r.GetString("KETERANGAN"),
            showCol5: true, showCol6: true),

        "item-history" => new(
            r.GetString("TGL_TRANS").Split('T')[0],
            r.GetString("NOTRANS"),
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            $"M: {Num(r.GetDecimal("MASUK"))} | K: {Num(r.GetDecimal("KELUAR"))}",
            Num(r.GetDecimal("STOK_AKHIR")),
            showCol5: true, showCol6: true),

        "service-orders" => new(
            r.GetString("NOTRANS"),
            r.GetString("PELANGGAN", r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"))),
            r.GetString("TGL_TERIMA").Split('T')[0],
            Rp(r.GetDecimal("JMLBAYAR")),
            r.GetString("STATUS"),
            "",
            showCol5: true),

        "sales-by-group" => new(
            r.GetString("KODE_KELOMPOK", r.GetString("key")),
            r.GetString("NAMA_KELOMPOK", r.GetString("label")),
            Num(r.GetDecimal("QTY_TERJUAL")),
            Rp(r.GetDecimal("OMZET_BERSIH") > 0 ? r.GetDecimal("OMZET_BERSIH") : r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            Pct(r.GetDecimal("KONTRIBUSI")),
            col3Right: true),

        "consignment-sales" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK")),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} / {Num(r.GetDecimal("QTY_TERJUAL"))}",
            Rp(r.GetDecimal("HAK_PEMASOK")),
            "",
            showCol5: true, showCol6: false),

        "expiring" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("TGL_EXP"),
            Num(r.GetDecimal("STOK_AKHIR")),
            r.GetString("SISA_HARI", "-"),
            Rp(r.GetDecimal("NILAI_RISIKO")),
            showCol5: true, showCol6: true),

        "forecast" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Num(r.GetDecimal("AVG_DAILY_SALES")),
            Num(r.GetDecimal("STOK_AKHIR")),
            $"+{Num(r.GetDecimal("SUGGESTED_ORDER_QTY"))}",
            Rp(r.GetDecimal("EST_BIAYA")),
            showCol5: true, showCol6: true, col3Right: true),

        "top-items" => new(
            $"#{r.GetInt("PERINGKAT")} · {r.GetString("KODE_BARANG")}",
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            $"{Num(r.GetDecimal("QTY_TERJUAL"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            col3Right: true),

        "top-revenue" => new(
            $"#{r.GetInt("PERINGKAT")} · {r.GetString("KODE_BARANG")}",
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            Num(r.GetDecimal("QTY_TERJUAL")),
            Rp(r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            col3Right: true),

        "low-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("NAMA_PEMASOK"),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} / {Num(r.GetDecimal("STOK_MIN"))}",
            $"+{Num(r.GetDecimal("REKOMENDASI_PO"))}",
            Rp(r.GetDecimal("ESTIMASI_MODAL")),
            r.GetString("STATUS", "Kurang"),
            showCol5: true, showCol6: true, showStatus: true),

        "over-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("EST_SISA_HARI"),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} / {Num(r.GetDecimal("STOK_MAKS"))}",
            $"+{Num(r.GetDecimal("KELEBIHAN_QTY"))}",
            Rp(r.GetDecimal("NILAI_OVER_STOK"))),

        "zero-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("NAMA_PEMASOK"),
            r.GetString("TGL_JUAL_AKHIR"),
            Num(r.GetDecimal("STOK_AKHIR")),
            "",
            r.GetString("STATUS", "Habis"),
            showCol5: true, showCol6: false, showStatus: true),

        "dead-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Rp(r.GetDecimal("HRG_BELI")),
            $"{r.GetString("TGL_JUAL_AKHIR")} ({r.GetString("HARI_TIDAK_TERJUAL")})",
            Num(r.GetDecimal("STOK_AKHIR")),
            Rp(r.GetDecimal("NILAI_MENGENDAP")),
            col3Right: true),

        "stock-valuation" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("PORSI_PERSEN")),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("HRG_BELI")),
            Rp(r.GetDecimal("NILAI_PERSEDIAAN")),
            col3Right: true),

        _ => new(
            r.Fields.Keys.ElementAtOrDefault(0) is string k1 ? r.GetString(k1) : "-",
            r.Fields.Keys.ElementAtOrDefault(1) is string k2 ? r.GetString(k2) : "-",
            r.Fields.Keys.ElementAtOrDefault(2) is string k3 ? r.GetString(k3) : "-",
            r.Fields.Keys.ElementAtOrDefault(3) is string k4 ? r.GetString(k4) : "-",
            "", "", "", false, false, false)
    };
}
