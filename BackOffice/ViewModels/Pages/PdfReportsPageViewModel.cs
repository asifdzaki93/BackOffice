using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Contracts.ViewModels;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public partial class PdfReportsPageViewModel : ObservableRecipient, INavigationAware, IDisposable
{
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private CancellationTokenSource? _loadCts;
    private bool _divisionsLoaded;
    private bool _groupsLoaded;
    private readonly List<GroupFilterRecord> _allGroups = [];
    private bool _isInitializing;
    private PdfReportNavigationRequest? _pendingNavigationRequest;
    private string _sortBy = string.Empty;
    private bool _sortDescending;
    private string _subMode = string.Empty;

    public void CancelPendingOperations()
    {
        try
        {
            _loadCts?.Cancel();
            _loadCts?.Dispose();
            _loadCts = null;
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
        new("sales-detail", "Rincian Penjualan (Invoice)"),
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
        new("sales-by-group", "Penjualan per Kelompok"),
        new("salesman-commission", "Komisi Salesman"),
        new("loyalty-redemptions", "Penukaran Poin, Voucher & Hadiah"),
        new("item-history", "Histori Transaksi Barang"),
        new("service-orders", "Laporan Jasa / Service"),
        new("expiring", "Barang Akan Expired"),
        new("forecast", "Forecast & Reorder"),
        new("consignment-sales", "Penjualan & Settlement Konsinyasi"),
        new("purchasing-summary", "Pembelian & Belanja Pemasok")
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
    [NotifyPropertyChangedFor(nameof(SelectedReportKey))]
    [NotifyPropertyChangedFor(nameof(IsDateFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsDivisionFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsGroupFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsSearchFilterVisible))]
    [NotifyPropertyChangedFor(nameof(IsProductSalesReport))]
    [NotifyPropertyChangedFor(nameof(IsDeadStockDaysVisible))]
    [NotifyPropertyChangedFor(nameof(ShowSecondaryFilterRow))]
    private FilterOption? _selectedReportOption;

    [ObservableProperty] private FilterOption? _selectedPeriodOption;
    [ObservableProperty] private FilterOption? _selectedDivisionOption;
    [ObservableProperty] private FilterOption? _selectedGroupOption;
    [ObservableProperty] private FilterOption? _selectedDeadStockDaysOption;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-6);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSearchQuery))]
    private string _searchQuery = string.Empty;
    [ObservableProperty] private bool _includeZeroSales;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string _userLabel = "Admin";
    [ObservableProperty] private string _subtitleText = "Generator & pratinjau dokumen PDF A4 Portrait (QuestPDF)";

    // PDF State
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanExportOrPrint))]
    [NotifyPropertyChangedFor(nameof(ShowEmptyState))]
    private bool _hasPdf;
    [ObservableProperty] private int _pageCount;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanPrevPage))]
    [NotifyPropertyChangedFor(nameof(CanNextPage))]
    [NotifyPropertyChangedFor(nameof(PageInputText))]
    private int _currentPageNumber = 1;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZoomText))]
    private int _zoomPercent = 100;
    [ObservableProperty] private string _pdfFileSizeText = string.Empty;
    [ObservableProperty] private string _currentFileName = "laporan.pdf";

    public byte[]? CurrentPdfBytes { get; private set; }
    public event EventHandler<byte[]?>? PdfBytesChanged;
    public event EventHandler? ViewerStateChanged;
    public event EventHandler? FitWidthRequested;

    public string SelectedReportKey => SelectedReportOption?.Kode ?? "sales-detail";
    public bool HasSearchQuery => !string.IsNullOrWhiteSpace(SearchQuery);
    public bool IsProductSalesReport => SelectedReportKey == "sales-by-product";

    public bool IsDateFilterVisible => SelectedReportKey is
        "sales-detail" or "profit-loss" or "sales-by-hour" or
        "sales-by-division" or "sales-by-payment" or "sales-by-card" or
        "sales-by-product" or "top-items" or "top-revenue" or
        "sales-by-group" or "salesman-commission" or "loyalty-redemptions" or
        "service-orders" or "consignment-sales" or "purchasing-summary";

    public bool IsDivisionFilterVisible => SelectedReportKey is
        "sales-detail" or "profit-loss" or "posisi-stok" or "sales-by-product" or
        "top-items" or "top-revenue" or "low-stock" or "over-stock" or
        "zero-stock" or "dead-stock" or "stock-valuation" or "expiring" or "forecast";

    public bool IsGroupFilterVisible => IsDivisionFilterVisible;
    public bool IsSearchFilterVisible => SelectedReportKey is
        "sales-detail" or "sales-by-product" or "loyalty-redemptions" or
        "item-history" or "service-orders" or "expiring" or "forecast" or
        "consignment-sales" or "purchasing-summary";
    public bool IsDeadStockDaysVisible => SelectedReportKey is "dead-stock" or "expiring" or "forecast";
    public bool ShowSecondaryFilterRow => IsDivisionFilterVisible || IsSearchFilterVisible || IsDeadStockDaysVisible;

    public bool CanExportOrPrint => HasPdf && !IsBusy && CurrentPdfBytes is { Length: > 0 };
    public bool ShowEmptyState => !HasPdf && !IsBusy;
    public bool CanPrevPage => HasPdf && CurrentPageNumber > 1;
    public bool CanNextPage => HasPdf && CurrentPageNumber < PageCount;
    public string PageInputText => CurrentPageNumber.ToString();
    public string ZoomText => $"{ZoomPercent}%";

    public PdfReportsPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isInitializing = true;
        SelectedReportOption = ReportOptions[0]; // Rincian Penjualan (Invoice)
        SelectedPeriodOption = PeriodOptions[1]; // 7 Hari default (cepat & padat untuk pratinjau pertama)
        SelectedDivisionOption = Divisions[0];
        SelectedGroupOption = Groups[0];
        SelectedDeadStockDaysOption = DeadStockDayOptions[0];
        _isInitializing = false;
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is PdfReportNavigationRequest request)
        {
            _pendingNavigationRequest = request;
            ApplyImmediateNavigationFields(request);
        }
    }

    public void OnNavigatedFrom()
    {
    }

    private void ApplyImmediateNavigationFields(PdfReportNavigationRequest req)
    {
        _isInitializing = true;
        try
        {
            var mappedKey = MapAnalyticsKeyToPdfKey(req.ReportKey, req.SubMode, out var resolvedSubMode);
            _sortBy = req.SortBy ?? string.Empty;
            _sortDescending = req.SortDescending;
            _subMode = resolvedSubMode;

            SelectedReportOption = ReportOptions.FirstOrDefault(r => string.Equals(r.Kode, mappedKey, StringComparison.OrdinalIgnoreCase)) ?? ReportOptions[0];
            SelectedPeriodOption = PeriodOptions.FirstOrDefault(p => string.Equals(p.Kode, req.PeriodKey, StringComparison.OrdinalIgnoreCase)) ?? PeriodOptions[0];
            FromDate = req.FromDate;
            ToDate = req.ToDate;
            SelectedDeadStockDaysOption = DeadStockDayOptions.FirstOrDefault(d => string.Equals(d.Kode, req.DeadStockDaysKey, StringComparison.OrdinalIgnoreCase)) ?? DeadStockDayOptions[0];
            SearchQuery = IsSearchFilterVisible ? (req.SearchQuery ?? string.Empty) : string.Empty;
            IncludeZeroSales = IsProductSalesReport && req.IncludeZeroSales;
            SubtitleText = $"{SelectedReportOption.Nama} · A4 Portrait siap cetak";
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private static string MapAnalyticsKeyToPdfKey(string reportKey, string? subMode, out string resolvedSubMode)
    {
        resolvedSubMode = subMode ?? string.Empty;
        var k = (reportKey ?? string.Empty).Trim().ToLowerInvariant();
        if (k == "profit-loss-monthly")
        {
            resolvedSubMode = "monthly";
            return "profit-loss";
        }
        if (k == "purchasing-by-supplier")
        {
            resolvedSubMode = "by-supplier";
            return "purchasing-summary";
        }
        if (k == "purchasing-returns")
        {
            resolvedSubMode = "returns";
            return "purchasing-summary";
        }
        return k;
    }

    /// <summary>
    /// Menerapkan filter divisi/kelompok yang dikirim dari halaman Analitik (ReportsPage) setelah daftar divisi/kelompok siap.
    /// </summary>
    public bool ConsumeAndApplyPendingNavigationRequest()
    {
        var req = _pendingNavigationRequest;
        if (req is null) return false;
        _pendingNavigationRequest = null;

        ApplyImmediateNavigationFields(req);
        _isInitializing = true;
        try
        {
            SelectedDivisionOption = Divisions.FirstOrDefault(d => string.Equals(d.Kode, req.DivisionKey, StringComparison.OrdinalIgnoreCase)) ?? Divisions[0];
            RefreshCascadingGroups();
            SelectedGroupOption = Groups.FirstOrDefault(g => string.Equals(g.Kode, req.GroupKey, StringComparison.OrdinalIgnoreCase)) ?? Groups[0];
        }
        finally
        {
            _isInitializing = false;
        }
        return true;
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
    }

    partial void OnSelectedDivisionOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        RefreshCascadingGroups();
    }

    partial void OnSelectedReportOptionChanged(FilterOption? value)
    {
        if (_isInitializing || value is null) return;
        _sortBy = string.Empty;
        _sortDescending = false;
        _subMode = string.Empty;
        if (!IsSearchFilterVisible && value.Kode != "purchasing-summary") SearchQuery = string.Empty;
        if (!IsProductSalesReport) IncludeZeroSales = false;
        SubtitleText = $"{value.Nama} · A4 Portrait siap cetak";
    }

    partial void OnIsBusyChanged(bool value)
    {
        OnPropertyChanged(nameof(CanExportOrPrint));
        OnPropertyChanged(nameof(ShowEmptyState));
    }

    public async Task EnsureFiltersLoadedAsync(CancellationToken ct = default)
    {
        if (!_divisionsLoaded)
        {
            var res = await _apiClient.GetRowsAsync("/api/master/divisions", ct);
            if (!ct.IsCancellationRequested && res.Success && res.Data is not null)
            {
                _isInitializing = true;
                try
                {
                    Divisions.Clear();
                    var all = new FilterOption("", "Semua Divisi");
                    Divisions.Add(all);
                    foreach (var r in res.Data)
                    {
                        var kode = r.GetString("KODE_DIVISI", "").Trim();
                        var nama = r.GetString("NAMA_DIVISI", "").Trim();
                        if (!string.IsNullOrEmpty(kode))
                            Divisions.Add(new(kode, string.IsNullOrEmpty(nama) ? kode : nama));
                    }
                    SelectedDivisionOption = all;
                    _divisionsLoaded = true;
                }
                finally { _isInitializing = false; }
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
                    var div = r.GetString("KODE_DIVISI", "").Trim();
                    if (!string.IsNullOrEmpty(kode))
                        _allGroups.Add(new(kode, string.IsNullOrEmpty(nama) ? kode : nama, div));
                }
                _groupsLoaded = true;
                RefreshCascadingGroups();
            }
        }
    }

    private void RefreshCascadingGroups()
    {
        var divKode = SelectedDivisionOption?.Kode ?? string.Empty;
        var prevKel = SelectedGroupOption?.Kode ?? string.Empty;
        _isInitializing = true;
        try
        {
            Groups.Clear();
            var all = new FilterOption("", "Semua Kelompok");
            Groups.Add(all);
            foreach (var g in _allGroups)
            {
                if (string.IsNullOrEmpty(divKode) ||
                    string.IsNullOrEmpty(g.KodeDivisi) ||
                    string.Equals(g.KodeDivisi, divKode, StringComparison.OrdinalIgnoreCase))
                {
                    Groups.Add(new(g.Kode, g.Nama));
                }
            }
            SelectedGroupOption = Groups.FirstOrDefault(x => string.Equals(x.Kode, prevKel, StringComparison.OrdinalIgnoreCase)) ?? all;
        }
        finally { _isInitializing = false; }
    }

    public string BuildPdfEndpoint()
    {
        var key = SelectedReportKey;
        var parts = new List<string>();

        if (IsDateFilterVisible || key == "purchasing-summary")
        {
            parts.Add($"from={FromDate:yyyy-MM-dd}");
            parts.Add($"to={ToDate:yyyy-MM-dd}");
        }
        if (IsDivisionFilterVisible && !string.IsNullOrWhiteSpace(SelectedDivisionOption?.Kode))
            parts.Add($"divisi={Uri.EscapeDataString(SelectedDivisionOption.Kode)}");
        if (IsGroupFilterVisible && !string.IsNullOrWhiteSpace(SelectedGroupOption?.Kode))
            parts.Add($"kelompok={Uri.EscapeDataString(SelectedGroupOption.Kode)}");
        if ((IsSearchFilterVisible || key == "purchasing-summary") && !string.IsNullOrWhiteSpace(SearchQuery))
            parts.Add($"q={Uri.EscapeDataString(SearchQuery.Trim())}");
        if (IsProductSalesReport && IncludeZeroSales)
            parts.Add("includeZeroSales=true");
        if (IsDeadStockDaysVisible || key == "forecast")
            parts.Add($"days={SelectedDeadStockDaysOption?.Kode ?? "30"}");
        if (!string.IsNullOrWhiteSpace(_subMode))
            parts.Add($"subMode={Uri.EscapeDataString(_subMode)}");
        if (!string.IsNullOrWhiteSpace(_sortBy))
            parts.Add($"sortBy={Uri.EscapeDataString(_sortBy)}&sortDir={(_sortDescending ? "desc" : "asc")}");

        parts.Add("refresh=true");

        var qs = parts.Count > 0 ? "?" + string.Join("&", parts) : string.Empty;
        return $"/api/reports/pdf/{key}{qs}";
    }

    [RelayCommand]
    public async Task GeneratePdfAsync()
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
            if (!_divisionsLoaded || !_groupsLoaded)
                await EnsureFiltersLoadedAsync(ct);

            var endpoint = BuildPdfEndpoint();
            var res = await _apiClient.DownloadBytesAsync(endpoint, ct);
            if (ct.IsCancellationRequested) return;

            if (!res.Success || res.Data is null || res.Data.Length < 4)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal menghasilkan dokumen PDF dari server API.";
                CurrentPdfBytes = null;
                HasPdf = false;
                PageCount = 0;
                PdfFileSizeText = string.Empty;
                PdfBytesChanged?.Invoke(this, null);
                return;
            }

            CurrentPdfBytes = res.Data;
            CurrentFileName = $"{SelectedReportKey.Replace('-', '_')}_{DateTime.Now:yyyyMMdd_HHmm}.pdf";
            PdfFileSizeText = FormatFileSize(res.Data.Length);
            CurrentPageNumber = 1;
            HasPdf = true;
            SubtitleText = $"{SelectedReportOption?.Nama} · A4 Portrait · {PdfFileSizeText}";
            PdfBytesChanged?.Invoke(this, res.Data);
        }
        catch (OperationCanceledException)
        {
            // Permintaan sebelumnya dibatalkan.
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

    [RelayCommand]
    private void ClearSearch() => SearchQuery = string.Empty;

    [RelayCommand]
    private void PrevPage()
    {
        if (!CanPrevPage) return;
        CurrentPageNumber--;
        ViewerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void NextPage()
    {
        if (!CanNextPage) return;
        CurrentPageNumber++;
        ViewerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void JumpToPage(int target)
    {
        if (!HasPdf || PageCount <= 0) return;
        var clamped = Math.Clamp(target, 1, PageCount);
        if (clamped == CurrentPageNumber)
        {
            OnPropertyChanged(nameof(PageInputText));
            return;
        }
        CurrentPageNumber = clamped;
        ViewerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ZoomIn()
    {
        ZoomPercent = Math.Min(250, ZoomPercent + 25);
        ViewerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ZoomOut()
    {
        ZoomPercent = Math.Max(50, ZoomPercent - 25);
        ViewerStateChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void FitWidth() => FitWidthRequested?.Invoke(this, EventArgs.Empty);

    public void SetPageCount(int count)
    {
        PageCount = Math.Max(0, count);
        if (CurrentPageNumber > PageCount && PageCount > 0)
            CurrentPageNumber = PageCount;
        OnPropertyChanged(nameof(CanPrevPage));
        OnPropertyChanged(nameof(CanNextPage));
    }

    private static string FormatFileSize(int bytes) => bytes switch
    {
        >= 1_048_576 => $"{bytes / 1_048_576.0:N1} MB",
        >= 1_024 => $"{bytes / 1_024.0:N0} KB",
        _ => $"{bytes} B"
    };
}
