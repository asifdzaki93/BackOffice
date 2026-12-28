using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Controls;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record ReportTableRow(
    string Col1,
    string Col2,
    string Col3,
    string Col4,
    string Col5,
    string Col6,
    string StatusText = "",
    bool ShowCol5 = true,
    bool ShowCol6 = true,
    bool ShowStatus = false,
    string RawKey = "",
    string Col7 = "",
    bool ShowCol7 = false,
    bool Col3Right = false)
{
    public bool ShowCol3Left => !Col3Right;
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
        "profit-loss", "posisi-stok", "sales-by-hour", "sales-by-division",
        "sales-by-payment", "sales-by-card", "sales-by-product",
        "top-items", "top-revenue", "low-stock", "over-stock",
        "zero-stock", "dead-stock", "stock-valuation",
        "sales-by-group", "salesman-commission", "loyalty-redemptions",
        "item-history", "service-orders", "expiring", "forecast", "consignment-sales"
    };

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
        "profit-loss" or "sales-by-hour" or "sales-by-division" or
        "sales-by-payment" or "sales-by-card" or "sales-by-product" or
        "top-items" or "top-revenue" or "sales-by-group" or
        "salesman-commission" or "loyalty-redemptions" or "service-orders";

    public bool IsDivisionFilterVisible => SelectedReportKey is
        "profit-loss" or "posisi-stok" or "sales-by-product" or
        "top-items" or "top-revenue" or
        "low-stock" or "over-stock" or "zero-stock" or
        "dead-stock" or "stock-valuation" or "expiring" or "forecast";

    public bool IsGroupFilterVisible => IsDivisionFilterVisible;
    public bool ShowSecondaryFilterRow => IsDivisionFilterVisible || IsProductSalesReport || IsDeadStockDaysVisible;
    public bool IsDeadStockDaysVisible => SelectedReportKey is "dead-stock" or "expiring";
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
        SelectedReportOption = ReportOptions.FirstOrDefault(r => r.Kode == "sales-by-product") ?? ReportOptions[0];
        SelectedPeriodOption = PeriodOptions[0]; // Hari Ini
        SelectedDivisionOption = Divisions[0];
        SelectedGroupOption = Groups[0];
        SelectedDeadStockDaysOption = DeadStockDayOptions[0]; // 30 Hari
        ApplyColumnHeaders(SelectedReportKey);
        _isInitializing = false;
    }

    [RelayCommand]
    private void OpenPdfReport()
    {
        if (!HasPdfReport) return;
        var request = new PdfReportNavigationRequest(
            ReportKey: SelectedReportKey,
            PeriodKey: SelectedPeriodOption?.Kode ?? "today",
            FromDate: FromDate,
            ToDate: ToDate,
            DivisionKey: SelectedDivisionOption?.Kode ?? string.Empty,
            GroupKey: SelectedGroupOption?.Kode ?? string.Empty,
            DeadStockDaysKey: SelectedDeadStockDaysOption?.Kode ?? "30",
            SearchQuery: ProductSearchQuery?.Trim() ?? string.Empty,
            IncludeZeroSales: IncludeZeroSales);
        _navigationService.NavigateTo(typeof(PdfReportsPageViewModel).FullName!, request);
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
        if (!IsProductSalesReport) return;
        SortColumn = string.Empty;
        SortDescending = false;
        await LoadFromFilterChangeAsync(forceRefresh: false);
    }

    [RelayCommand]
    private async Task ClearProductSearchAsync()
    {
        if (string.IsNullOrEmpty(ProductSearchQuery)) return;
        ProductSearchQuery = string.Empty;
        if (IsProductSalesReport)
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
            "sales-by-hour" => $"/api/reports/sales-by-hour?from={from}&to={to}&{tail}",
            "sales-by-division" => $"/api/reports/sales-by-division?from={from}&to={to}&{tail}",
            "sales-by-payment" => $"/api/reports/sales-by-payment?from={from}&to={to}&{tail}",
            "sales-by-card" => $"/api/reports/sales-by-card?from={from}&to={to}&{tail}",
            "sales-by-product" => $"/api/reports/sales-by-product?from={from}&to={to}&{tail}{scopeQs}" +
                (string.IsNullOrWhiteSpace(ProductSearchQuery) ? "" : $"&q={Uri.EscapeDataString(ProductSearchQuery.Trim())}") +
                (IncludeZeroSales ? "&includeZeroSales=true" : ""),
            "top-items" => $"/api/reports/top-items?from={from}&to={to}&{tail}{scopeQs}",
            "top-revenue" => $"/api/reports/top-revenue?from={from}&to={to}&{tail}{scopeQs}",
            "posisi-stok" => $"/api/reports/posisi-stok?{tail}{scopeQs}",
            "low-stock" => $"/api/reports/low-stock?{tail}{scopeQs}",
            "over-stock" => $"/api/reports/over-stock?{tail}{scopeQs}",
            "zero-stock" => $"/api/reports/zero-stock?{tail}{scopeQs}",
            "dead-stock" => $"/api/reports/dead-stock?days={days}&{tail}{scopeQs}",
            "stock-valuation" => $"/api/reports/stock-valuation?{tail}{scopeQs}",
            "salesman-commission" => $"/api/reports/salesman-commission?from={from}&to={to}",
            "loyalty-redemptions" => $"/api/reports/loyalty-redemptions?from={from}&to={to}&flat=true",
            "item-history" => string.IsNullOrWhiteSpace(ProductSearchQuery)
                ? $"/api/reports/item-history/ALL?limit={limit}"
                : $"/api/reports/item-history/{Uri.EscapeDataString(ProductSearchQuery.Trim())}?limit={limit}",
            "service-orders" => $"/api/reports/service-orders?from={from}&to={to}",
            "expiring" => $"/api/reports/expiring?days={days}",
            "forecast" => $"/api/reports/forecast?lookbackDays={days}&leadTimeDays=7",
            "sales-by-group" => $"/api/reports/sales-by-group?from={from}&to={to}&limit={limit}",
            "consignment-sales" => $"/api/purchasing/consignments?from={from}&to={to}",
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
                SetHeaders("Tanggal", "Transaksi", "Margin", "Omzet Bersih", "HPP Bersih", "Laba Kotor", "", true, true, false);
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
                SetHeaders("Kode Karyawan", "Jml Komisi", "Total Komisi", "", "", "", "", false, false, false);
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
            case "expiring":
                SetHeaders("Kode", "Nama Barang", "Tgl Exp", "Stok", "Sisa Hari", "", "", true, false, false);
                break;
            case "forecast":
                SetHeaders("Kode", "Nama Barang", "Avg/Hari", "Stok", "Saran PO", "", "", true, false, false);
                break;
            case "sales-by-group":
                SetHeaders("Kode", "Kelompok", "Qty", "Omzet", "", "", "", false, false, false);
                break;
            case "consignment-sales":
                SetHeaders("SKU", "Barang", "Pemasok", "Terjual", "Hak Pemasok", "", "", true, false, false);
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
        "profit-loss" => new(
            r.GetString("TGL_TRANS"),
            $"{Num(r.GetInt("JML_TRANSAKSI"))} trx" + (r.GetInt("JML_RETUR") > 0 ? $" · {Num(r.GetInt("JML_RETUR"))} ret" : ""),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            Rp(r.GetDecimal("OMZET_BERSIH")),
            Rp(r.GetDecimal("TOTAL_HPP")),
            Rp(r.GetDecimal("LABA_KOTOR"))),

        "posisi-stok" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Rp(r.GetDecimal("HRG_BELI")),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("HRG_JUAL")),
            "",
            r.GetString("STATUS_STOK", "Aman"),
            ShowCol5: true, ShowCol6: false, ShowStatus: true,
            Col3Right: true),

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
            ShowCol5: true, ShowCol6: false, ShowStatus: true),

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
            ShowCol5: true, ShowCol6: true, ShowStatus: true,
            RawKey: r.GetString("KODE_BARANG"),
            Col7: $"{Rp(r.GetDecimal("LABA_KOTOR"))} ({Pct(r.GetDecimal("MARGIN_PERSEN"))})",
            ShowCol7: true,
            Col3Right: true),

        "salesman-commission" => new(
            r.GetString("KODE_KARYAWAN"),
            $"{Num(r.GetInt("JML_KOMISI"))} komisi",
            Rp(r.GetDecimal("TOTAL_KOMISI")),
            "",
            "",
            "",
            ShowCol5: false, ShowCol6: false),

        "loyalty-redemptions" => new(
            r.GetString("JENIS"),
            r.GetString("NOTRANS"),
            r.GetString("KODE_PELANGGAN"),
            r.GetString("TGL").Split('T')[0],
            Rp(r.GetDecimal("NILAI")),
            r.GetString("KETERANGAN"),
            ShowCol5: true, ShowCol6: true),

        "item-history" => new(
            r.GetString("TGL_TRANS").Split('T')[0],
            r.GetString("NOTRANS"),
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            $"M: {Num(r.GetDecimal("MASUK"))} | K: {Num(r.GetDecimal("KELUAR"))}",
            Num(r.GetDecimal("STOK_AKHIR")),
            ShowCol5: true, ShowCol6: true),

        "service-orders" => new(
            r.GetString("NOTRANS"),
            r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN")),
            r.GetString("TGL_TERIMA").Split('T')[0],
            Rp(r.GetDecimal("JMLBAYAR")),
            r.GetString("STATUS"),
            "",
            ShowCol5: true),

        "expiring" => new(
            r.GetString("KODE_BARANG", r.GetString("kodeBarang")),
            r.GetString("NAMA_BARANG", r.GetString("namaBarang")),
            r.GetString("TGL_EXP", r.GetString("tglExpired")).Split('T')[0],
            Num(r.GetDecimal("STOK_AKHIR")),
            r.GetString("SISA_HARI", "-"),
            "",
            ShowCol5: true),

        "forecast" => new(
            r.GetString("KODE_BARANG", r.GetString("kodeBarang")),
            r.GetString("NAMA_BARANG", r.GetString("namaBarang")),
            Num(r.GetDecimal("AVG_DAILY_SALES")),
            Num(r.GetDecimal("STOK_AKHIR")),
            Num(r.GetDecimal("SUGGESTED_ORDER_QTY")),
            "",
            ShowCol5: true),

        "sales-by-group" => new(
            r.GetString("KODE_KELOMPOK", r.GetString("key")),
            r.GetString("NAMA_KELOMPOK", r.GetString("label")),
            Num(r.GetDecimal("QTY_TERJUAL")),
            Rp(r.GetDecimal("TOTAL_OMZET")),
            "",
            ""),

        "consignment-sales" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK")),
            Num(r.GetDecimal("QTY_TERJUAL")),
            Rp(r.GetDecimal("HAK_PEMASOK")),
            "",
            ShowCol5: true),

        "top-items" => new(
            $"#{r.GetInt("PERINGKAT")} · {r.GetString("KODE_BARANG")}",
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            $"{Num(r.GetDecimal("QTY_TERJUAL"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            Col3Right: true),

        "top-revenue" => new(
            $"#{r.GetInt("PERINGKAT")} · {r.GetString("KODE_BARANG")}",
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("MARGIN_PERSEN")),
            Num(r.GetDecimal("QTY_TERJUAL")),
            Rp(r.GetDecimal("TOTAL_OMZET")),
            Rp(r.GetDecimal("LABA_KOTOR")),
            Col3Right: true),

        "low-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            r.GetString("NAMA_PEMASOK"),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} / {Num(r.GetDecimal("STOK_MIN"))}",
            $"+{Num(r.GetDecimal("REKOMENDASI_PO"))}",
            Rp(r.GetDecimal("ESTIMASI_MODAL")),
            r.GetString("STATUS", "Kurang"),
            ShowCol5: true, ShowCol6: true, ShowStatus: true),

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
            ShowCol5: true, ShowCol6: false, ShowStatus: true),

        "dead-stock" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Rp(r.GetDecimal("HRG_BELI")),
            $"{r.GetString("TGL_JUAL_AKHIR")} ({r.GetString("HARI_TIDAK_TERJUAL")})",
            Num(r.GetDecimal("STOK_AKHIR")),
            Rp(r.GetDecimal("NILAI_MENGENDAP")),
            Col3Right: true),

        "stock-valuation" => new(
            r.GetString("KODE_BARANG"),
            r.GetString("NAMA_BARANG"),
            Pct(r.GetDecimal("PORSI_PERSEN")),
            $"{Num(r.GetDecimal("STOK_AKHIR"))} {r.GetString("SATUAN", "")}".Trim(),
            Rp(r.GetDecimal("HRG_BELI")),
            Rp(r.GetDecimal("NILAI_PERSEDIAAN")),
            Col3Right: true),

        _ => new(
            r.Fields.Keys.ElementAtOrDefault(0) is string k1 ? r.GetString(k1) : "-",
            r.Fields.Keys.ElementAtOrDefault(1) is string k2 ? r.GetString(k2) : "-",
            r.Fields.Keys.ElementAtOrDefault(2) is string k3 ? r.GetString(k3) : "-",
            r.Fields.Keys.ElementAtOrDefault(3) is string k4 ? r.GetString(k4) : "-",
            "", "", "", false, false, false)
    };
}
