using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;
using BackOffice.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record PurchasingRowModel(
    string Nomor,
    string Tanggal,
    string Pihak,
    string Info,
    string TotalText,
    string StatusText,
    bool CanReceivePo,
    bool CanPayDebt,
    DataRowItem Raw);

public partial class PurchasingPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-29);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private string _searchQuery = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    [NotifyPropertyChangedFor(nameof(IsCustomDateEnabled))]
    private FilterOption? _selectedPeriodOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedSupplierOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedDocStatusOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPaymentOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPayStatusOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPayableStatusOption;

    public IReadOnlyList<FilterOption> PeriodOptions { get; } =
    [
        new("30d", "30 Hari"),
        new("today", "Hari Ini"),
        new("7d", "7 Hari"),
        new("year", "Tahun Ini"),
        new("all", "Semua Periode")
    ];
    public ObservableCollection<FilterOption> Suppliers { get; } = [new("", "Semua Pemasok")];
    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public IReadOnlyList<FilterOption> DocumentStatusOptions { get; } =
    [
        new("all", "Semua Dokumen"),
        new("po", "PO Menunggu"),
        new("received", "Sudah Diterima")
    ];
    public IReadOnlyList<FilterOption> PaymentOptions { get; } =
    [
        new("all", "Semua Bayar"),
        new("Tunai", "Tunai"),
        new("Kredit", "Kredit"),
        new("Transfer", "Transfer")
    ];
    public IReadOnlyList<FilterOption> PaymentStatusOptions { get; } =
    [
        new("all", "Semua Status Bayar"),
        new("lunas", "Lunas"),
        new("hutang", "Belum Lunas")
    ];
    public IReadOnlyList<FilterOption> PayableStatusOptions { get; } =
    [
        new("unpaid", "Belum Terbayar"),
        new("paid", "Sudah Terbayar"),
        new("all", "Semua Data")
    ];

    public bool HasActiveFilters =>
        !string.IsNullOrEmpty(SelectedSupplierOption?.Kode) ||
        (SelectedDocStatusOption?.Kode ?? "all") != "all" ||
        (SelectedPaymentOption?.Kode ?? "all") != "all" ||
        (SelectedPayStatusOption?.Kode ?? "all") != "all" ||
        (SelectedPeriodOption?.Kode ?? "30d") != "30d" ||
        !string.IsNullOrWhiteSpace(SearchQuery);

    public bool IsCustomDateEnabled => (SelectedPeriodOption?.Kode ?? "30d") != "all";

    private bool _isUpdatingFilters;
    private bool _suppliersLoaded;
    private string? _pendingSelectNoTrans;
    private PurchasingNavigationArgs? _pendingNavArgs;
    private string _lastFilterSignature = string.Empty;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _subtitleText = "Manajemen Purchase Order & penerimaan barang";
    [ObservableProperty] private string _userLabel = "Admin";

    // 4 KPI Cards
    [ObservableProperty] private string _kpiPoCount = "0 PO";
    [ObservableProperty] private string _kpiReceivedCount = "0 Transaksi";
    [ObservableProperty] private string _kpiTotalBeli = "Rp 0";
    [ObservableProperty] private string _kpiTotalHutang = "Rp 0";

    // Panel Detail Kanan
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private string _detailNomor = string.Empty;
    [ObservableProperty] private string _detailTanggal = string.Empty;
    [ObservableProperty] private string _detailPihak = string.Empty;
    [ObservableProperty] private string _detailMetadata = string.Empty;
    [ObservableProperty] private string _detailStatus = string.Empty;
    [ObservableProperty] private string _detailSubtotal = "Rp 0";
    [ObservableProperty] private string _detailDiskon = "Rp 0";
    [ObservableProperty] private string _detailBiayaLain = "Rp 0";
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private bool _hasDebtBreakdown;
    [ObservableProperty] private bool _hasJenisJatuhTempo;
    [ObservableProperty] private string _detailJenisJatuhTempo = string.Empty;
    [ObservableProperty] private bool _hasJatuhTempoInduk;
    [ObservableProperty] private string _detailJatuhTempoInduk = string.Empty;
    [ObservableProperty] private bool _hasBiayaAdminHutang;
    [ObservableProperty] private string _detailBiayaAdminHutang = "Rp 0";
    [ObservableProperty] private string _detailTotalHutang = "Rp 0";
    [ObservableProperty] private bool _hasPotonganCicilan;
    [ObservableProperty] private string _detailPotonganCicilan = "Rp 0";
    [ObservableProperty] private bool _hasDendaCicilan;
    [ObservableProperty] private string _detailDendaCicilan = "Rp 0";
    [ObservableProperty] private string _detailSudahDibayarHutang = "Rp 0";
    [ObservableProperty] private string _detailSisaHutang = "Rp 0";
    [ObservableProperty] private string _detailRefNo = string.Empty;
    [ObservableProperty] private bool _hasDetailRefNo;
    [ObservableProperty] private bool _hasDetailInstallments;
    [ObservableProperty] private bool _detailCanReceive;
    [ObservableProperty] private bool _detailCanDeletePo;
    [ObservableProperty] private bool _detailCanReturn;
    [ObservableProperty] private bool _detailCanDeleteGiro;
    [ObservableProperty] private bool _detailCanSettleConsignment;
    [ObservableProperty] private bool _detailCanPay;
    [ObservableProperty] private bool _detailCanPrintPdf;
    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending = true;
    [ObservableProperty] private PurchasingRowModel? _selectedRow;

    [ObservableProperty]
    private IncrementalLoadingCollection<PurchasingRowModel>? _rows;
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];
    public ObservableCollection<InstallmentScheduleItem> DetailInstallments { get; } = [];
    public List<PurchaseReturnableItem> CurrentReturnableItems { get; } = [];

    // Multi-Select State
    private readonly HashSet<string> _selectedNos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PurchasingRowModel> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    public int SelectedCount => _selectedNos.Count;
    public bool HasSelection => _selectedNos.Count > 0;
    public string SelectionSummaryText => $"{_selectedNos.Count:N0} transaksi dipilih";

    public bool CanReceiptsOrPo => _sessionService.HasAnyMenuAccess("MN0026", "MN0027", "MN0057");
    public bool CanPayables => _sessionService.HasAnyMenuAccess("MN0059", "MN0028");
    public bool CanReturns => _sessionService.HasMenuAccess("MN0031");
    public bool CanGiro => _sessionService.HasMenuAccess("MN0113");
    public bool CanConsignment => _sessionService.HasAnyMenuAccess("MN0036", "MN0038");
    public bool CanAddInCurrentTab => SelectedTabIndex is 0 or 2 or 3;
    public bool IsDateFilterVisible => SelectedTabIndex is 0 or 2 or 4;
    public bool IsReceiptsTab => SelectedTabIndex == 0;
    public bool IsPayablesTab => SelectedTabIndex == 1;
    public bool IsConsignmentTab => SelectedTabIndex == 4;
    public IKasirApiClient ApiClient => _apiClient;

    public PurchasingPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isUpdatingFilters = true;
        SelectedPeriodOption = PeriodOptions[0];
        SelectedSupplierOption = Suppliers[0];
        SelectedDocStatusOption = DocumentStatusOptions[0];
        SelectedPaymentOption = PaymentOptions[0];
        SelectedPayStatusOption = PaymentStatusOptions[0];
        SelectedPayableStatusOption = PayableStatusOptions[0];
        _isUpdatingFilters = false;
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is PurchasingNavigationArgs args)
            _pendingNavArgs = args;
    }

    public void OnNavigatedFrom() { }

    public async Task<bool> ApplyPendingNavigationIfAnyAsync()
    {
        if (_pendingNavArgs is { } args)
        {
            _pendingNavArgs = null;
            await ApplyNavigationArgsAsync(args);
            return true;
        }
        return false;
    }

    private async Task ApplyNavigationArgsAsync(PurchasingNavigationArgs args)
    {
        await EnsureSuppliersLoadedAsync();
        _isUpdatingFilters = true;
        try
        {
            SelectedTabIndex = 0;
            if (args.ShowAllPeriod)
                SelectedPeriodOption = PeriodOptions.FirstOrDefault(p => p.Kode == "all") ?? PeriodOptions[^1];

            if (!string.IsNullOrWhiteSpace(args.SupplierCode))
            {
                var sup = Suppliers.FirstOrDefault(s => string.Equals(s.Kode, args.SupplierCode.Trim(), StringComparison.OrdinalIgnoreCase));
                SelectedSupplierOption = sup ?? Suppliers[0];
            }
            if (!string.IsNullOrWhiteSpace(args.NoTrans))
            {
                SearchQuery = args.NoTrans.Trim();
                _pendingSelectNoTrans = args.NoTrans.Trim();
            }
            else
            {
                SearchQuery = string.Empty;
                _pendingSelectNoTrans = null;
                IsDetailOpen = false;
                SelectedRow = null;
            }
            OnPropertyChanged(nameof(SelectedSupplierOption));
            OnPropertyChanged(nameof(IsCustomDateEnabled));
            OnPropertyChanged(nameof(HasActiveFilters));
        }
        finally { _isUpdatingFilters = false; }
        await LoadAsync();
    }

    public async Task EnsureSuppliersLoadedAsync()
    {
        if (_suppliersLoaded) return;
        var resTask = _apiClient.GetMasterLookupsAsync();
        var whTask = _apiClient.GetRowsAsync("/api/master/warehouses");
        await Task.WhenAll(resTask, whTask);
        var res = resTask.Result;
        if (!res.Success || res.Data is null) return;

        _isUpdatingFilters = true;
        try
        {
            var prev = SelectedSupplierOption?.Kode ?? string.Empty;
            Suppliers.Clear();
            Suppliers.Add(new("", "Semua Pemasok"));
            foreach (var s in res.Data.Suppliers)
                if (!string.IsNullOrEmpty(s.Kode))
                    Suppliers.Add(new(s.Kode, string.IsNullOrEmpty(s.Nama) ? s.Kode : s.Nama));
            SelectedSupplierOption = Suppliers.FirstOrDefault(s => string.Equals(s.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? Suppliers[0];

            Warehouses.Clear();
            if (whTask.Result.Success && whTask.Result.Data is not null)
            {
                foreach (var w in whTask.Result.Data)
                {
                    var kd = w.GetString("KODE_GUDANG");
                    var nm = w.GetString("NAMA_GUDANG", kd);
                    if (!string.IsNullOrEmpty(kd)) Warehouses.Add(new(kd, nm));
                }
            }
            if (Warehouses.Count == 0) Warehouses.Add(new("GD01", "GD01"));

            _suppliersLoaded = true;
        }
        finally { _isUpdatingFilters = false; }
    }

    partial void OnSelectedPeriodOptionChanged(FilterOption? value)
    {
        OnPropertyChanged(nameof(IsCustomDateEnabled));
        if (_isUpdatingFilters || value is null) return;
        _isUpdatingFilters = true;
        try
        {
            var today = DateTimeOffset.Now;
            switch (value.Kode)
            {
                case "today": FromDate = today; ToDate = today; break;
                case "7d": FromDate = today.AddDays(-6); ToDate = today; break;
                case "30d": FromDate = today.AddDays(-29); ToDate = today; break;
                case "year": FromDate = new DateTimeOffset(today.Year, 1, 1, 0, 0, 0, today.Offset); ToDate = today; break;
                case "all": FromDate = new DateTimeOffset(2000, 1, 1, 0, 0, 0, today.Offset); ToDate = today; break;
            }
        }
        finally { _isUpdatingFilters = false; }
        _ = LoadAsync();
    }

    partial void OnSelectedSupplierOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedDocStatusOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedPaymentOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedPayStatusOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedPayableStatusOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        _isUpdatingFilters = true;
        try
        {
            SearchQuery = string.Empty;
            SelectedPeriodOption = PeriodOptions[0];
            FromDate = DateTimeOffset.Now.AddDays(-29);
            ToDate = DateTimeOffset.Now;
            SelectedSupplierOption = Suppliers[0];
            SelectedDocStatusOption = DocumentStatusOptions[0];
            SelectedPaymentOption = PaymentOptions[0];
            SelectedPayStatusOption = PaymentStatusOptions[0];
            SelectedPayableStatusOption = PayableStatusOptions[0];
            OnPropertyChanged(nameof(IsCustomDateEnabled));
        }
        finally { _isUpdatingFilters = false; }
        await LoadAsync();
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        IsDetailOpen = false;
        ClearSelection();
        SortColumn = "col2";
        SortDescending = true;
        OnPropertyChanged(nameof(CanAddInCurrentTab));
        OnPropertyChanged(nameof(IsDateFilterVisible));
        OnPropertyChanged(nameof(IsReceiptsTab));
        OnPropertyChanged(nameof(IsPayablesTab));
        OnPropertyChanged(nameof(IsConsignmentTab));
        _ = LoadAsync();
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
            SortDescending = columnKey is "col2" or "col5";
        }
        await LoadAsync();
    }

    [RelayCommand]
    private void CloseDetail() => IsDetailOpen = false;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;

        try
        {
            await EnsureSuppliersLoadedAsync();
            var sig = $"{SelectedTabIndex}|{SelectedPeriodOption?.Kode}|{FromDate:yyyy-MM-dd}|{ToDate:yyyy-MM-dd}|{SelectedSupplierOption?.Kode}|{SelectedDocStatusOption?.Kode}|{SelectedPaymentOption?.Kode}|{SelectedPayStatusOption?.Kode}|{SelectedPayableStatusOption?.Kode}|{SearchQuery?.Trim()}";
            if (!string.Equals(_lastFilterSignature, sig, StringComparison.OrdinalIgnoreCase))
            {
                _lastFilterSignature = sig;
                ClearSelection();
            }

            switch (SelectedTabIndex)
            {
                case 0: await LoadReceiptsAsync(); break;
                case 1: await LoadPayablesAsync(); break;
                case 2: await LoadReturnsAsync(); break;
                case 3: await LoadGirosAsync(); break;
                case 4: await LoadConsignmentsAsync(); break;
            }
        }
        finally { IsBusy = false; }
    }

    private async Task LoadReceiptsAsync()
    {
        bool isAllPeriod = (SelectedPeriodOption?.Kode ?? "30d") == "all";
        var from = isAllPeriod ? "2000-01-01" : FromDate.ToString("yyyy-MM-dd");
        var to = isAllPeriod ? DateTime.Today.ToString("yyyy-MM-dd") : ToDate.ToString("yyyy-MM-dd");
        var qParam = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"&q={Uri.EscapeDataString(SearchQuery.Trim())}";
        var supKode = SelectedSupplierOption?.Kode;
        var supParam = string.IsNullOrWhiteSpace(supKode) ? "" : $"&supplier={Uri.EscapeDataString(supKode.Trim())}";
        var docSt = SelectedDocStatusOption?.Kode;
        var stParam = string.IsNullOrWhiteSpace(docSt) || docSt == "all" ? "" : $"&status={Uri.EscapeDataString(docSt)}";
        var pay = SelectedPaymentOption?.Kode;
        var payParam = string.IsNullOrWhiteSpace(pay) || pay == "all" ? "" : $"&payment={Uri.EscapeDataString(pay)}";
        var paySt = SelectedPayStatusOption?.Kode;
        var payStParam = string.IsNullOrWhiteSpace(paySt) || paySt == "all" ? "" : $"&paymentStatus={Uri.EscapeDataString(paySt)}";
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";

        var collection = new IncrementalLoadingCollection<PurchasingRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/purchasing/receipts?from={from}&to={to}&page={page}&limit={limit}{qParam}{supParam}{stParam}{payParam}{payStParam}{sortParam}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat pembelian.";
                return ([], false);
            }

            if (page == 1 && res.Meta is not null)
            {
                KpiPoCount = $"{res.Meta.PoCount:N0} PO";
                KpiReceivedCount = $"{res.Meta.ReceivedCount:N0} Transaksi";
                KpiTotalBeli = $"Rp {res.Meta.TotalBeli.ToString("N0", IdCulture)}";
                KpiTotalHutang = $"Rp {res.Meta.TotalHutang.ToString("N0", IdCulture)}";
                SubtitleText = $"Total {res.Meta.Total:N0} transaksi ({(isAllPeriod ? "Semua Periode" : $"{from} s/d {to}")})";
            }

            var list = new List<PurchasingRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var no = r.GetString("NOTRANS");
                var sup = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
                var statusBeli = r.GetInt("STATUS_BELI");
                var caraBayar = r.GetString("CARA_BAYAR");
                var statusTerbayar = r.Fields.ContainsKey("STATUS_TERBAYAR")
                    ? r.GetInt("STATUS_TERBAYAR")
                    : (string.Equals(caraBayar, "Kredit", StringComparison.OrdinalIgnoreCase) ? 0 : 1);
                var canPay = statusBeli == 1 && statusTerbayar == 0 && _sessionService.HasMenuAccess("MN0028");
                var tot = r.GetDecimal("TOTAL_TRANS");
                if (tot == 0) tot = r.GetDecimal("JML_BAYAR");

                list.Add(new PurchasingRowModel(
                    no,
                    r.GetString("TGL_TRANS").Split('T')[0],
                    sup,
                    caraBayar,
                    $"Rp {tot.ToString("N0", IdCulture)}",
                    statusBeli == 0 ? "Order (PO)" : (statusTerbayar == 0 ? "Diterima · Hutang" : "Diterima"),
                    statusBeli == 0 && _sessionService.HasMenuAccess("MN0027"),
                    canPay,
                    r));
            }

            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;

        if (!string.IsNullOrWhiteSpace(_pendingSelectNoTrans))
        {
            var targetNo = _pendingSelectNoTrans;
            _pendingSelectNoTrans = null;
            var match = collection.FirstOrDefault(r => string.Equals(r.Nomor, targetNo, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                SelectedRow = match;
                await OpenDetailAsync(match);
            }
        }
    }

    private async Task LoadPayablesAsync()
    {
        var supKode = SelectedSupplierOption?.Kode;
        var st = SelectedPayableStatusOption?.Kode ?? "unpaid";
        var qs = new List<string> { $"status={Uri.EscapeDataString(st)}" };
        if (!string.IsNullOrWhiteSpace(supKode)) qs.Add($"supplier={Uri.EscapeDataString(supKode.Trim())}");
        var res = await _apiClient.GetRowsAsync($"/api/purchasing/payables?{string.Join("&", qs)}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat hutang."; return; }

        decimal sumSaldo = 0m;
        var list = new List<PurchasingRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var sup = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
            if (!Matches(no, sup)) continue;

            var saldo = r.GetDecimal("JML_SALDO");
            var totalHutang = r.GetDecimal("JML_PIUTANG");
            sumSaldo += saldo;
            list.Add(new PurchasingRowModel(
                no,
                r.GetString("TGL_TRANS").Split('T')[0],
                sup,
                $"Hutang: Rp {totalHutang.ToString("N0", IdCulture)}",
                $"Rp {saldo.ToString("N0", IdCulture)}",
                saldo > 0 ? "Belum Lunas" : "Lunas",
                false,
                saldo > 0 && _sessionService.HasMenuAccess("MN0028"),
                r));
        }

        list = SortPurchasingRows(list);
        var collection = new IncrementalLoadingCollection<PurchasingRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<PurchasingRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
        KpiTotalHutang = $"Rp {sumSaldo.ToString("N0", IdCulture)}";
        SubtitleText = $"Menampilkan bertahap ({list.Count:N0} tagihan hutang)";
    }

    private async Task LoadReturnsAsync()
    {
        bool isAll = (SelectedPeriodOption?.Kode ?? "30d") == "all";
        var from = isAll ? "2000-01-01" : FromDate.ToString("yyyy-MM-dd");
        var to = isAll ? DateTime.Today.ToString("yyyy-MM-dd") : ToDate.ToString("yyyy-MM-dd");
        var res = await _apiClient.GetRowsAsync($"/api/reports/returns/purchases?from={from}&to={to}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat retur pembelian."; return; }

        var supFilter = SelectedSupplierOption?.Kode;
        var list = new List<PurchasingRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var refNo = r.GetString("NOREF");
            var supKode = r.GetString("KODE_PEMASOK", "");
            if (!string.IsNullOrWhiteSpace(supFilter) && !string.Equals(supKode, supFilter, StringComparison.OrdinalIgnoreCase)) continue;
            if (!Matches(no, refNo)) continue;

            list.Add(new PurchasingRowModel(no, r.GetString("TGL_TRANS").Split('T')[0], $"Ref: {refNo}", "Retur Beli", $"Rp {r.GetDecimal("TOTAL_TRANS").ToString("N0", IdCulture)}", "Selesai", false, false, r));
        }
        list = SortPurchasingRows(list);
        var collection = new IncrementalLoadingCollection<PurchasingRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<PurchasingRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
        SubtitleText = $"Menampilkan bertahap ({list.Count:N0} retur pembelian)";
    }

    private async Task LoadGirosAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/purchasing/giro");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data giro."; return; }

        var list = new List<PurchasingRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NO_BG");
            var refNo = r.GetString("NOREF");
            if (!Matches(no, refNo)) continue;
            list.Add(new PurchasingRowModel(no, r.GetString("JATUH_TEMPO").Split('T')[0], refNo, r.GetString("KETERANGAN"), $"Rp {r.GetDecimal("JML_BG").ToString("N0", IdCulture)}", "Giro", false, false, r));
        }
        list = SortPurchasingRows(list);
        var collection = new IncrementalLoadingCollection<PurchasingRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<PurchasingRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
        SubtitleText = $"Menampilkan bertahap ({list.Count:N0} bilyet giro)";
    }

    private async Task LoadConsignmentsAsync()
    {
        var qs = new List<string>
        {
            $"from={FromDate:yyyy-MM-dd}",
            $"to={ToDate:yyyy-MM-dd}"
        };
        var supKode = SelectedSupplierOption?.Kode;
        if (!string.IsNullOrWhiteSpace(supKode))
            qs.Add($"supplier={Uri.EscapeDataString(supKode.Trim())}");

        var res = await _apiClient.GetRowsAsync($"/api/purchasing/consignments?{string.Join("&", qs)}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data konsinyasi."; return; }

        var list = new List<PurchasingRowModel>();
        decimal totalHak = 0m;
        decimal totalTerjual = 0m;
        foreach (var r in res.Data)
        {
            var kd = r.GetString("KODE_BARANG");
            var nm = r.GetString("NAMA_BARANG");
            var sup = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
            decimal terjual = r.GetDecimal("QTY_TERJUAL");
            decimal stok = r.GetDecimal("STOK_AKHIR");
            decimal hrgBeli = r.GetDecimal("HRG_BELI");
            decimal hak = r.GetDecimal("HAK_PEMASOK");
            if (hak == 0m && terjual > 0m) hak = terjual * hrgBeli;
            if (!Matches(kd, $"{nm} {sup}")) continue;
            totalTerjual += terjual;
            totalHak += hak;
            list.Add(new PurchasingRowModel(kd, $"Terjual: {terjual:0.##}", sup, nm, $"Rp {hak.ToString("N0", IdCulture)}", $"Stok: {stok:0.##}", false, false, r));
        }
        list = SortPurchasingRows(list);
        var collection = new IncrementalLoadingCollection<PurchasingRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<PurchasingRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
        SubtitleText = $"Konsinyasi {FromDate:dd/MM}–{ToDate:dd/MM} · {list.Count:N0} SKU · Terjual {totalTerjual:0.##} · Hak Rp {totalHak:N0}";
    }

    private List<PurchasingRowModel> SortPurchasingRows(List<PurchasingRowModel> list)
    {
        Func<PurchasingRowModel, string?> selector = SortColumn switch
        {
            "col1" => r => r.Nomor,
            "col2" => r => r.Tanggal,
            "col3" => r => r.Pihak,
            "col4" => r => r.Info,
            "col5" => r => r.TotalText,
            "col6" => r => r.StatusText,
            _ => r => r.Tanggal
        };
        return NaturalSortHelper.Sort(list, selector, SortDescending);
    }

    public async Task OpenDetailAsync(PurchasingRowModel row)
    {
        SelectedRow = row;
        DetailNomor = row.Nomor;
        DetailTanggal = row.Tanggal;
        DetailPihak = row.Pihak;
        DetailMetadata = row.Info;
        DetailStatus = row.StatusText;
        DetailSubtotal = row.TotalText;
        DetailDiskon = "Rp 0";
        DetailBiayaLain = "Rp 0";
        DetailTotal = row.TotalText;
        HasDebtBreakdown = false;
        HasJenisJatuhTempo = false;
        HasJatuhTempoInduk = false;
        HasBiayaAdminHutang = false;
        HasPotonganCicilan = false;
        HasDendaCicilan = false;
        DetailRefNo = row.Raw.GetString("NOREF", "");
        HasDetailRefNo = !string.IsNullOrWhiteSpace(DetailRefNo) && SelectedTabIndex == 2;
        DetailCanReceive = row.CanReceivePo;
        DetailCanDeletePo = SelectedTabIndex == 0 && row.CanReceivePo;
        DetailCanReturn = SelectedTabIndex == 0 && !row.CanReceivePo && CanReturns;
        DetailCanDeleteGiro = SelectedTabIndex == 3 && CanGiro;
        DetailCanSettleConsignment = SelectedTabIndex == 4 && CanConsignment;
        DetailCanPay = row.CanPayDebt;
        DetailCanPrintPdf = SelectedTabIndex is 0 or 1 or 2;
        DetailItems.Clear();
        DetailInstallments.Clear();
        HasDetailInstallments = false;
        CurrentReturnableItems.Clear();
        IsDetailOpen = true;

        if (SelectedTabIndex == 4)
        {
            decimal stokMasuk = row.Raw.GetDecimal("STOK_MASUK");
            decimal terjual = row.Raw.GetDecimal("QTY_TERJUAL");
            decimal stokAkhir = row.Raw.GetDecimal("STOK_AKHIR");
            decimal hrgBeli = row.Raw.GetDecimal("HRG_BELI");
            decimal hrgJual = row.Raw.GetDecimal("HRG_JUAL");
            decimal hak = row.Raw.GetDecimal("HAK_PEMASOK");
            decimal paid = row.Raw.GetDecimal("SUDAH_DIBAYAR");
            DetailItems.Add(new DetailLineItem("Stok Masuk (Total)", "Akumulasi barang masuk", $"{stokMasuk:N0}"));
            DetailItems.Add(new DetailLineItem("Terjual (Periode)", $"{FromDate:dd/MM/yyyy} – {ToDate:dd/MM/yyyy}", $"{terjual:N0}"));
            DetailItems.Add(new DetailLineItem("Sisa Stok", "Tersedia saat ini", $"{stokAkhir:N0}"));
            DetailItems.Add(new DetailLineItem("Harga Beli / Modal", $"Harga Jual: Rp {hrgJual.ToString("N0", IdCulture)}", $"Rp {hrgBeli.ToString("N0", IdCulture)}"));
            DetailItems.Add(new DetailLineItem("Hak Pemasok (Item Ini)", "Terjual × Harga Beli", $"Rp {hak.ToString("N0", IdCulture)}"));
            DetailItems.Add(new DetailLineItem("Sudah Dibayar (Pemasok)", "Periode aktif (Petty Cash)", $"Rp {paid.ToString("N0", IdCulture)}"));
            return;
        }

        if (SelectedTabIndex is 0 or 1 or 2)
        {
            var res = await _apiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(row.Nomor)}");
            if (!res.Success || res.Data is null) return;

            decimal hdrSubtotalApi = 0m, hdrPot = 0m, hdrBiaya = 0m, hdrAdmin = 0m, hdrTotal = 0m;
            if (res.Data.Fields.TryGetValue("header", out var hdrEl) && hdrEl.ValueKind == JsonValueKind.Object)
            {
                var faktur = GetJsonStr(hdrEl, "NOFAKTUR");
                var cb = GetJsonStr(hdrEl, "CARA_BAYAR");
                hdrPot = GetJsonDec(hdrEl, "POTONGAN");
                hdrBiaya = GetJsonDec(hdrEl, "BIAYA_LAIN");
                hdrAdmin = GetJsonDec(hdrEl, "biayaAdminNilai");
                if (hdrAdmin == 0) hdrAdmin = GetJsonDec(hdrEl, "BIAYA_ADMIN");
                decimal adminPct = GetJsonDec(hdrEl, "biayaAdminPersen");
                if (adminPct == 0) adminPct = GetJsonDec(hdrEl, "BIAYA_ADMIN_PERSEN");
                hdrSubtotalApi = GetJsonDec(hdrEl, "subtotalItems");
                hdrTotal = GetJsonDec(hdrEl, "totalBeli");
                if (hdrTotal == 0) hdrTotal = GetJsonDec(hdrEl, "TOTAL_BELI");
                if (hdrTotal == 0) hdrTotal = GetJsonDec(hdrEl, "TOTAL_TRANS");

                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(faktur)) parts.Add($"Faktur: {faktur}");
                if (!string.IsNullOrWhiteSpace(cb)) parts.Add(cb);
                if (hdrPot > 0) parts.Add($"Pot: Rp {hdrPot:N0}");
                if (hdrBiaya > 0) parts.Add($"Biaya: Rp {hdrBiaya:N0}");
                if (parts.Count > 0) DetailMetadata = string.Join(" · ", parts);
                var nr = GetJsonStr(hdrEl, "NOREF");
                if (!string.IsNullOrWhiteSpace(nr)) { DetailRefNo = nr; HasDetailRefNo = true; }

                decimal totalHutang = GetJsonDec(hdrEl, "totalHutang");
                decimal potCicil = GetJsonDec(hdrEl, "totalPotonganCicilan");
                decimal dendaCicil = GetJsonDec(hdrEl, "totalDendaCicilan");
                decimal sudahBayar = GetJsonDec(hdrEl, "sudahDibayar");
                decimal sisaHutang = GetJsonDec(hdrEl, "sisaHutang");
                string jnsJth = GetJsonStr(hdrEl, "jenisJatuhTempo");
                if (string.IsNullOrWhiteSpace(jnsJth)) jnsJth = GetJsonStr(hdrEl, "JNS_CICILAN");
                string tglJth = GetJsonStr(hdrEl, "tglJatuhTempo").Split('T')[0];
                if (string.IsNullOrWhiteSpace(tglJth)) tglJth = GetJsonStr(hdrEl, "TGL_JTH_TEMPO").Split('T')[0];
                bool isCreditDebt = cb.Equals("Kredit", StringComparison.OrdinalIgnoreCase) || SelectedTabIndex == 1 || totalHutang > 0 && GetJsonDec(hdrEl, "jmlCicilan") > 0;

                if (isCreditDebt && totalHutang > 0)
                {
                    HasDebtBreakdown = true;
                    HasJenisJatuhTempo = !string.IsNullOrWhiteSpace(jnsJth);
                    DetailJenisJatuhTempo = jnsJth;
                    HasJatuhTempoInduk = !string.IsNullOrWhiteSpace(tglJth);
                    DetailJatuhTempoInduk = tglJth;
                    HasBiayaAdminHutang = adminPct > 0 || hdrAdmin > 0;
                    DetailBiayaAdminHutang = adminPct > 0 ? $"{adminPct:0.##}% · Rp {hdrAdmin.ToString("N0", IdCulture)}" : $"Rp {hdrAdmin.ToString("N0", IdCulture)}";
                    DetailTotalHutang = $"Rp {totalHutang.ToString("N0", IdCulture)}";
                    HasPotonganCicilan = potCicil > 0;
                    DetailPotonganCicilan = $"-Rp {potCicil.ToString("N0", IdCulture)}";
                    HasDendaCicilan = dendaCicil > 0;
                    DetailDendaCicilan = $"+Rp {dendaCicil.ToString("N0", IdCulture)}";
                    DetailSudahDibayarHutang = $"Rp {sudahBayar.ToString("N0", IdCulture)}";
                    DetailSisaHutang = $"Rp {sisaHutang.ToString("N0", IdCulture)}";
                    DetailStatus = sisaHutang > 0 ? "Belum Lunas" : "Lunas";
                    DetailCanPay = sisaHutang > 0 && _sessionService.HasMenuAccess("MN0028");
                }
            }

            decimal itemsSubSum = 0m;
            if (res.Data.Fields.TryGetValue("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in itemsEl.EnumerateArray())
                {
                    var kd = GetJsonStr(it, "KODE_BARANG");
                    var nm = GetJsonStr(it, "NAMA_BARANG");
                    var sat = GetJsonStr(it, "SATUAN_BELI");
                    if (string.IsNullOrWhiteSpace(sat)) sat = GetJsonStr(it, "SATUAN");
                    if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
                    var qty = GetJsonDec(it, "QTY");
                    if (qty == 0) qty = GetJsonDec(it, "QTY_BELI");
                    var hrg = GetJsonDec(it, "HRG_BELI");
                    var sub = GetJsonDec(it, "SUBTOTAL");
                    if (sub == 0) sub = qty * hrg;
                    itemsSubSum += sub;
                    DetailItems.Add(new DetailLineItem(string.IsNullOrWhiteSpace(nm) ? "-" : nm, $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}", $"Rp {sub.ToString("N0", IdCulture)}"));
                    if (qty > 0 && !string.IsNullOrWhiteSpace(kd))
                        CurrentReturnableItems.Add(new PurchaseReturnableItem(kd, nm, sat, qty, hrg));
                }
            }

            decimal subFinal = hdrSubtotalApi > 0 ? hdrSubtotalApi : itemsSubSum;
            decimal totFinal = hdrTotal > 0 ? hdrTotal : Math.Max(0m, subFinal - hdrPot + hdrBiaya + hdrAdmin);
            DetailSubtotal = $"Rp {subFinal.ToString("N0", IdCulture)}";
            DetailDiskon = hdrPot > 0 ? $"-Rp {hdrPot.ToString("N0", IdCulture)}" : "Rp 0";
            DetailBiayaLain = $"Rp {(hdrBiaya + hdrAdmin).ToString("N0", IdCulture)}";
            DetailTotal = $"Rp {totFinal.ToString("N0", IdCulture)}";

            if (res.Data.Fields.TryGetValue("installments", out var instEl) && instEl.ValueKind == JsonValueKind.Array)
            {
                bool canPayPerm = _sessionService.HasMenuAccess("MN0028");
                foreach (var ci in instEl.EnumerateArray())
                {
                    int ke = (int)GetJsonDec(ci, "setoranKe");
                    if (ke == 0) ke = (int)GetJsonDec(ci, "SETORANKE");
                    var jth = GetJsonStr(ci, "tglJatuhTempo").Split('T')[0];
                    if (string.IsNullOrWhiteSpace(jth)) jth = GetJsonStr(ci, "TGLSETOR").Split('T')[0];
                    var tglByr = GetJsonStr(ci, "tglBayar").Split('T')[0];
                    if (string.IsNullOrWhiteSpace(tglByr)) tglByr = GetJsonStr(ci, "TGLBAYAR").Split('T')[0];

                    decimal tagihan = GetJsonDec(ci, "jmlTagihan");
                    if (tagihan == 0) tagihan = GetJsonDec(ci, "JMLBAYAR");
                    decimal pot = GetJsonDec(ci, "potongan");
                    if (pot == 0) pot = GetJsonDec(ci, "POTONGAN");
                    decimal denda = GetJsonDec(ci, "denda");
                    if (denda == 0) denda = GetJsonDec(ci, "DENDA");
                    decimal terbayar = GetJsonDec(ci, "jmlBayar");
                    if (terbayar == 0) terbayar = GetJsonDec(ci, "JMLTERBAYAR");
                    bool isPaid = GetJsonDec(ci, "TERBAYAR") == 1;
                    decimal kewajiban = tagihan + denda;
                    decimal maxCash = Math.Max(0m, kewajiban - pot);
                    decimal effPaid = isPaid ? maxCash : Math.Min(terbayar, maxCash);
                    decimal sisa = isPaid ? 0m : Math.Max(0m, kewajiban - effPaid - pot);

                    var status = GetJsonStr(ci, "status");
                    if (string.IsNullOrWhiteSpace(status))
                        status = isPaid || sisa <= 0m ? "Lunas" : effPaid > 0 ? "Sebagian" : "Belum Bayar";

                    var cara = GetJsonStr(ci, "caraBayar");
                    var subText = status == "Lunas" && !string.IsNullOrWhiteSpace(tglByr)
                        ? $"Lunas {tglByr}{(string.IsNullOrWhiteSpace(cara) ? "" : $" · {cara}")}"
                        : $"Jth Tempo: {(string.IsNullOrWhiteSpace(jth) ? "-" : jth)}";

                    bool hasPartial = status == "Sebagian" && effPaid > 0;
                    var paidInfo = hasPartial
                        ? $"Dibayar Rp {effPaid.ToString("N0", IdCulture)} · Sisa Rp {sisa.ToString("N0", IdCulture)}"
                        : string.Empty;

                    DetailInstallments.Add(new InstallmentScheduleItem(
                        SetoranKe: ke,
                        Title: $"Cicilan #{ke}",
                        SubText: subText,
                        AmountText: $"Rp {tagihan.ToString("N0", IdCulture)}",
                        PaidInfoText: paidInfo,
                        HasPaidInfo: hasPartial,
                        Status: status,
                        Tagihan: tagihan,
                        Terbayar: effPaid,
                        Sisa: sisa,
                        TglJatuhTempo: jth,
                        CanPay: status != "Lunas" && sisa > 0 && canPayPerm));
                }
                HasDetailInstallments = DetailInstallments.Count > 0;
                if (DetailInstallments.Any(x => x.CanPay))
                    DetailCanPay = true;
            }
        }
    }

    public async Task JumpToRefPurchaseAsync()
    {
        if (string.IsNullOrWhiteSpace(DetailRefNo)) return;
        await ApplyNavigationArgsAsync(new PurchasingNavigationArgs(NoTrans: DetailRefNo, ShowAllPeriod: true));
    }

    public async Task<string?> DownloadPurchasePdfAsync(string notrans)
    {
        var res = await _apiClient.DownloadBytesAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(notrans)}/pdf");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal membuat PDF pembelian."; return null; }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"pembelian_{notrans}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(path, res.Data);
        return path;
    }

    public async Task<bool> DeletePendingOrderAsync(string notrans)
    {
        var res = await _apiClient.DeleteAsync($"/api/purchasing/orders/{Uri.EscapeDataString(notrans)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus PO."; return false; }
        StatusMessage = $"PO {notrans} berhasil dihapus (USR_LOG).";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteGiroAsync(string noBg)
    {
        var res = await _apiClient.DeleteAsync($"/api/purchasing/giro/{Uri.EscapeDataString(noBg)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus giro."; return false; }
        StatusMessage = $"Bilyet Giro {noBg} berhasil dihapus (USR_LOG).";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> BulkReceiveSelectedOrdersAsync(string kodeGudang)
    {
        var poList = _selectedCache.Values.Where(r => r.CanReceivePo).Select(r => r.Nomor).ToList();
        if (poList.Count == 0) { ErrorMessage = "Tidak ada PO Menunggu di pilihan Anda."; return false; }
        var res = await _apiClient.PostAsync("/api/purchasing/orders/bulk-receive", new { notransList = poList, kodeGudang });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menerima PO massal."; return false; }
        StatusMessage = $"{poList.Count} PO diproses terima ke gudang {kodeGudang}.";
        ClearSelection();
        await LoadAsync();
        return true;
    }

    public async Task<bool> BulkDeleteSelectedPendingOrdersAsync()
    {
        var poList = _selectedCache.Values.Where(r => r.CanReceivePo).Select(r => r.Nomor).ToList();
        if (poList.Count == 0) { ErrorMessage = "Hanya PO Menunggu yang boleh dihapus."; return false; }
        int deleted = 0;
        foreach (var no in poList)
        {
            var r = await _apiClient.DeleteAsync($"/api/purchasing/orders/{Uri.EscapeDataString(no)}");
            if (r.Success) deleted++;
        }
        StatusMessage = $"{deleted} dari {poList.Count} PO Menunggu berhasil dihapus (USR_LOG).";
        ClearSelection();
        await LoadAsync();
        return true;
    }

    // Multi-Select
    public bool IsRowSelected(string no) => _selectedNos.Contains(no);
    public void SetRowSelected(PurchasingRowModel row, bool selected)
    {
        if (selected) { _selectedNos.Add(row.Nomor); _selectedCache[row.Nomor] = row; }
        else { _selectedNos.Remove(row.Nomor); _selectedCache.Remove(row.Nomor); }
        NotifySelection();
    }
    public void SetAllLoadedSelected(bool selected)
    {
        if (Rows is null) return;
        foreach (var r in Rows)
        {
            if (selected) { _selectedNos.Add(r.Nomor); _selectedCache[r.Nomor] = r; }
            else { _selectedNos.Remove(r.Nomor); _selectedCache.Remove(r.Nomor); }
        }
        NotifySelection();
    }
    public void ClearSelection()
    {
        _selectedNos.Clear();
        _selectedCache.Clear();
        NotifySelection();
    }
    private void NotifySelection()
    {
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionSummaryText));
    }

    public async Task<string?> ExportSelectedCsvAsync()
    {
        if (_selectedCache.Count == 0) return null;
        var sb = new System.Text.StringBuilder("Nomor,Tanggal,Pemasok/Ref,Info,Total/Saldo,Status\n");
        foreach (var r in _selectedCache.Values)
            sb.AppendLine($"\"{r.Nomor}\",\"{r.Tanggal}\",\"{r.Pihak}\",\"{r.Info}\",\"{r.TotalText}\",\"{r.StatusText}\"");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"pembelian_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
        return path;
    }

    private static string GetJsonStr(JsonElement obj, string prop) =>
        obj.TryGetProperty(prop, out var el) && el.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)
            ? (el.ValueKind == JsonValueKind.String ? el.GetString()?.Trim() ?? "" : el.ToString())
            : "";

    private static decimal GetJsonDec(JsonElement obj, string prop)
    {
        if (!obj.TryGetProperty(prop, out var el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return 0m;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d)) return d;
        return decimal.TryParse(el.ToString(), out var parsed) ? parsed : 0m;
    }

    public PurchasingRowModel? GetSelectedRow() => SelectedRow;

    private bool Matches(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(SearchQuery)) return true;
        var q = SearchQuery.Trim();
        return a.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> CreatePurchaseAsync(CreatePurchaseRequest req)
    {
        var ep = req.IsOrderOnly ? "/api/purchasing/orders" : "/api/purchasing/receipts";
        var res = await _apiClient.PostAsync(ep, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan pembelian."; return false; }
        StatusMessage = req.IsOrderOnly ? "Purchase Order berhasil dibuat." : "Pembelian berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> ReceiveOrderAsync(string notrans, string kodeGudang)
    {
        var res = await _apiClient.PostAsync($"/api/purchasing/orders/{Uri.EscapeDataString(notrans)}/receive?kodeGudang={Uri.EscapeDataString(kodeGudang)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menerima PO."; return false; }
        StatusMessage = $"PO {notrans} diterima ke gudang {kodeGudang}.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> ReceiveOrderWithBodyAsync(string notrans, ReceiveOrderRequest req)
    {
        var res = await _apiClient.ReceiveOrderWithBodyAsync(notrans, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menerima PO."; return false; }
        StatusMessage = $"PO {notrans} diterima ke gudang {req.KodeGudang ?? "GD01"}.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> PayPayableAsync(string notrans, InstallmentPayRequest req)
    {
        var res = await _apiClient.PostAsync($"/api/purchasing/payables/{Uri.EscapeDataString(notrans)}/pay", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membayar cicilan hutang."; return false; }
        StatusMessage = $"Cicilan hutang {notrans} berhasil dibayar.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> CreateReturnAsync(PurchaseReturnRequest req)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/returns", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membuat retur pembelian."; return false; }
        StatusMessage = "Retur pembelian berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> CreateGiroAsync(GiroRequest req)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/giro", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan bilyet giro."; return false; }
        StatusMessage = $"Bilyet Giro {req.NoBg} disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> UpdateGiroAsync(string noBg, decimal? jmlBg, DateTime? jatuhTempo, string? noRef, string? keterangan)
    {
        var res = await _apiClient.PutAsync($"/api/purchasing/giro/{Uri.EscapeDataString(noBg)}", new { jmlBg, jatuhTempo, noRef, keterangan });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal memperbarui bilyet giro."; return false; }
        StatusMessage = $"Bilyet Giro {noBg} berhasil diperbarui.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> SettleConsignmentAsync(string kodePemasok, decimal nominal, string kelompokKas, string? keterangan)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/consignments/settle", new { kodePemasok, nominal, kelompokKas, keterangan });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencatat settlement konsinyasi."; return false; }
        StatusMessage = $"Settlement konsinyasi {kodePemasok} (Rp {nominal:N0}) tercatat.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<bool> ReceiveConsignmentAsync(string kodePemasok, string kodeGudang, string kodeBarang, decimal qty, decimal hargaBeli, decimal? hargaJual, string? keterangan)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/consignments/receive", new
        {
            kodePemasok,
            kodeGudang,
            keterangan,
            updateHarga = true,
            items = new[] { new { kodeBarang, qty, hargaBeli, hargaJual } }
        });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencatat penerimaan konsinyasi."; return false; }
        StatusMessage = $"Penerimaan konsinyasi {kodeBarang} ({qty:0.##}) dari {kodePemasok} berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> ReturnConsignmentAsync(string kodePemasok, string kodeGudang, string kodeBarang, decimal qty, string? keterangan)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/consignments/return", new
        {
            kodePemasok,
            kodeGudang,
            keterangan,
            items = new[] { new { kodeBarang, qty } }
        });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencatat retur/ambil konsinyasi."; return false; }
        StatusMessage = $"Retur/ambil konsinyasi {kodeBarang} ({qty:0.##}) ke {kodePemasok} berhasil disimpan.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }

    public async Task<string?> DownloadConsignmentPdfAsync()
    {
        var qs = new List<string>
        {
            $"from={FromDate:yyyy-MM-dd}",
            $"to={ToDate:yyyy-MM-dd}"
        };
        if (!string.IsNullOrWhiteSpace(SelectedSupplierOption?.Kode))
            qs.Add($"divisi={Uri.EscapeDataString(SelectedSupplierOption.Kode.Trim())}");
        if (!string.IsNullOrWhiteSpace(SearchQuery))
            qs.Add($"q={Uri.EscapeDataString(SearchQuery.Trim())}");

        var res = await _apiClient.DownloadBytesAsync($"/api/reports/pdf/consignment-sales?{string.Join("&", qs)}");
        if (!res.Success || res.Data is null || res.Data.Length == 0)
        {
            ErrorMessage = res.Error ?? "Gagal mengunduh PDF laporan konsinyasi.";
            return null;
        }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"konsinyasi_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(path, res.Data);
        return path;
    }
}

public sealed record PurchaseReturnableItem(string KodeBarang, string NamaBarang, string Satuan, decimal MaxQty, decimal HargaBeli);
