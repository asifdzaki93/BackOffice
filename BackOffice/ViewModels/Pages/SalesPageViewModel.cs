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

public sealed record SalesRowModel(
    string Notrans,
    string Tanggal,
    string Pelanggan,
    string CaraBayar,
    string TotalText,
    string SaldoText,
    bool CanPay,
    DataRowItem Raw);

public sealed record DetailLineItem(string Nama, string QtyHarga, string Subtotal);

public sealed record InstallmentScheduleItem(
    int SetoranKe,
    string Title,
    string SubText,
    string AmountText,
    string PaidInfoText,
    bool HasPaidInfo,
    string Status,
    decimal Tagihan,
    decimal Terbayar,
    decimal Sisa,
    string TglJatuhTempo,
    bool CanPay);

public sealed record SaleReturnableItem(string KodeBarang, string NamaBarang, string Satuan, decimal MaxQty, decimal HargaJual);

public partial class SalesPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-6);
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
    private FilterOption? _selectedCustomerOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedCashierOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPaymentOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedPayStatusOption;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasActiveFilters))]
    private FilterOption? _selectedReceivableStatusOption;

    public IReadOnlyList<FilterOption> PeriodOptions { get; } =
    [
        new("7d", "7 Hari"),
        new("today", "Hari Ini"),
        new("30d", "30 Hari"),
        new("year", "Tahun Ini"),
        new("all", "Semua Periode")
    ];
    public ObservableCollection<FilterOption> Customers { get; } = [new("", "Semua Pelanggan")];
    public ObservableCollection<FilterOption> Cashiers { get; } = [new("", "Semua Kasir")];
    public IReadOnlyList<FilterOption> PaymentOptions { get; } =
    [
        new("all", "Semua Metode"),
        new("tunai", "Tunai"),
        new("nontunai", "Non-Tunai"),
        new("kartu", "Kartu / EDC"),
        new("voucher", "Voucher"),
        new("poin", "Poin Tukar"),
        new("kredit", "Kredit")
    ];
    public IReadOnlyList<FilterOption> PayStatusOptions { get; } =
    [
        new("all", "Semua Status"),
        new("lunas", "Lunas"),
        new("piutang", "Piutang")
    ];
    public IReadOnlyList<FilterOption> ReceivableStatusOptions { get; } =
    [
        new("unpaid", "Belum Terbayar"),
        new("paid", "Sudah Terbayar"),
        new("all", "Semua Data")
    ];

    public bool IsCustomDateEnabled => (SelectedPeriodOption?.Kode ?? "7d") != "all";
    public bool HasActiveFilters =>
        !string.IsNullOrEmpty(SelectedCustomerOption?.Kode) ||
        !string.IsNullOrEmpty(SelectedCashierOption?.Kode) ||
        (SelectedPaymentOption?.Kode ?? "all") != "all" ||
        (SelectedPayStatusOption?.Kode ?? "all") != "all" ||
        (SelectedPeriodOption?.Kode ?? "7d") != "7d" ||
        !string.IsNullOrWhiteSpace(SearchQuery);

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _subtitleText = "Daftar struk, retur & piutang pelanggan";
    [ObservableProperty] private string _userLabel = "Admin";

    // 4 KPI Cards
    [ObservableProperty] private string _kpiTotalText = "Rp 0";
    [ObservableProperty] private string _kpiTotalSub = "0 transaksi";
    [ObservableProperty] private string _kpiTunaiText = "Rp 0";
    [ObservableProperty] private string _kpiTunaiSub = "0 transaksi";
    [ObservableProperty] private string _kpiNonTunaiText = "Rp 0";
    [ObservableProperty] private string _kpiNonTunaiSub = "0 transaksi";
    [ObservableProperty] private string _kpiPiutangText = "Rp 0";
    [ObservableProperty] private string _kpiPiutangSub = "0 tagihan";

    // Panel Detail Transaksi
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private string _detailNotrans = string.Empty;
    [ObservableProperty] private string _detailTanggal = string.Empty;
    [ObservableProperty] private string _detailKasir = string.Empty;
    [ObservableProperty] private string _detailPelanggan = string.Empty;
    [ObservableProperty] private string _detailMetode = string.Empty;
    [ObservableProperty] private string _detailRefNo = string.Empty;
    [ObservableProperty] private bool _hasDetailRefNo;
    [ObservableProperty] private string _detailExtraInfo = string.Empty;
    [ObservableProperty] private bool _hasDetailExtraInfo;
    [ObservableProperty] private string _detailSubtotal = "Rp 0";
    [ObservableProperty] private string _detailDiskon = "Rp 0";
    [ObservableProperty] private string _detailBiayaLain = "Rp 0";
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private string _detailDibayarLabel = "Dibayar";
    [ObservableProperty] private string _detailDibayar = "Rp 0";
    [ObservableProperty] private bool _showDetailKembalian = true;
    [ObservableProperty] private string _detailKembali = "Rp 0";
    [ObservableProperty] private string _detailStatus = "Selesai";
    [ObservableProperty] private bool _detailCanPay;
    [ObservableProperty] private bool _detailCanReturn;
    [ObservableProperty] private bool _detailAlreadyFullyReturned;
    [ObservableProperty] private bool _hasDetailInstallments;

    // Rincian Kredit & Biaya Admin
    [ObservableProperty] private bool _hasCreditBreakdown;
    [ObservableProperty] private bool _hasPiutangLalu;
    [ObservableProperty] private string _detailPiutangLalu = "Rp 0";
    [ObservableProperty] private string _detailKreditPokok = "Rp 0";
    [ObservableProperty] private bool _hasJenisJatuhTempo;
    [ObservableProperty] private string _detailJenisJatuhTempo = string.Empty;
    [ObservableProperty] private bool _hasJatuhTempoInduk;
    [ObservableProperty] private string _detailJatuhTempoInduk = string.Empty;
    [ObservableProperty] private bool _hasBiayaAdminKredit;
    [ObservableProperty] private string _detailBiayaAdminKredit = string.Empty;
    [ObservableProperty] private string _detailTotalKredit = "Rp 0";
    [ObservableProperty] private bool _hasPotonganCicilan;
    [ObservableProperty] private string _detailPotonganCicilan = "Rp 0";
    [ObservableProperty] private bool _hasDendaCicilan;
    [ObservableProperty] private string _detailDendaCicilan = "Rp 0";
    [ObservableProperty] private string _detailSudahDibayarKredit = "Rp 0";
    [ObservableProperty] private string _detailSisaPiutang = "Rp 0";
    public decimal DetailSisaPiutangValue { get; private set; }
    public int DetailJmlCicilan { get; private set; }
    public List<string> PaymentMethodOptions { get; } = ["Tunai", "Transfer", "QRIS", "Kartu", "Giro"];

    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending = true;
    [ObservableProperty] private SalesRowModel? _selectedRow;

    [ObservableProperty]
    private IncrementalLoadingCollection<SalesRowModel>? _rows;
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];
    public ObservableCollection<InstallmentScheduleItem> DetailInstallments { get; } = [];
    public List<SaleReturnableItem> CurrentReturnableItems { get; } = [];

    // Multi-Select State
    private readonly HashSet<string> _selectedNos = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, SalesRowModel> _selectedCache = new(StringComparer.OrdinalIgnoreCase);
    private string _lastFilterSignature = string.Empty;
    public int SelectedCount => _selectedNos.Count;
    public bool HasSelection => _selectedNos.Count > 0;
    public string SelectionSummaryText => $"{_selectedNos.Count:N0} transaksi dipilih";

    private bool _isUpdatingFilters;
    private bool _lookupsLoaded;
    private string? _pendingSelectNoTrans;
    private SalesNavigationArgs? _pendingNavArgs;

    public bool CanSalesHistory => _sessionService.HasMenuAccess("MN0052");
    public bool CanSalesReturns => _sessionService.HasMenuAccess("MN0095");
    public bool CanReceivables => _sessionService.HasAnyMenuAccess("MN0054", "MN0013");
    public bool IsSalesHistoryTab => SelectedTabIndex is 0 or 1;
    public bool IsSalesReturnsTab => SelectedTabIndex == 1;
    public bool IsHistoryFilterTab => SelectedTabIndex == 0;
    public bool IsReceivablesTab => SelectedTabIndex == 2;
    public bool CanReturnMenu => _sessionService.HasMenuAccess("MN0014");

    public SalesPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";

        _isUpdatingFilters = true;
        SelectedPeriodOption = PeriodOptions[0];
        SelectedCustomerOption = Customers[0];
        SelectedCashierOption = Cashiers[0];
        SelectedPaymentOption = PaymentOptions[0];
        SelectedPayStatusOption = PayStatusOptions[0];
        SelectedReceivableStatusOption = ReceivableStatusOptions[0];
        _isUpdatingFilters = false;
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is SalesNavigationArgs args)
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

    private async Task ApplyNavigationArgsAsync(SalesNavigationArgs args)
    {
        await EnsureLookupsLoadedAsync();
        _isUpdatingFilters = true;
        try
        {
            SelectedTabIndex = 0;
            if (args.ShowAllPeriod)
                SelectedPeriodOption = PeriodOptions.FirstOrDefault(p => p.Kode == "all") ?? PeriodOptions[^1];

            if (!string.IsNullOrWhiteSpace(args.CustomerCode))
            {
                var c = Customers.FirstOrDefault(x => string.Equals(x.Kode, args.CustomerCode.Trim(), StringComparison.OrdinalIgnoreCase));
                SelectedCustomerOption = c ?? Customers[0];
            }
            if (!string.IsNullOrWhiteSpace(args.CashierCode))
            {
                var e = Cashiers.FirstOrDefault(x => string.Equals(x.Kode, args.CashierCode.Trim(), StringComparison.OrdinalIgnoreCase));
                SelectedCashierOption = e ?? Cashiers[0];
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
            OnPropertyChanged(nameof(SelectedCustomerOption));
            OnPropertyChanged(nameof(SelectedCashierOption));
            OnPropertyChanged(nameof(IsCustomDateEnabled));
            OnPropertyChanged(nameof(HasActiveFilters));
        }
        finally { _isUpdatingFilters = false; }
        await LoadAsync();
    }

    private async Task EnsureLookupsLoadedAsync()
    {
        if (_lookupsLoaded) return;
        var custTask = _apiClient.GetCustomersAsync();
        var empTask = _apiClient.GetEmployeesAsync();
        await Task.WhenAll(custTask, empTask);

        _isUpdatingFilters = true;
        try
        {
            if (custTask.Result.Success && custTask.Result.Data is not null)
            {
                var prev = SelectedCustomerOption?.Kode ?? "";
                Customers.Clear();
                Customers.Add(new("", "Semua Pelanggan"));
                foreach (var c in custTask.Result.Data)
                    if (!string.IsNullOrEmpty(c.KodePelanggan))
                        Customers.Add(new(c.KodePelanggan, string.IsNullOrEmpty(c.NamaPelanggan) ? c.KodePelanggan : c.NamaPelanggan));
                SelectedCustomerOption = Customers.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? Customers[0];
            }
            if (empTask.Result.Success && empTask.Result.Data is not null)
            {
                var prev = SelectedCashierOption?.Kode ?? "";
                Cashiers.Clear();
                Cashiers.Add(new("", "Semua Kasir"));
                foreach (var e in empTask.Result.Data)
                    if (!string.IsNullOrEmpty(e.KodeKaryawan))
                        Cashiers.Add(new(e.KodeKaryawan, string.IsNullOrEmpty(e.NamaKaryawan) ? e.KodeKaryawan : e.NamaKaryawan));
                SelectedCashierOption = Cashiers.FirstOrDefault(x => string.Equals(x.Kode, prev, StringComparison.OrdinalIgnoreCase)) ?? Cashiers[0];
            }
            _lookupsLoaded = true;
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

    partial void OnSelectedCustomerOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedCashierOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedPaymentOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedPayStatusOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }
    partial void OnSelectedReceivableStatusOptionChanged(FilterOption? value) { if (!_isUpdatingFilters && value is not null) _ = LoadAsync(); }

    [RelayCommand]
    private async Task ResetFiltersAsync()
    {
        _isUpdatingFilters = true;
        try
        {
            SearchQuery = string.Empty;
            SelectedPeriodOption = PeriodOptions[0];
            FromDate = DateTimeOffset.Now.AddDays(-6);
            ToDate = DateTimeOffset.Now;
            SelectedCustomerOption = Customers[0];
            SelectedCashierOption = Cashiers[0];
            SelectedPaymentOption = PaymentOptions[0];
            SelectedPayStatusOption = PayStatusOptions[0];
            SelectedReceivableStatusOption = ReceivableStatusOptions[0];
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
        OnPropertyChanged(nameof(IsSalesHistoryTab));
        OnPropertyChanged(nameof(IsSalesReturnsTab));
        OnPropertyChanged(nameof(IsHistoryFilterTab));
        OnPropertyChanged(nameof(IsReceivablesTab));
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
            SortDescending = columnKey is "col2" or "col5" or "col6";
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
            await EnsureLookupsLoadedAsync();
            var sig = $"{SelectedTabIndex}|{SelectedPeriodOption?.Kode}|{FromDate:yyyy-MM-dd}|{ToDate:yyyy-MM-dd}|{SelectedCustomerOption?.Kode}|{SelectedCashierOption?.Kode}|{SelectedPaymentOption?.Kode}|{SelectedPayStatusOption?.Kode}|{SelectedReceivableStatusOption?.Kode}|{SearchQuery?.Trim()}";
            if (!string.Equals(_lastFilterSignature, sig, StringComparison.OrdinalIgnoreCase))
            {
                _lastFilterSignature = sig;
                ClearSelection();
            }

            switch (SelectedTabIndex)
            {
                case 0: await LoadSalesAsync(); break;
                case 1: await LoadReturnsAsync(); break;
                case 2: await LoadReceivablesAsync(); break;
            }
        }
        finally { IsBusy = false; }
    }

    private async Task LoadSalesAsync()
    {
        bool isAll = (SelectedPeriodOption?.Kode ?? "7d") == "all";
        var from = isAll ? "2000-01-01" : FromDate.ToString("yyyy-MM-dd");
        var to = isAll ? DateTime.Today.ToString("yyyy-MM-dd") : ToDate.ToString("yyyy-MM-dd");
        var qParam = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"&q={Uri.EscapeDataString(SearchQuery.Trim())}";
        var custParam = string.IsNullOrWhiteSpace(SelectedCustomerOption?.Kode) ? "" : $"&customer={Uri.EscapeDataString(SelectedCustomerOption.Kode.Trim())}";
        var cashParam = string.IsNullOrWhiteSpace(SelectedCashierOption?.Kode) ? "" : $"&cashier={Uri.EscapeDataString(SelectedCashierOption.Kode.Trim())}";
        var payKode = SelectedPaymentOption?.Kode ?? "all";
        var payParam = payKode == "all" ? "" : $"&payment={Uri.EscapeDataString(payKode)}";
        var paySt = SelectedPayStatusOption?.Kode ?? "all";
        var payStParam = paySt == "all" ? "" : $"&paymentStatus={Uri.EscapeDataString(paySt)}";
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";

        var collection = new IncrementalLoadingCollection<SalesRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/pos/sales?from={from}&to={to}&page={page}&limit={limit}{qParam}{custParam}{cashParam}{payParam}{payStParam}{sortParam}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat riwayat penjualan.";
                return ([], false);
            }

            if (page == 1 && res.Meta is not null)
            {
                KpiTotalText = $"Rp {res.Meta.TotalPenjualan.ToString("N0", IdCulture)}";
                KpiTotalSub = $"{res.Meta.Total:N0} transaksi";
                KpiTunaiText = $"Rp {res.Meta.TotalTunai.ToString("N0", IdCulture)}";
                KpiTunaiSub = $"{res.Meta.CountTunai:N0} transaksi";
                KpiNonTunaiText = $"Rp {res.Meta.TotalNonTunai.ToString("N0", IdCulture)}";
                KpiNonTunaiSub = $"{res.Meta.CountNonTunai:N0} transaksi";
                KpiPiutangText = $"Rp {res.Meta.TotalKredit.ToString("N0", IdCulture)}";
                KpiPiutangSub = $"{res.Meta.CountKredit:N0} transaksi";
                SubtitleText = $"Total {res.Meta.Total:N0} transaksi ({(isAll ? "Semua Periode" : $"{from} s/d {to}")})";
            }

            var list = new List<SalesRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var notrans = r.GetString("NOTRANS");
                var pelanggan = r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"));
                var cara = r.GetCaraBayar();
                var tot = r.GetTotalJual();
                var sisa = r.GetDecimal("SISA_KREDIT");
                var jam = r.GetString("JAM_TRANS", "");
                var tgl = r.GetString("TGL_TRANS").Split('T')[0];
                var waktu = string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam[..Math.Min(5, jam.Length)]}";

                list.Add(new SalesRowModel(
                    notrans, waktu, pelanggan, cara,
                    $"Rp {tot.ToString("N0", IdCulture)}",
                    sisa > 0 ? $"Rp {sisa.ToString("N0", IdCulture)}" : "-",
                    false, r));
            }

            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;

        if (!string.IsNullOrWhiteSpace(_pendingSelectNoTrans))
        {
            var target = _pendingSelectNoTrans;
            _pendingSelectNoTrans = null;
            var match = collection.FirstOrDefault(r => string.Equals(r.Notrans, target, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                SelectedRow = match;
                await OpenDetailAsync(match);
            }
        }
    }

    private async Task LoadReturnsAsync()
    {
        bool isAll = (SelectedPeriodOption?.Kode ?? "7d") == "all";
        var from = isAll ? "2000-01-01" : FromDate.ToString("yyyy-MM-dd");
        var to = isAll ? DateTime.Today.ToString("yyyy-MM-dd") : ToDate.ToString("yyyy-MM-dd");
        var res = await _apiClient.GetRowsAsync($"/api/reports/returns/sales?from={from}&to={to}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat retur penjualan."; return; }

        var list = new List<SalesRowModel>();
        decimal sumRetur = 0m;
        foreach (var r in res.Data)
        {
            var notrans = r.GetString("NOTRANS");
            var refNo = r.GetString("NOREF");
            if (!MatchesQuery(notrans, refNo)) continue;
            var tot = r.GetTotalJual();
            sumRetur += tot;
            list.Add(new SalesRowModel(notrans, r.GetString("TGL_TRANS").Split('T')[0], $"Ref: {refNo}", "Retur", $"Rp {tot.ToString("N0", IdCulture)}", "-", false, r));
        }
        list = SortSalesRows(list);
        Rows = new IncrementalLoadingCollection<SalesRowModel>((_, _) => Task.FromResult<(IReadOnlyList<SalesRowModel>, bool)>((list, false)), 200);
        await Rows.LoadMoreItemsAsync(200);
        KpiTotalText = $"Rp {sumRetur.ToString("N0", IdCulture)}";
        KpiTotalSub = $"{list.Count} retur";
        SubtitleText = $"Menampilkan {Rows.Count} retur penjualan";
    }

    private async Task LoadReceivablesAsync()
    {
        var cust = SelectedCustomerOption?.Kode;
        var st = SelectedReceivableStatusOption?.Kode ?? "unpaid";
        var qs = new List<string> { $"status={Uri.EscapeDataString(st)}" };
        if (!string.IsNullOrWhiteSpace(cust)) qs.Add($"customer={Uri.EscapeDataString(cust.Trim())}");
        var res = await _apiClient.GetRowsAsync($"/api/pos/receivables?{string.Join("&", qs)}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data piutang."; return; }

        decimal totalSaldo = 0;
        var list = new List<SalesRowModel>();
        foreach (var r in res.Data)
        {
            var notrans = r.GetString("NOTRANS");
            var pelanggan = r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"));
            if (!MatchesQuery(notrans, pelanggan)) continue;

            var saldo = r.GetDecimal("JML_SALDO");
            var piutang = r.GetDecimal("JML_PIUTANG");
            totalSaldo += saldo;
            list.Add(new SalesRowModel(
                notrans,
                r.GetString("TGL_TRANS").Split('T')[0],
                pelanggan,
                "Kredit",
                $"Rp {piutang.ToString("N0", IdCulture)}",
                $"Rp {saldo.ToString("N0", IdCulture)}",
                saldo > 0 && _sessionService.HasMenuAccess("MN0013"),
                r));
        }

        list = SortSalesRows(list);
        var collection = new IncrementalLoadingCollection<SalesRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<SalesRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
        KpiPiutangText = $"Rp {totalSaldo.ToString("N0", IdCulture)}";
        KpiPiutangSub = $"{list.Count:N0} tagihan";
        SubtitleText = $"Menampilkan bertahap ({list.Count:N0} piutang pelanggan)";
    }

    private List<SalesRowModel> SortSalesRows(List<SalesRowModel> list)
    {
        Func<SalesRowModel, string?> selector = SortColumn switch
        {
            "col1" => r => r.Notrans,
            "col2" => r => r.Tanggal,
            "col3" => r => r.Pelanggan,
            "col4" => r => r.CaraBayar,
            "col5" => r => r.TotalText,
            "col6" => r => r.SaldoText,
            _ => r => r.Tanggal
        };
        return NaturalSortHelper.Sort(list, selector, SortDescending);
    }

    private int _detailLoadVersion;

    public async Task OpenDetailAsync(SalesRowModel row)
    {
        if (ErrorKind == ApiErrorKind.None) ErrorMessage = null;
        int loadVer = ++_detailLoadVersion;
        SelectedRow = row;
        DetailNotrans = row.Notrans;
        DetailTanggal = row.Tanggal;
        DetailKasir = row.Raw.GetString("NAMA_KARYAWAN", "Kasir");
        DetailPelanggan = row.Pelanggan;
        DetailMetode = row.CaraBayar;
        DetailRefNo = row.Raw.GetString("NOREF", "");
        HasDetailRefNo = !string.IsNullOrWhiteSpace(DetailRefNo);
        DetailExtraInfo = string.Empty;
        HasDetailExtraInfo = false;
        DetailTotal = row.TotalText;
        DetailSubtotal = row.TotalText;
        DetailDiskon = "Rp 0";
        DetailBiayaLain = "Rp 0";
        DetailDibayarLabel = "Dibayar";
        DetailDibayar = row.TotalText;
        ShowDetailKembalian = true;
        DetailKembali = "Rp 0";
        DetailStatus = row.CanPay ? "Piutang" : row.CaraBayar == "Retur" ? "Retur" : "Selesai";
        DetailCanPay = row.CanPay;
        DetailCanReturn = false;
        DetailAlreadyFullyReturned = false;
        HasCreditBreakdown = false;
        HasPiutangLalu = false;
        HasJenisJatuhTempo = false;
        HasJatuhTempoInduk = false;
        HasBiayaAdminKredit = false;
        HasPotonganCicilan = false;
        HasDendaCicilan = false;
        DetailSisaPiutangValue = 0m;
        DetailJmlCicilan = 0;
        DetailItems.Clear();
        DetailInstallments.Clear();
        HasDetailInstallments = false;
        CurrentReturnableItems.Clear();
        IsDetailOpen = true;

        var res = await _apiClient.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(row.Notrans)}");
        if (loadVer != _detailLoadVersion || !res.Success || res.Data is null) return;

        DetailItems.Clear();
        DetailInstallments.Clear();
        CurrentReturnableItems.Clear();

        bool canPayPerm = _sessionService.HasMenuAccess("MN0013");
        bool isCreditSale = false;

        decimal hdrTotal = 0m, hdrPotNota = 0m, hdrDiskonPct = 0m, hdrBiayaLain = 0m, hdrAdminKartu = 0m, hdrAdminKredit = 0m;
        decimal hdrDpPaid = 0m, hdrNilaiTunai = 0m, hdrSubtotalApi = 0m, hdrDiskonNominalApi = 0m, hdrTotalDibayarAllApi = 0m;
        decimal hdrSudahDibayarCicilan = 0m;
        bool hasHdr = false;

        if (res.Data.Fields.TryGetValue("header", out var hdrEl) && hdrEl.ValueKind == JsonValueKind.Object)
        {
            hasHdr = true;
            var kasir = GetJsonStr(hdrEl, "NAMA_KARYAWAN");
            if (!string.IsNullOrWhiteSpace(kasir)) DetailKasir = kasir;
            var jam = GetJsonStr(hdrEl, "JAM_TRANS");
            var tgl = GetJsonStr(hdrEl, "TGL_TRANS").Split('T')[0];
            DetailTanggal = string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam}";
            var cb = GetJsonStr(hdrEl, "CARA_BAYAR");
            if (!string.IsNullOrWhiteSpace(cb)) DetailMetode = cb;
            var nr = GetJsonStr(hdrEl, "NOREF");
            if (!string.IsNullOrWhiteSpace(nr)) { DetailRefNo = nr; HasDetailRefNo = true; DetailCanReturn = false; }

            var extras = new List<string>();
            decimal vch = GetJsonDec(hdrEl, "NILAI_VOUCHER");
            if (vch > 0) extras.Add($"Voucher {GetJsonStr(hdrEl, "KODE_VOUCHER")}: -Rp {vch.ToString("N0", IdCulture)}");
            decimal poin = GetJsonDec(hdrEl, "NILAI_POIN");
            if (poin > 0) extras.Add($"Poin {GetJsonDec(hdrEl, "POIN_TUKAR"):N0}: -Rp {poin.ToString("N0", IdCulture)}");
            decimal kartu = GetJsonDec(hdrEl, "NILAI_KARTU");
            if (kartu > 0) extras.Add($"Kartu {GetJsonStr(hdrEl, "JNS_KARTU")} {GetJsonStr(hdrEl, "KODE_BANK")}: Rp {kartu.ToString("N0", IdCulture)}");
            if (extras.Count > 0) { DetailExtraInfo = string.Join(" · ", extras); HasDetailExtraInfo = true; }

            hdrTotal = GetJsonDec(hdrEl, "TOTAL_TRANS");
            hdrDiskonPct = GetJsonDec(hdrEl, "DISKON");
            hdrPotNota = GetJsonDec(hdrEl, "POTONGAN");
            hdrBiayaLain = GetJsonDec(hdrEl, "BIAYA_LAIN");
            hdrAdminKartu = GetJsonDec(hdrEl, "ADMIN_KARTU_NILAI");
            hdrAdminKredit = GetJsonDec(hdrEl, "biayaAdminNilai");
            if (hdrAdminKredit == 0) hdrAdminKredit = GetJsonDec(hdrEl, "BIAYA_ADMIN");
            hdrNilaiTunai = GetJsonDec(hdrEl, "JML_BAYAR");
            hdrDpPaid = GetJsonDec(hdrEl, "DIBAYAR") + kartu + vch + poin;
            hdrSubtotalApi = GetJsonDec(hdrEl, "subtotalItems");
            hdrDiskonNominalApi = GetJsonDec(hdrEl, "diskonNominal");
            hdrTotalDibayarAllApi = GetJsonDec(hdrEl, "totalDibayarAll");

            // Rincian Kredit & Biaya Admin
            decimal totalKredit = GetJsonDec(hdrEl, "totalKredit");
            if (totalKredit == 0) totalKredit = GetJsonDec(hdrEl, "TOTAL_KREDIT");
            decimal piutangLalu = GetJsonDec(hdrEl, "piutangLalu");
            decimal kreditPokok = GetJsonDec(hdrEl, "kreditPokok");
            decimal adminPersen = GetJsonDec(hdrEl, "biayaAdminPersen");
            if (adminPersen == 0) adminPersen = GetJsonDec(hdrEl, "BIAYA_ADMIN_PERSEN");
            decimal adminNilai = hdrAdminKredit;
            decimal potCicilan = GetJsonDec(hdrEl, "totalPotonganCicilan");
            decimal dendaCicilan = GetJsonDec(hdrEl, "totalDendaCicilan");
            hdrSudahDibayarCicilan = GetJsonDec(hdrEl, "sudahDibayar");
            decimal sisaPiutang = GetJsonDec(hdrEl, "sisaPiutang");
            string jnsJth = GetJsonStr(hdrEl, "jenisJatuhTempo");
            if (string.IsNullOrWhiteSpace(jnsJth)) jnsJth = GetJsonStr(hdrEl, "JNS_CICILAN");
            string tglJth = GetJsonStr(hdrEl, "tglJatuhTempo").Split('T')[0];
            if (string.IsNullOrWhiteSpace(tglJth)) tglJth = GetJsonStr(hdrEl, "TGL_JTH_TEMPO").Split('T')[0];
            DetailJmlCicilan = (int)GetJsonDec(hdrEl, "jmlCicilan");
            if (DetailJmlCicilan == 0) DetailJmlCicilan = (int)GetJsonDec(hdrEl, "JML_CICILAN");

            isCreditSale = cb.Equals("Kredit", StringComparison.OrdinalIgnoreCase) || totalKredit > 0 || DetailJmlCicilan > 0;
            if (isCreditSale)
            {
                if (kreditPokok <= 0 && totalKredit > 0) kreditPokok = Math.Max(0, totalKredit - adminNilai);
                HasCreditBreakdown = true;
                HasPiutangLalu = piutangLalu > 0;
                DetailPiutangLalu = $"Rp {piutangLalu.ToString("N0", IdCulture)}";
                DetailKreditPokok = $"Rp {kreditPokok.ToString("N0", IdCulture)}";
                HasJenisJatuhTempo = !string.IsNullOrWhiteSpace(jnsJth);
                DetailJenisJatuhTempo = jnsJth;
                HasJatuhTempoInduk = !string.IsNullOrWhiteSpace(tglJth);
                DetailJatuhTempoInduk = tglJth;
                HasBiayaAdminKredit = adminPersen > 0 || adminNilai > 0;
                DetailBiayaAdminKredit = adminPersen > 0
                    ? $"{adminPersen:0.##}% · Rp {adminNilai.ToString("N0", IdCulture)}"
                    : $"Rp {adminNilai.ToString("N0", IdCulture)}";
                decimal maxAllowedPaid = Math.Max(0m, totalKredit + dendaCicilan - potCicilan - sisaPiutang);
                decimal effSudahDibayar = Math.Min(hdrSudahDibayarCicilan, maxAllowedPaid);
                DetailTotalKredit = $"Rp {totalKredit.ToString("N0", IdCulture)}";
                HasPotonganCicilan = potCicilan > 0;
                DetailPotonganCicilan = $"-Rp {potCicilan.ToString("N0", IdCulture)}";
                HasDendaCicilan = dendaCicilan > 0;
                DetailDendaCicilan = $"+Rp {dendaCicilan.ToString("N0", IdCulture)}";
                DetailSudahDibayarKredit = $"Rp {effSudahDibayar.ToString("N0", IdCulture)}";
                DetailSisaPiutang = $"Rp {sisaPiutang.ToString("N0", IdCulture)}";
                DetailSisaPiutangValue = sisaPiutang;
                DetailStatus = sisaPiutang > 0 ? "Piutang" : "Lunas";
                DetailCanPay = sisaPiutang > 0 && canPayPerm;
            }
        }

        decimal itemsSubtotalSum = 0m;
        if ((res.Data.Fields.TryGetValue("details", out var listEl) || res.Data.Fields.TryGetValue("items", out listEl)) && listEl.ValueKind == JsonValueKind.Array)
        {
            foreach (var it in listEl.EnumerateArray())
            {
                var kd = GetJsonStr(it, "KODE_BARANG");
                var nm = GetJsonStr(it, "NAMA_BARANG");
                var sat = GetJsonStr(it, "SATUAN_JUAL");
                if (string.IsNullOrWhiteSpace(sat)) sat = GetJsonStr(it, "SATUAN");
                decimal qty = GetJsonDec(it, "QTY");
                if (qty == 0) qty = GetJsonDec(it, "QTY_JUAL");
                decimal ret = GetJsonDec(it, "JML_RETUR");
                decimal hrg = GetJsonDec(it, "HRG_JUAL");
                decimal sub = GetJsonDec(it, "SUBTOTAL");
                if (sub == 0) sub = qty * hrg;
                itemsSubtotalSum += sub;
                var retNote = ret > 0 ? $" (Retur {ret:N0})" : "";
                DetailItems.Add(new DetailLineItem(string.IsNullOrWhiteSpace(nm) ? "-" : nm, $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}{retNote}", $"Rp {sub.ToString("N0", IdCulture)}"));
                if (qty - ret > 0 && !string.IsNullOrWhiteSpace(kd))
                    CurrentReturnableItems.Add(new SaleReturnableItem(kd, nm, sat, qty - ret, hrg));
            }
        }

        if (hasHdr)
        {
            decimal subtotal = hdrSubtotalApi > 0 ? hdrSubtotalApi
                : itemsSubtotalSum > 0 ? itemsSubtotalSum
                : Math.Max(0m, hdrTotal + hdrPotNota - hdrBiayaLain - hdrAdminKartu - hdrAdminKredit);
            decimal diskonNom = hdrDiskonNominalApi > 0 ? hdrDiskonNominalApi
                : (hdrDiskonPct > 0 ? Math.Round(subtotal * (hdrDiskonPct / 100m), 2, MidpointRounding.AwayFromZero) : 0m) + hdrPotNota;
            decimal dibayarAll = hdrTotalDibayarAllApi > 0 ? hdrTotalDibayarAllApi
                : (hdrDpPaid > 0 ? hdrDpPaid : hdrNilaiTunai);
            decimal kembali = isCreditSale ? 0m : Math.Max(0m, dibayarAll - hdrTotal);

            DetailSubtotal = $"Rp {subtotal.ToString("N0", IdCulture)}";
            DetailDiskon = diskonNom > 0 ? $"-Rp {diskonNom.ToString("N0", IdCulture)}" : "Rp 0";
            DetailBiayaLain = $"Rp {(hdrBiayaLain + hdrAdminKartu + hdrAdminKredit).ToString("N0", IdCulture)}";
            DetailTotal = $"Rp {hdrTotal.ToString("N0", IdCulture)}";
            DetailDibayarLabel = isCreditSale ? "Uang Muka (DP)" : "Dibayar";
            DetailDibayar = isCreditSale ? $"Rp {hdrDpPaid.ToString("N0", IdCulture)}" : $"Rp {dibayarAll.ToString("N0", IdCulture)}";
            ShowDetailKembalian = !isCreditSale;
            DetailKembali = $"Rp {kembali.ToString("N0", IdCulture)}";
        }
        DetailCanReturn = SelectedTabIndex == 0 && !HasDetailRefNo && CanReturnMenu && CurrentReturnableItems.Count > 0;
        DetailAlreadyFullyReturned = SelectedTabIndex == 0 && !HasDetailRefNo && DetailItems.Count > 0 && CurrentReturnableItems.Count == 0;

        if (res.Data.Fields.TryGetValue("installments", out var instEl) && instEl.ValueKind == JsonValueKind.Array)
        {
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
                    ? $"Masuk Rp {effPaid.ToString("N0", IdCulture)} · Sisa Rp {sisa.ToString("N0", IdCulture)}"
                    : string.Empty;

                bool termCanPay = status != "Lunas" && sisa > 0 && canPayPerm;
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
                    CanPay: termCanPay));
            }
            HasDetailInstallments = DetailInstallments.Count > 0;
            if (DetailJmlCicilan == 0) DetailJmlCicilan = DetailInstallments.Count;
            if (DetailInstallments.Any(x => x.CanPay))
                DetailCanPay = true;
        }
    }

    public InstallmentScheduleItem? GetNextUnpaidInstallment() =>
        DetailInstallments.FirstOrDefault(x => x.CanPay);

    public async Task JumpToRefSaleAsync()
    {
        if (string.IsNullOrWhiteSpace(DetailRefNo)) return;
        await ApplyNavigationArgsAsync(new SalesNavigationArgs(NoTrans: DetailRefNo, ShowAllPeriod: true));
    }

    public async Task<string?> DownloadReceiptPdfAsync(string notrans)
    {
        var res = await _apiClient.DownloadBytesAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans)}/receipt-pdf");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal membuat PDF struk."; return null; }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"struk_{notrans}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(path, res.Data);
        return path;
    }

    public async Task<bool> CreateReturnFromSaleAsync(SaleReturnRequest req)
    {
        var res = await _apiClient.PostAsync("/api/pos/returns", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membuat retur penjualan."; return false; }
        StatusMessage = $"Retur penjualan untuk {req.NoRefPenjualan} berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    // Multi-Select
    public bool IsRowSelected(string no) => _selectedNos.Contains(no);
    public void SetRowSelected(SalesRowModel row, bool selected)
    {
        if (selected) { _selectedNos.Add(row.Notrans); _selectedCache[row.Notrans] = row; }
        else { _selectedNos.Remove(row.Notrans); _selectedCache.Remove(row.Notrans); }
        NotifySelection();
    }
    public void SetAllLoadedSelected(bool selected)
    {
        if (Rows is null) return;
        foreach (var r in Rows)
        {
            if (selected) { _selectedNos.Add(r.Notrans); _selectedCache[r.Notrans] = r; }
            else { _selectedNos.Remove(r.Notrans); _selectedCache.Remove(r.Notrans); }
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
        var sb = new System.Text.StringBuilder("No Transaksi,Tanggal,Pelanggan,Metode,Total,Saldo\n");
        foreach (var r in _selectedCache.Values)
            sb.AppendLine($"\"{r.Notrans}\",\"{r.Tanggal}\",\"{r.Pelanggan}\",\"{r.CaraBayar}\",\"{r.TotalText}\",\"{r.SaldoText}\"");
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"penjualan_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
        await File.WriteAllTextAsync(path, sb.ToString(), System.Text.Encoding.UTF8);
        return path;
    }

    private static string GetJsonStr(JsonElement obj, string prop)
    {
        if (obj.TryGetProperty(prop, out var el) && el.ValueKind != JsonValueKind.Null && el.ValueKind != JsonValueKind.Undefined)
            return el.ValueKind == JsonValueKind.String ? (el.GetString()?.Trim() ?? string.Empty) : el.ToString();
        return string.Empty;
    }

    private static decimal GetJsonDec(JsonElement obj, string prop)
    {
        if (!obj.TryGetProperty(prop, out var el) || el.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            return 0m;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetDecimal(out var d))
            return d;
        return decimal.TryParse(el.ToString(), out var parsed) ? parsed : 0m;
    }

    public SalesRowModel? GetSelectedRow() => SelectedRow;

    private bool MatchesQuery(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(SearchQuery)) return true;
        var q = SearchQuery.Trim();
        return a.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<bool> PayReceivableAsync(string notrans, InstallmentPayRequest req)
    {
        var res = await _apiClient.PostAsync($"/api/pos/receivables/{Uri.EscapeDataString(notrans)}/pay", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membayar cicilan piutang."; return false; }
        StatusMessage = $"Pelunasan Cicilan #{req.SetoranKe} untuk {notrans} berhasil disimpan.";
        var currentRow = SelectedRow;
        await LoadAsync();
        if (currentRow is not null)
            await OpenDetailAsync(currentRow);
        return true;
    }
}
