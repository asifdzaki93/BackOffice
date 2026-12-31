using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;

namespace BackOffice.ViewModels.Pages;

public sealed record FinanceDetailField(string Label, string Value);

public sealed record FinanceRowModel(
    string Col1,
    string Col2,
    string Col3,
    string Col4,
    string Col5,
    DateTime? SortDate = null,
    decimal SortAmount1 = 0m,
    decimal SortAmount2 = 0m,
    long Tid = 0,
    string? RefCode = null,
    string? PartyCode = null,
    string? PartyName = null,
    bool IsException = false,
    bool IsPositive = false,
    bool IsPeriodClosed = false,
    bool IsGiroCleared = false,
    DataRowItem? Raw = null)
{
    public bool HasRefCode => !string.IsNullOrWhiteSpace(RefCode);
}

public partial class FinancePageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly List<FinanceRowModel> _allTabRows = [];
    private bool _groupsLoaded;

    // ==================== KPI TRIAD ====================
    [ObservableProperty] private string _kpiCashValue = "Rp 0";
    [ObservableProperty] private string _kpiCashSub = "Kantor Rp 0 · Bank Rp 0";
    [ObservableProperty] private string _kpiPayableValue = "Rp 0";
    [ObservableProperty] private string _kpiPayableSub = "0 faktur belum lunas";
    [ObservableProperty] private string _kpiReceivableValue = "Rp 0";
    [ObservableProperty] private string _kpiReceivableSub = "0 nota belum lunas";
    [ObservableProperty] private string _kpiGiroShiftValue = "Rp 0";
    [ObservableProperty] private string _kpiGiroShiftSub = "0 giro aktif";
    [ObservableProperty] private string? _activeShiftNotrans;

    // ==================== TABS & FILTERS ====================
    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private string _pettyGroup = "Kantor";
    [ObservableProperty] private string _pettyJenisFilter = "Semua";
    [ObservableProperty] private string _depositStatusFilter = "all";
    [ObservableProperty] private string _payableFilter = "unpaid";
    [ObservableProperty] private string _receivableFilter = "unpaid";
    [ObservableProperty] private string _giroFilter = "all";
    [ObservableProperty] private string _searchQuery = string.Empty;
    [ObservableProperty] private DateTimeOffset? _startDate;
    [ObservableProperty] private DateTimeOffset? _endDate;

    // ==================== STATE ====================
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ApiErrorKind _errorKind = ApiErrorKind.None;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private bool _isEmpty;

    // ==================== TABLE & SELECTION ====================
    public ObservableCollection<FinanceRowModel> Rows { get; } = [];
    public ObservableCollection<string> CashGroups { get; } = ["Kantor", "Bank", "Kasir", "Operasional"];
    public ObservableCollection<FinanceDetailField> DetailFields { get; } = [];
    public ObservableCollection<FinanceDetailField> DetailSubRows { get; } = [];
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];
    public ObservableCollection<InstallmentScheduleItem> DetailApInstallments { get; } = [];
    public ObservableCollection<InstallmentScheduleItem> DetailArInstallments { get; } = [];

    [ObservableProperty] private FinanceRowModel? _selectedRow;
    [ObservableProperty] private bool _isDetailLoading;
    [ObservableProperty] private string _detailTitle = "Pilih baris untuk melihat rincian";
    [ObservableProperty] private string _detailSubtitle = "Klik salah satu transaksi di tabel untuk audit trail & aksi cepat.";
    [ObservableProperty] private string _detailSubHeader = "Rincian Tambahan";
    [ObservableProperty] private string _detailStatus = string.Empty;
    [ObservableProperty] private bool _hasDetailStatus;
    [ObservableProperty] private string _detailNomor = string.Empty;
    [ObservableProperty] private string _detailPihak = string.Empty;
    [ObservableProperty] private string _detailTanggal = string.Empty;
    [ObservableProperty] private string _detailMetadata = string.Empty;
    [ObservableProperty] private bool _hasDetailMetadata;
    [ObservableProperty] private string _detailMetode = string.Empty;
    [ObservableProperty] private string _detailExtraInfo = string.Empty;
    [ObservableProperty] private bool _hasDetailExtraInfo;

    // Parity AP Debt Breakdown (identical to PurchasingPage)
    [ObservableProperty] private bool _hasDebtBreakdown;
    [ObservableProperty] private bool _hasBiayaAdminHutang;
    [ObservableProperty] private string _detailBiayaAdminHutang = "Rp 0";
    [ObservableProperty] private string _detailTotalHutang = "Rp 0";
    [ObservableProperty] private string _detailSudahDibayarHutang = "Rp 0";
    [ObservableProperty] private string _detailSisaHutang = "Rp 0";

    // Parity AR Credit Breakdown (identical to SalesPage)
    [ObservableProperty] private bool _hasCreditBreakdown;
    [ObservableProperty] private bool _hasPiutangLalu;
    [ObservableProperty] private bool _hasJenisJatuhTempo;
    [ObservableProperty] private bool _hasJatuhTempoInduk;
    [ObservableProperty] private bool _hasBiayaAdminKredit;
    [ObservableProperty] private bool _hasPotonganCicilan;
    [ObservableProperty] private bool _hasDendaCicilan;
    [ObservableProperty] private string _detailPiutangLalu = "Rp 0";
    [ObservableProperty] private string _detailKreditPokok = "Rp 0";
    [ObservableProperty] private string _detailJenisJatuhTempo = "-";
    [ObservableProperty] private string _detailJatuhTempoInduk = "-";
    [ObservableProperty] private string _detailBiayaAdminKredit = "Rp 0";
    [ObservableProperty] private string _detailTotalKredit = "Rp 0";
    [ObservableProperty] private string _detailPotonganCicilan = "Rp 0";
    [ObservableProperty] private string _detailDendaCicilan = "Rp 0";
    [ObservableProperty] private string _detailSudahDibayarKredit = "Rp 0";
    [ObservableProperty] private string _detailSisaPiutang = "Rp 0";

    // Parity Footer Totals (identical to PurchasingPage / SalesPage)
    [ObservableProperty] private string _detailSubtotal = "Rp 0";
    [ObservableProperty] private string _detailDiskon = "Rp 0";
    [ObservableProperty] private string _detailBiayaLain = "Rp 0";
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private string _detailDibayarLabel = "Uang Muka (DP)";
    [ObservableProperty] private string _detailDibayar = "Rp 0";
    [ObservableProperty] private bool _showDetailKembalian;
    [ObservableProperty] private string _detailKembali = "Rp 0";
    [ObservableProperty] private bool _detailCanPay;
    [ObservableProperty] private bool _hasDetailApInstallments;
    [ObservableProperty] private bool _hasDetailArInstallments;
    private int _detailLoadVersion;

    [ObservableProperty] private string _sortColumn = "col1";
    [ObservableProperty] private bool _sortDescending = true;
    [ObservableProperty] private string _col1Header = "Tanggal";
    [ObservableProperty] private string _col2Header = "Jenis & Kategori";
    [ObservableProperty] private string _col3Header = "Keterangan";
    [ObservableProperty] private string _col4Header = "Nominal";
    [ObservableProperty] private string _col5Header = "Saldo";

    // ==================== PERMISSIONS & VISIBILITY ====================
    public bool CanPettyCash => _sessionService.HasMenuAccess("MN0021");
    public bool CanTransferCash => _sessionService.HasMenuAccess("MN0024");
    public bool CanDeposits => _sessionService.HasMenuAccess("MN0101");
    public bool CanPayables => _sessionService.HasMenuAccess("MN0059");
    public bool CanPayPayables => _sessionService.HasMenuAccess("MN0028");
    public bool CanReceivables => _sessionService.HasMenuAccess("MN0054");
    public bool CanPayReceivables => _sessionService.HasMenuAccess("MN0013");
    public bool CanGiro => _sessionService.HasMenuAccess("MN0113");

    public bool IsPettyCashTab => SelectedTabIndex == 0;
    public bool IsDepositsTab => SelectedTabIndex == 1;
    public bool IsPayablesTab => SelectedTabIndex == 2;
    public bool IsReceivablesTab => SelectedTabIndex == 3;
    public bool IsGiroTab => SelectedTabIndex == 4;
    public bool HasActiveShift => !string.IsNullOrWhiteSpace(ActiveShiftNotrans);
    public bool HasSelectedRow => SelectedRow is not null;
    public bool IsApDetailMode => IsPayablesTab && SelectedRow is not null;
    public bool IsArDetailMode => IsReceivablesTab && SelectedRow is not null;
    public bool IsGenericDetailMode => !IsApDetailMode && !IsArDetailMode;
    public bool CanEditDeleteSelectedPetty => IsPettyCashTab && SelectedRow is { Tid: > 0, IsPeriodClosed: false } && CanPettyCash;
    public bool ShowDetailPdfButton => (IsDepositsTab || IsPayablesTab || IsReceivablesTab) && SelectedRow?.HasRefCode == true;
    public bool ShowDetailPayButton => ((IsPayablesTab && CanPayPayables) || (IsReceivablesTab && CanPayReceivables)) && SelectedRow is not null && DetailCanPay;
    public bool ShowDetailGiroActions => IsGiroTab && SelectedRow is not null && CanGiro;
    public bool CanClearSelectedGiro => ShowDetailGiroActions && SelectedRow is { IsGiroCleared: false };
    public bool HasDetailSubRows => DetailSubRows.Count > 0;

    public string PrimaryActionLabel => SelectedTabIndex switch
    {
        0 => "Catat Kas",
        1 => HasActiveShift ? "Tutup Shift" : "Catat Setoran",
        2 => "Bayar Hutang",
        3 => "Terima Piutang",
        4 => "Tambah Giro",
        _ => "Tambah"
    };

    public string CurrentKasirName => _sessionService.CurrentUser?.NamaKaryawan ?? _sessionService.CurrentUser?.UsrId ?? "Admin";

    public FinancePageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        ApplyTabHeaders(0);
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        NotifyTabProperties();
        SelectedRow = null;
        SearchQuery = string.Empty;
        SortColumn = "col1";
        SortDescending = true;
        ApplyTabHeaders(value);
        _ = LoadTabOnlyAsync();
    }

    partial void OnPettyGroupChanged(string value)
    {
        if (IsPettyCashTab) _ = LoadTabOnlyAsync();
    }

    partial void OnPettyJenisFilterChanged(string value)
    {
        if (IsPettyCashTab) ApplyClientFilterAndSort();
    }

    partial void OnDepositStatusFilterChanged(string value)
    {
        if (IsDepositsTab) _ = LoadTabOnlyAsync();
    }

    partial void OnPayableFilterChanged(string value)
    {
        if (IsPayablesTab) _ = LoadTabOnlyAsync();
    }

    partial void OnReceivableFilterChanged(string value)
    {
        if (IsReceivablesTab) _ = LoadTabOnlyAsync();
    }

    partial void OnGiroFilterChanged(string value)
    {
        if (IsGiroTab) ApplyClientFilterAndSort();
    }

    partial void OnSearchQueryChanged(string value) => ApplyClientFilterAndSort();

    partial void OnActiveShiftNotransChanged(string? value)
    {
        OnPropertyChanged(nameof(HasActiveShift));
        OnPropertyChanged(nameof(PrimaryActionLabel));
    }

    partial void OnSelectedRowChanged(FinanceRowModel? value)
    {
        OnPropertyChanged(nameof(HasSelectedRow));
        OnPropertyChanged(nameof(IsApDetailMode));
        OnPropertyChanged(nameof(IsArDetailMode));
        OnPropertyChanged(nameof(IsGenericDetailMode));
        OnPropertyChanged(nameof(CanEditDeleteSelectedPetty));
        OnPropertyChanged(nameof(ShowDetailPdfButton));
        OnPropertyChanged(nameof(ShowDetailPayButton));
        OnPropertyChanged(nameof(ShowDetailGiroActions));
        OnPropertyChanged(nameof(CanClearSelectedGiro));
        _ = PopulateDetailAsync(value);
    }

    partial void OnDetailCanPayChanged(bool value) => OnPropertyChanged(nameof(ShowDetailPayButton));

    private void NotifyTabProperties()
    {
        OnPropertyChanged(nameof(IsPettyCashTab));
        OnPropertyChanged(nameof(IsDepositsTab));
        OnPropertyChanged(nameof(IsPayablesTab));
        OnPropertyChanged(nameof(IsReceivablesTab));
        OnPropertyChanged(nameof(IsGiroTab));
        OnPropertyChanged(nameof(IsApDetailMode));
        OnPropertyChanged(nameof(IsArDetailMode));
        OnPropertyChanged(nameof(IsGenericDetailMode));
        OnPropertyChanged(nameof(PrimaryActionLabel));
        OnPropertyChanged(nameof(CanEditDeleteSelectedPetty));
        OnPropertyChanged(nameof(ShowDetailPdfButton));
        OnPropertyChanged(nameof(ShowDetailPayButton));
        OnPropertyChanged(nameof(ShowDetailGiroActions));
        OnPropertyChanged(nameof(CanClearSelectedGiro));
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        (Col1Header, Col2Header, Col3Header, Col4Header, Col5Header) = tabIndex switch
        {
            0 => ("Tanggal", "Jenis & Kategori", "Keterangan / Invoice", "Nominal", "Saldo"),
            1 => ("Tgl Shift", "Kasir & No. Shift", "Catatan / Selisih", "Uang Fisik", "Status"),
            2 => ("Jth Tempo", "Pemasok", "No. Faktur & Tgl Beli", "Total Hutang", "Sisa Hutang"),
            3 => ("Jth Tempo", "Pelanggan", "No. Nota & Termin", "Total Piutang", "Sisa Piutang"),
            4 => ("Jth Tempo", "No. Bilyet Giro", "Ref & Keterangan", "Nominal BG", "Status"),
            _ => ("Tanggal", "Jenis", "Keterangan", "Nominal", "Status")
        };
    }

    [RelayCommand]
    private void SortBy(string? columnKey)
    {
        if (string.IsNullOrWhiteSpace(columnKey)) return;
        if (string.Equals(SortColumn, columnKey, StringComparison.OrdinalIgnoreCase))
            SortDescending = !SortDescending;
        else
        {
            SortColumn = columnKey;
            SortDescending = columnKey is "col1" or "col4" or "col5";
        }
        ApplyClientFilterAndSort();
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
            await EnsureCashGroupsLoadedAsync();
            await Task.WhenAll(RefreshKpiOverviewAsync(), LoadCurrentTabDataAsync());
            ApplyClientFilterAndSort();
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task LoadTabOnlyAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorKind = ApiErrorKind.None;
        ErrorMessage = null;
        try
        {
            await LoadCurrentTabDataAsync();
            ApplyClientFilterAndSort();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task EnsureCashGroupsLoadedAsync()
    {
        if (_groupsLoaded) return;
        _groupsLoaded = true;
        var res = await _apiClient.GetMasterEnumsAsync();
        if (res.Success && res.Data?.PettyCashGroups is { Count: > 0 } groups)
        {
            var merged = groups.Where(g => !string.IsNullOrWhiteSpace(g))
                .Select(g => g.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (merged.Count > 0)
            {
                CashGroups.Clear();
                foreach (var g in merged) CashGroups.Add(g);
                if (!CashGroups.Contains(PettyGroup, StringComparer.OrdinalIgnoreCase))
                    PettyGroup = CashGroups[0];
            }
        }
    }

    public async Task RefreshKpiOverviewAsync()
    {
        var today = DateTime.Today;
        var tCash = CanPettyCash ? _apiClient.GetPettyCashSummaryAsync() : Task.FromResult(new ApiResponse<DataRowItem> { Success = false });
        var tPay = CanPayables ? _apiClient.GetRowsAsync("/api/purchasing/payables?status=unpaid") : Task.FromResult(new ApiResponse<List<DataRowItem>> { Success = false });
        var tRec = CanReceivables ? _apiClient.GetRowsAsync("/api/pos/receivables?status=unpaid") : Task.FromResult(new ApiResponse<List<DataRowItem>> { Success = false });
        var tGiro = CanGiro ? _apiClient.GetRowsAsync("/api/purchasing/giro") : Task.FromResult(new ApiResponse<List<DataRowItem>> { Success = false });
        var tShift = _apiClient.GetActiveDepositAsync();

        await Task.WhenAll(tCash, tPay, tRec, tGiro, tShift);

        if (tCash.Result.Success && tCash.Result.Data is { } cs)
        {
            decimal tot = cs.GetDecimal("totalSaldo");
            decimal ktr = cs.GetDecimal("saldoKantor");
            decimal bnk = cs.GetDecimal("saldoBank");
            KpiCashValue = FormatRp(tot);
            KpiCashSub = $"Kantor {FormatRp(ktr)} · Bank {FormatRp(bnk)}";
        }

        if (tPay.Result.Success && tPay.Result.Data is { } pays)
        {
            decimal sum = 0m;
            int dueSoon = 0;
            foreach (var r in pays)
            {
                decimal s = r.GetDecimal("JML_SALDO");
                sum += s;
                if (TryParseDate(r.GetString("TGL_JTH_TEMPO", r.GetString("TGL_JATUH_TEMPO", "")), out var dt) && dt <= today.AddDays(7))
                    dueSoon++;
            }
            KpiPayableValue = FormatRp(sum);
            KpiPayableSub = $"{pays.Count} faktur · {dueSoon} jatuh tempo ≤7 hr";
        }

        if (tRec.Result.Success && tRec.Result.Data is { } recs)
        {
            decimal sum = 0m;
            int overdue = 0;
            foreach (var r in recs)
            {
                sum += r.GetDecimal("JML_SALDO");
                if (GetBool(r, "isOverdue") || (TryParseDate(r.GetString("nextDueDate", r.GetString("TGL_JATUH_TEMPO", "")), out var dt) && dt < today))
                    overdue++;
            }
            KpiReceivableValue = FormatRp(sum);
            KpiReceivableSub = $"{recs.Count} nota · {overdue} lewat tempo";
        }

        string? shiftNo = null;
        if (tShift.Result.Success && tShift.Result.Data is { } sh)
        {
            var n = sh.GetString("NOTRANS", sh.GetString("notrans", ""));
            if (!string.IsNullOrWhiteSpace(n) && n != "-") shiftNo = n;
        }
        ActiveShiftNotrans = shiftNo;

        if (tGiro.Result.Success && tGiro.Result.Data is { } giros)
        {
            decimal activeGiro = 0m;
            int activeCount = 0;
            foreach (var g in giros)
            {
                string ket = g.GetString("KETERANGAN", "");
                if (ket.Contains("[CAIR", StringComparison.OrdinalIgnoreCase)) continue;
                activeGiro += g.GetDecimal("JML_BG");
                activeCount++;
            }
            KpiGiroShiftValue = FormatRp(activeGiro);
            KpiGiroShiftSub = $"{activeCount} giro aktif · Shift: {(HasActiveShift ? ActiveShiftNotrans : "Tutup")}";
        }
        else
        {
            KpiGiroShiftValue = HasActiveShift ? "Shift Aktif" : "Shift Tutup";
            KpiGiroShiftSub = HasActiveShift ? $"No. {ActiveShiftNotrans}" : "Belum ada shift terbuka";
        }
    }

    private async Task LoadCurrentTabDataAsync()
    {
        _allTabRows.Clear();
        switch (SelectedTabIndex)
        {
            case 0: await LoadPettyCashAsync(); break;
            case 1: await LoadDepositsAsync(); break;
            case 2: await LoadPayablesAsync(); break;
            case 3: await LoadReceivablesAsync(); break;
            case 4: await LoadGiroAsync(); break;
        }
    }

    private async Task LoadPettyCashAsync()
    {
        var qs = new List<string>();
        if (StartDate.HasValue) qs.Add($"startDate={StartDate.Value:yyyy-MM-dd}");
        if (EndDate.HasValue) qs.Add($"endDate={EndDate.Value:yyyy-MM-dd}");
        var ep = $"/api/cash/petty-cash/{Uri.EscapeDataString(PettyGroup)}" + (qs.Count > 0 ? $"?{string.Join("&", qs)}" : "");
        var res = await _apiClient.GetRowsAsync(ep);
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat buku kas."; return; }

        foreach (var r in res.Data)
        {
            long tid = (long)GetDec(r, "TID", "tid");
            string tglStr = r.GetString("TGL", r.GetString("tgl", "")).Split('T')[0];
            TryParseDate(tglStr, out var dt);
            string jenis = r.GetString("JENIS", r.GetString("jenis", ""));
            string jb = r.GetString("JENIS_BIAYA", r.GetString("jenis_biaya", ""));
            string inv = r.GetString("NOINVOICE", r.GetString("noinvoice", ""));
            string ket = r.GetString("KETERANGAN", r.GetString("keterangan", ""));
            decimal masuk = GetDec(r, "kasMasuk", "KAS_MASUK");
            decimal keluar = GetDec(r, "kasKeluar", "KAS_KELUAR");
            decimal nominal = masuk > 0m ? masuk : keluar;
            decimal saldo = GetDec(r, "saldoBerjalan", "SALDO");
            bool isKeluar = jenis.Equals("Keluar", StringComparison.OrdinalIgnoreCase);
            bool closed = GetBool(r, "isPeriodClosed");
            string notrans = r.GetString("NOTRANS", r.GetString("notrans", ""));

            string col2 = string.IsNullOrWhiteSpace(jb) ? jenis : $"{jenis} · {jb}";
            string col3 = !string.IsNullOrWhiteSpace(inv) && !inv.Equals(notrans, StringComparison.OrdinalIgnoreCase)
                ? $"{ket} (Ref: {inv})" : ket;

            _allTabRows.Add(new FinanceRowModel(
                tglStr,
                col2,
                col3,
                (isKeluar ? "-" : "+") + FormatRp(nominal),
                FormatRp(saldo),
                SortDate: dt,
                SortAmount1: isKeluar ? -nominal : nominal,
                SortAmount2: saldo,
                Tid: tid,
                RefCode: notrans,
                IsException: isKeluar,
                IsPositive: !isKeluar,
                IsPeriodClosed: closed,
                Raw: r));
        }
    }

    private async Task LoadDepositsAsync()
    {
        var qs = new List<string> { $"status={Uri.EscapeDataString(DepositStatusFilter)}" };
        if (StartDate.HasValue) qs.Add($"startDate={StartDate.Value:yyyy-MM-dd}");
        if (EndDate.HasValue) qs.Add($"endDate={EndDate.Value:yyyy-MM-dd}");
        var res = await _apiClient.GetRowsAsync($"/api/cash/deposits?{string.Join("&", qs)}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat setoran kasir."; return; }

        foreach (var r in res.Data)
        {
            string no = r.GetString("NOTRANS", r.GetString("notrans", ""));
            string tgl = r.GetString("TGL_KELUAR", "");
            if (string.IsNullOrWhiteSpace(tgl) || tgl == "-") tgl = r.GetString("TGL_MASUK", "");
            tgl = tgl.Split('T')[0];
            TryParseDate(tgl, out var dt);

            string kasir = r.GetString("KODE_KARYAWAN", r.GetString("USR_ID", "-"));
            decimal jmlSetor = r.GetDecimal("JML_SETOR");
            decimal selisih = r.GetDecimal("SELISIH");
            bool isOpen = r.GetInt("STATUS") == 1;
            string cat = r.GetString("CATATAN", "");
            string selText = isOpen
                ? "Shift sedang berjalan"
                : selisih == 0m
                    ? (string.IsNullOrWhiteSpace(cat) ? "Pas (Rp 0)" : $"Pas · {cat}")
                    : $"Selisih {(selisih > 0m ? "+" : "-")}{FormatRp(Math.Abs(selisih))}" + (string.IsNullOrWhiteSpace(cat) ? "" : $" · {cat}");

            _allTabRows.Add(new FinanceRowModel(
                tgl,
                $"{kasir} · {no}",
                selText,
                FormatRp(jmlSetor),
                isOpen ? "Terbuka" : "Selesai",
                SortDate: dt,
                SortAmount1: jmlSetor,
                SortAmount2: selisih,
                RefCode: no,
                PartyCode: kasir,
                IsException: !isOpen && selisih < 0m,
                IsPositive: !isOpen && selisih == 0m,
                Raw: r));
        }
    }

    private async Task LoadPayablesAsync()
    {
        var apiStatus = PayableFilter is "paid" ? "paid" : PayableFilter is "all" ? "all" : "unpaid";
        var res = await _apiClient.GetRowsAsync($"/api/purchasing/payables?status={apiStatus}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat hutang pemasok."; return; }

        var today = DateTime.Today;
        foreach (var r in res.Data)
        {
            string no = r.GetString("NOTRANS", "");
            string supCode = r.GetString("KODE_PEMASOK", "");
            string supName = r.GetString("NAMA_PEMASOK", supCode);
            string tglBeli = r.GetString("TGL_TRANS", "").Split('T')[0];
            string jth = r.GetString("TGL_JTH_TEMPO", r.GetString("TGL_JATUH_TEMPO", "")).Split('T')[0];
            bool hasDue = TryParseDate(jth, out var dtDue);
            decimal total = GetDec(r, "JML_PIUTANG", "JML_HUTANG");
            decimal sisa = r.GetDecimal("JML_SALDO");
            bool isOverdue = sisa > 0m && hasDue && dtDue < today;
            bool isDueSoon = sisa > 0m && hasDue && dtDue <= today.AddDays(7);

            if (PayableFilter == "overdue" && !isOverdue) continue;
            if (PayableFilter == "due7" && !isDueSoon) continue;

            _allTabRows.Add(new FinanceRowModel(
                string.IsNullOrWhiteSpace(jth) ? "-" : jth,
                supName,
                $"{no} · Tgl {tglBeli}" + (isOverdue ? " · LEWAT TEMPO" : ""),
                FormatRp(total),
                sisa <= 0m ? "LUNAS" : FormatRp(sisa),
                SortDate: hasDue ? dtDue : null,
                SortAmount1: total,
                SortAmount2: sisa,
                RefCode: no,
                PartyCode: supCode,
                PartyName: supName,
                IsException: isOverdue,
                IsPositive: sisa <= 0m,
                Raw: r));
        }
    }

    private async Task LoadReceivablesAsync()
    {
        var apiStatus = ReceivableFilter is "paid" ? "paid" : ReceivableFilter is "all" ? "all" : "unpaid";
        var aging = ReceivableFilter is "overdue_1_30" or "overdue_31_60" or "overdue_60_plus" ? ReceivableFilter : "";
        var ep = $"/api/pos/receivables?status={apiStatus}" + (string.IsNullOrEmpty(aging) ? "" : $"&aging={aging}");
        var res = await _apiClient.GetRowsAsync(ep);
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat piutang pelanggan."; return; }

        var today = DateTime.Today;
        foreach (var r in res.Data)
        {
            string no = r.GetString("NOTRANS", "");
            string custCode = r.GetString("KODE_PELANGGAN", "");
            string custName = r.GetString("NAMA_PELANGGAN", custCode);
            string jth = r.GetString("nextDueDate", r.GetString("TGL_JATUH_TEMPO", "")).Split('T')[0];
            bool hasDue = TryParseDate(jth, out var dtDue);
            decimal total = r.GetDecimal("JML_PIUTANG");
            decimal sisa = r.GetDecimal("JML_SALDO");
            int terbayar = r.GetInt("cicilanTerbayar");
            int jmlCicil = r.GetInt("JML_CICILAN");
            bool isOverdue = sisa > 0m && (GetBool(r, "isOverdue") || (hasDue && dtDue < today));

            _allTabRows.Add(new FinanceRowModel(
                string.IsNullOrWhiteSpace(jth) ? "-" : jth,
                custName,
                $"{no} · Termin {terbayar}/{jmlCicil}" + (isOverdue ? " · LEWAT TEMPO" : ""),
                FormatRp(total),
                sisa <= 0m ? "LUNAS" : FormatRp(sisa),
                SortDate: hasDue ? dtDue : null,
                SortAmount1: total,
                SortAmount2: sisa,
                RefCode: no,
                PartyCode: custCode,
                PartyName: custName,
                IsException: isOverdue,
                IsPositive: sisa <= 0m,
                Raw: r));
        }
    }

    private async Task LoadGiroAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/purchasing/giro");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat daftar bilyet giro."; return; }

        var today = DateTime.Today;
        foreach (var r in res.Data)
        {
            string noBg = r.GetString("NO_BG", "");
            string jth = r.GetString("JATUH_TEMPO", "").Split('T')[0];
            bool hasDue = TryParseDate(jth, out var dtDue);
            decimal nominal = r.GetDecimal("JML_BG");
            string noRef = r.GetString("NOREF", "");
            string ket = r.GetString("KETERANGAN", "");
            bool cleared = ket.Contains("[CAIR", StringComparison.OrdinalIgnoreCase);
            bool overdue = !cleared && hasDue && dtDue < today;
            bool dueSoon = !cleared && hasDue && dtDue <= today.AddDays(7);

            string status = cleared ? "Sudah Cair"
                : overdue ? "Lewat Tempo"
                : dueSoon ? "Jatuh Tempo ≤7 Hr"
                : "Aktif";

            _allTabRows.Add(new FinanceRowModel(
                string.IsNullOrWhiteSpace(jth) ? "-" : jth,
                noBg,
                string.IsNullOrWhiteSpace(noRef) ? ket : $"Ref: {noRef} · {ket}",
                FormatRp(nominal),
                status,
                SortDate: hasDue ? dtDue : null,
                SortAmount1: nominal,
                SortAmount2: cleared ? 1m : 0m,
                RefCode: noBg,
                IsException: overdue,
                IsPositive: cleared,
                IsGiroCleared: cleared,
                Raw: r));
        }
    }

    private void ApplyClientFilterAndSort()
    {
        IEnumerable<FinanceRowModel> q = _allTabRows;

        if (IsPettyCashTab && !string.IsNullOrWhiteSpace(PettyJenisFilter) && !PettyJenisFilter.Equals("Semua", StringComparison.OrdinalIgnoreCase))
            q = q.Where(r => r.Col2.StartsWith(PettyJenisFilter, StringComparison.OrdinalIgnoreCase));

        if (IsGiroTab && GiroFilter != "all")
        {
            q = GiroFilter switch
            {
                "active" => q.Where(r => !r.IsGiroCleared),
                "due7" => q.Where(r => !r.IsGiroCleared && r.SortDate.HasValue && r.SortDate.Value <= DateTime.Today.AddDays(7)),
                "overdue" => q.Where(r => r.IsException),
                "cleared" => q.Where(r => r.IsGiroCleared),
                _ => q
            };
        }

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            var term = SearchQuery.Trim();
            q = q.Where(r =>
                r.Col1.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Col2.Contains(term, StringComparison.OrdinalIgnoreCase)
                || r.Col3.Contains(term, StringComparison.OrdinalIgnoreCase)
                || (r.RefCode?.Contains(term, StringComparison.OrdinalIgnoreCase) == true));
        }

        IOrderedEnumerable<FinanceRowModel> ordered = SortColumn switch
        {
            "col1" => SortDescending
                ? q.OrderByDescending(r => r.SortDate ?? DateTime.MinValue).ThenByDescending(r => r.Tid)
                : q.OrderBy(r => r.SortDate ?? DateTime.MaxValue).ThenBy(r => r.Tid),
            "col2" => SortDescending ? q.OrderByDescending(r => r.Col2, StringComparer.OrdinalIgnoreCase) : q.OrderBy(r => r.Col2, StringComparer.OrdinalIgnoreCase),
            "col3" => SortDescending ? q.OrderByDescending(r => r.Col3, StringComparer.OrdinalIgnoreCase) : q.OrderBy(r => r.Col3, StringComparer.OrdinalIgnoreCase),
            "col4" => SortDescending ? q.OrderByDescending(r => r.SortAmount1) : q.OrderBy(r => r.SortAmount1),
            "col5" => SortDescending ? q.OrderByDescending(r => r.SortAmount2) : q.OrderBy(r => r.SortAmount2),
            _ => q.OrderByDescending(r => r.SortDate ?? DateTime.MinValue)
        };

        var list = ordered.ToList();
        Rows.Clear();
        foreach (var item in list) Rows.Add(item);
        IsEmpty = Rows.Count == 0;
    }

    private async Task PopulateDetailAsync(FinanceRowModel? row)
    {
        int loadVer = ++_detailLoadVersion;
        DetailFields.Clear();
        DetailSubRows.Clear();
        DetailItems.Clear();
        DetailApInstallments.Clear();
        DetailArInstallments.Clear();
        HasDetailStatus = false;
        HasDetailMetadata = false;
        HasDetailExtraInfo = false;
        HasDebtBreakdown = false;
        HasBiayaAdminHutang = false;
        HasCreditBreakdown = false;
        HasPiutangLalu = false;
        HasJenisJatuhTempo = false;
        HasJatuhTempoInduk = false;
        HasBiayaAdminKredit = false;
        HasPotonganCicilan = false;
        HasDendaCicilan = false;
        HasDetailApInstallments = false;
        HasDetailArInstallments = false;
        DetailCanPay = false;
        OnPropertyChanged(nameof(HasDetailSubRows));

        if (row is null || row.Raw is null)
        {
            DetailTitle = "Pilih baris untuk melihat rincian";
            DetailSubtitle = "Klik salah satu transaksi di tabel untuk audit trail & aksi cepat.";
            DetailSubHeader = "Rincian Tambahan";
            return;
        }

        var r = row.Raw;
        if (IsPettyCashTab)
        {
            DetailTitle = row.RefCode ?? $"TID #{row.Tid}";
            DetailSubtitle = $"Buku Kas · {PettyGroup}" + (row.IsPeriodClosed ? " (Periode Terkunci)" : " (Periode Aktif)");
            DetailFields.Add(new("Tanggal", row.Col1));
            DetailFields.Add(new("Jenis", r.GetString("JENIS", r.GetString("jenis", "-"))));
            DetailFields.Add(new("Nominal", row.Col4));
            DetailFields.Add(new("Saldo Berjalan", row.Col5));
            DetailFields.Add(new("No. Invoice", EmptyDash(r.GetString("NOINVOICE", ""))));
            DetailFields.Add(new("Jenis Biaya", EmptyDash(r.GetString("JENIS_BIAYA", ""))));
            DetailFields.Add(new("Klasifikasi Neraca", EmptyDash(r.GetString("JENISNERACA", ""))));
            DetailFields.Add(new("Periode", EmptyDash(r.GetString("PERIODE", ""))));
            DetailFields.Add(new("Petugas", EmptyDash(r.GetString("NAMA_KARYAWAN", r.GetString("KODE_KARYAWAN", "")))));
            DetailFields.Add(new("Keterangan", EmptyDash(r.GetString("KETERANGAN", ""))));
            return;
        }

        if (IsDepositsTab)
        {
            DetailTitle = $"Setoran {row.RefCode}";
            DetailSubtitle = $"Kasir: {row.PartyCode} · Status: {row.Col5}";
            DetailFields.Add(new("Tgl Masuk", EmptyDash(r.GetString("TGL_MASUK", "").Split('T')[0])));
            DetailFields.Add(new("Tgl Keluar", EmptyDash(r.GetString("TGL_KELUAR", "").Split('T')[0])));
            DetailFields.Add(new("Saldo Awal", FormatRp(r.GetDecimal("SALDO_AWAL"))));
            DetailFields.Add(new("Tunai Sistem", FormatRp(r.GetDecimal("JML_TRANS_TUNAI"))));
            DetailFields.Add(new("Uang Fisik Disetor", FormatRp(r.GetDecimal("JML_SETOR"))));
            DetailFields.Add(new("Selisih", FormatRp(r.GetDecimal("SELISIH"))));
            DetailFields.Add(new("Catatan", EmptyDash(r.GetString("CATATAN", ""))));

            if (!string.IsNullOrWhiteSpace(row.RefCode))
            {
                IsDetailLoading = true;
                DetailSubHeader = "Rincian Pecahan & Pengeluaran";
                try
                {
                    var pay = await _apiClient.GetDepositReceiptPayloadAsync(row.RefCode);
                    if (loadVer != _detailLoadVersion) return;
                    if (pay.Success && pay.Data is { } pd)
                    {
                        foreach (var kv in new[] { ("tunaiDenominations", "Pecahan"), ("keluarExpenses", "Pengeluaran") })
                        {
                            if (pd.Fields.TryGetValue(kv.Item1, out var obj) && obj is System.Text.Json.JsonElement el && el.ValueKind == System.Text.Json.JsonValueKind.Array)
                            {
                                foreach (var item in el.EnumerateArray())
                                {
                                    decimal nom = item.TryGetProperty("NOMINAL", out var pn) ? pn.GetDecimal() : (item.TryGetProperty("nominal", out var pn2) ? pn2.GetDecimal() : 0m);
                                    int jml = item.TryGetProperty("JML", out var pj) ? pj.GetInt32() : (item.TryGetProperty("jml", out var pj2) ? pj2.GetInt32() : 0);
                                    decimal sub = item.TryGetProperty("SUBTOTAL", out var ps) ? ps.GetDecimal() : (item.TryGetProperty("subtotal", out var ps2) ? ps2.GetDecimal() : nom * jml);
                                    string k = item.TryGetProperty("KETERANGAN", out var pk) ? (pk.GetString() ?? "") : "";
                                    if (sub <= 0m) continue;
                                    string lbl = kv.Item2 == "Pecahan"
                                        ? $"Rp {nom.ToString("N0", IdCulture)} × {jml}"
                                        : (string.IsNullOrWhiteSpace(k) ? "Pengeluaran Kasir" : k);
                                    DetailSubRows.Add(new(lbl, FormatRp(sub)));
                                }
                            }
                        }
                    }
                }
                finally { IsDetailLoading = false; OnPropertyChanged(nameof(HasDetailSubRows)); }
            }
            return;
        }

        // AP Detail — Identik dengan PurchasingPage (GET /api/purchasing/receipts/{notrans})
        if (IsPayablesTab && !string.IsNullOrWhiteSpace(row.RefCode))
        {
            DetailTitle = "Detail Pembelian";
            DetailNomor = row.RefCode;
            DetailPihak = row.PartyName ?? "-";
            DetailTanggal = EmptyDash(r.GetString("TGL_TRANS", "").Split('T')[0]);
            DetailStatus = row.SortAmount2 > 0m ? "Belum Lunas" : "Lunas";
            HasDetailStatus = true;
            DetailSubtotal = row.Col4;
            DetailDiskon = "Rp 0";
            DetailBiayaLain = "Rp 0";
            DetailTotal = row.Col4;
            DetailCanPay = row.SortAmount2 > 0m && CanPayPayables;

            IsDetailLoading = true;
            try
            {
                var res = await _apiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(row.RefCode)}");
                if (loadVer != _detailLoadVersion || !res.Success || res.Data is null) return;

                decimal hdrSubtotalApi = 0m, hdrPot = 0m, hdrBiaya = 0m, hdrAdmin = 0m, hdrTotal = 0m;
                if (res.Data.Fields.TryGetValue("header", out var hdrEl) && hdrEl.ValueKind == System.Text.Json.JsonValueKind.Object)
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
                    if (parts.Count > 0)
                    {
                        DetailMetadata = string.Join(" · ", parts);
                        HasDetailMetadata = true;
                    }

                    decimal totalHutang = GetJsonDec(hdrEl, "totalHutang");
                    decimal potCicil = GetJsonDec(hdrEl, "totalPotonganCicilan");
                    decimal dendaCicil = GetJsonDec(hdrEl, "totalDendaCicilan");
                    decimal sudahBayar = GetJsonDec(hdrEl, "sudahDibayar");
                    decimal sisaHutang = GetJsonDec(hdrEl, "sisaHutang");
                    string jnsJth = GetJsonStr(hdrEl, "jenisJatuhTempo");
                    if (string.IsNullOrWhiteSpace(jnsJth)) jnsJth = GetJsonStr(hdrEl, "JNS_CICILAN");
                    string tglJth = GetJsonStr(hdrEl, "tglJatuhTempo").Split('T')[0];
                    if (string.IsNullOrWhiteSpace(tglJth)) tglJth = GetJsonStr(hdrEl, "TGL_JTH_TEMPO").Split('T')[0];

                    if (totalHutang > 0)
                    {
                        HasDebtBreakdown = true;
                        HasJenisJatuhTempo = !string.IsNullOrWhiteSpace(jnsJth);
                        DetailJenisJatuhTempo = jnsJth;
                        HasJatuhTempoInduk = !string.IsNullOrWhiteSpace(tglJth);
                        DetailJatuhTempoInduk = tglJth;
                        HasBiayaAdminHutang = adminPct > 0 || hdrAdmin > 0;
                        DetailBiayaAdminHutang = adminPct > 0 ? $"{adminPct:0.##}% · {FormatRp(hdrAdmin)}" : FormatRp(hdrAdmin);
                        DetailTotalHutang = FormatRp(totalHutang);
                        HasPotonganCicilan = potCicil > 0;
                        DetailPotonganCicilan = $"-{FormatRp(potCicil)}";
                        HasDendaCicilan = dendaCicil > 0;
                        DetailDendaCicilan = $"+{FormatRp(dendaCicil)}";
                        DetailSudahDibayarHutang = FormatRp(sudahBayar);
                        DetailSisaHutang = FormatRp(sisaHutang);
                        DetailStatus = sisaHutang > 0 ? "Belum Lunas" : "Lunas";
                        DetailCanPay = sisaHutang > 0 && CanPayPayables;
                    }
                }

                decimal itemsSubSum = 0m;
                if (res.Data.Fields.TryGetValue("items", out var itemsEl) && itemsEl.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var it in itemsEl.EnumerateArray())
                    {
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
                        DetailItems.Add(new DetailLineItem(
                            string.IsNullOrWhiteSpace(nm) ? "-" : nm,
                            $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}",
                            $"Rp {sub.ToString("N0", IdCulture)}"));
                    }
                }

                decimal subFinal = hdrSubtotalApi > 0 ? hdrSubtotalApi : itemsSubSum;
                decimal totFinal = hdrTotal > 0 ? hdrTotal : Math.Max(0m, subFinal - hdrPot + hdrBiaya + hdrAdmin);
                DetailSubtotal = FormatRp(subFinal);
                DetailDiskon = hdrPot > 0 ? $"-{FormatRp(hdrPot)}" : "Rp 0";
                DetailBiayaLain = FormatRp(hdrBiaya + hdrAdmin);
                DetailTotal = FormatRp(totFinal);

                if (res.Data.Fields.TryGetValue("installments", out var instEl) && instEl.ValueKind == System.Text.Json.JsonValueKind.Array)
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
                            ? $"Dibayar Rp {effPaid.ToString("N0", IdCulture)} · Sisa Rp {sisa.ToString("N0", IdCulture)}"
                            : string.Empty;

                        DetailApInstallments.Add(new InstallmentScheduleItem(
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
                            CanPay: status != "Lunas" && sisa > 0 && CanPayPayables));
                    }
                    HasDetailApInstallments = DetailApInstallments.Count > 0;
                    if (DetailApInstallments.Any(x => x.CanPay))
                        DetailCanPay = true;
                }
            }
            finally { IsDetailLoading = false; }
            return;
        }

        // AR Detail — Identik dengan SalesPage (GET /api/pos/sales/{notrans})
        if (IsReceivablesTab && !string.IsNullOrWhiteSpace(row.RefCode))
        {
            DetailTitle = "Detail Transaksi";
            DetailNomor = row.RefCode;
            DetailPihak = row.PartyName ?? "-";
            DetailTanggal = EmptyDash(r.GetString("TGL_TRANS", "").Split('T')[0]);
            DetailMetode = r.GetString("CARA_BAYAR", "Kredit");
            DetailStatus = row.SortAmount2 > 0m ? "Piutang" : "Lunas";
            HasDetailStatus = true;
            DetailTotal = row.Col4;
            DetailCanPay = row.SortAmount2 > 0m && CanPayReceivables;

            IsDetailLoading = true;
            try
            {
                var res = await _apiClient.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(row.RefCode)}");
                if (loadVer != _detailLoadVersion || !res.Success || res.Data is null) return;

                decimal hdrTotal = 0m, hdrPotNota = 0m, hdrDiskonPct = 0m, hdrBiayaLain = 0m, hdrAdminKartu = 0m, hdrAdminKredit = 0m;
                decimal hdrDpPaid = 0m, hdrSubtotalApi = 0m, hdrDiskonNominalApi = 0m, hdrTotalDibayarAllApi = 0m, hdrSudahDibayarCicilan = 0m;
                bool hasHdr = false;

                if (res.Data.Fields.TryGetValue("header", out var hdrEl) && hdrEl.ValueKind == System.Text.Json.JsonValueKind.Object)
                {
                    hasHdr = true;
                    var kasir = GetJsonStr(hdrEl, "NAMA_KARYAWAN");
                    var jam = GetJsonStr(hdrEl, "JAM_TRANS");
                    var tgl = GetJsonStr(hdrEl, "TGL_TRANS").Split('T')[0];
                    var tglJam = string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam}";
                    DetailTanggal = string.IsNullOrWhiteSpace(kasir) ? tglJam : $"Kasir: {kasir} · {tglJam}";

                    var cb = GetJsonStr(hdrEl, "CARA_BAYAR");
                    if (!string.IsNullOrWhiteSpace(cb)) DetailMetode = cb;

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
                    hdrDpPaid = GetJsonDec(hdrEl, "DIBAYAR") + kartu + vch + poin;
                    hdrSubtotalApi = GetJsonDec(hdrEl, "subtotalItems");
                    hdrDiskonNominalApi = GetJsonDec(hdrEl, "diskonNominal");
                    hdrTotalDibayarAllApi = GetJsonDec(hdrEl, "totalDibayarAll");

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

                    if (kreditPokok <= 0 && totalKredit > 0) kreditPokok = Math.Max(0, totalKredit - adminNilai);
                    HasCreditBreakdown = true;
                    HasPiutangLalu = piutangLalu > 0;
                    DetailPiutangLalu = FormatRp(piutangLalu);
                    DetailKreditPokok = FormatRp(kreditPokok);
                    HasJenisJatuhTempo = !string.IsNullOrWhiteSpace(jnsJth);
                    DetailJenisJatuhTempo = jnsJth;
                    HasJatuhTempoInduk = !string.IsNullOrWhiteSpace(tglJth);
                    DetailJatuhTempoInduk = tglJth;
                    HasBiayaAdminKredit = adminPersen > 0 || adminNilai > 0;
                    DetailBiayaAdminKredit = adminPersen > 0
                        ? $"{adminPersen:0.##}% · {FormatRp(adminNilai)}"
                        : FormatRp(adminNilai);
                    decimal maxAllowedPaid = Math.Max(0m, totalKredit + dendaCicilan - potCicilan - sisaPiutang);
                    decimal effSudahDibayar = Math.Min(hdrSudahDibayarCicilan, maxAllowedPaid);
                    DetailTotalKredit = FormatRp(totalKredit);
                    HasPotonganCicilan = potCicilan > 0;
                    DetailPotonganCicilan = $"-{FormatRp(potCicilan)}";
                    HasDendaCicilan = dendaCicilan > 0;
                    DetailDendaCicilan = $"+{FormatRp(dendaCicilan)}";
                    DetailSudahDibayarKredit = FormatRp(effSudahDibayar);
                    DetailSisaPiutang = FormatRp(sisaPiutang);
                    DetailStatus = sisaPiutang > 0 ? "Piutang" : "Lunas";
                    DetailCanPay = sisaPiutang > 0 && CanPayReceivables;
                }

                decimal itemsSubtotalSum = 0m;
                if ((res.Data.Fields.TryGetValue("details", out var listEl) || res.Data.Fields.TryGetValue("items", out listEl)) && listEl.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    foreach (var it in listEl.EnumerateArray())
                    {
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
                        DetailItems.Add(new DetailLineItem(
                            string.IsNullOrWhiteSpace(nm) ? "-" : nm,
                            $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}{retNote}",
                            $"Rp {sub.ToString("N0", IdCulture)}"));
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
                        : (hdrDpPaid + hdrSudahDibayarCicilan);

                    DetailSubtotal = FormatRp(subtotal);
                    DetailDiskon = diskonNom > 0 ? $"-{FormatRp(diskonNom)}" : "Rp 0";
                    DetailBiayaLain = FormatRp(hdrBiayaLain + hdrAdminKartu + hdrAdminKredit);
                    DetailTotal = FormatRp(hdrTotal);
                    DetailDibayarLabel = "Uang Muka (DP)";
                    DetailDibayar = FormatRp(hdrDpPaid);
                    ShowDetailKembalian = false;
                    DetailKembali = "Rp 0";
                }

                if (res.Data.Fields.TryGetValue("installments", out var instEl) && instEl.ValueKind == System.Text.Json.JsonValueKind.Array)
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

                        bool termCanPay = status != "Lunas" && sisa > 0 && CanPayReceivables;
                        DetailArInstallments.Add(new InstallmentScheduleItem(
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
                    HasDetailArInstallments = DetailArInstallments.Count > 0;
                    if (DetailArInstallments.Any(x => x.CanPay))
                        DetailCanPay = true;
                }
            }
            finally { IsDetailLoading = false; }
            return;
        }

        if (IsGiroTab)
        {
            DetailTitle = $"Bilyet Giro {row.RefCode}";
            DetailSubtitle = $"Status: {row.Col5}";
            DetailFields.Add(new("No. Bilyet Giro", row.RefCode ?? "-"));
            DetailFields.Add(new("Nominal BG", row.Col4));
            DetailFields.Add(new("Tgl Proses", EmptyDash(r.GetString("TGL_PROSES", "").Split('T')[0])));
            DetailFields.Add(new("Jatuh Tempo", row.Col1));
            DetailFields.Add(new("No. Referensi", EmptyDash(r.GetString("NOREF", ""))));
            DetailFields.Add(new("Petugas", EmptyDash(r.GetString("NAMA_KARYAWAN", r.GetString("KODE_KARYAWAN", "")))));
            DetailFields.Add(new("Keterangan", EmptyDash(r.GetString("KETERANGAN", ""))));
        }
    }

    // ==================== MUTATIONS ====================

    public async Task<bool> SavePettyCashAsync(PettyCashRequest req)
    {
        var res = await _apiClient.PostAsync("/api/cash/petty-cash", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencatat kas."; return false; }
        StatusMessage = $"Transaksi kas [{req.Kelompok}] berhasil dicatat.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> UpdatePettyCashAsync(long tid, PettyCashUpdateRequestDto req)
    {
        var res = await _apiClient.UpdatePettyCashAsync(tid, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal memperbarui transaksi kas."; return false; }
        StatusMessage = "Transaksi kas diperbarui & saldo dihitung ulang.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeletePettyCashAsync(long tid, string alasan)
    {
        var res = await _apiClient.DeletePettyCashAsync(tid, alasan);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus transaksi kas."; return false; }
        StatusMessage = "Transaksi kas dihapus, saldo dihitung ulang & tercatat di Audit Log.";
        SelectedRow = null;
        await LoadAsync();
        return true;
    }

    public async Task<bool> TransferCashAsync(CashTransferRequestDto req)
    {
        var res = await _apiClient.TransferCashAsync(req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal memproses mutasi kas."; return false; }
        StatusMessage = $"Mutasi kas {req.FromKelompok} -> {req.ToKelompok} ({FormatRp(req.Nominal)}) berhasil.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> OpenShiftAsync(decimal saldoAwal, string? catatan)
    {
        var res = await _apiClient.OpenDepositAsync(new OpenShiftRequestDto { SaldoAwal = saldoAwal, Keterangan = catatan });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membuka shift kasir."; return false; }
        StatusMessage = $"Shift baru dibuka dengan saldo awal {FormatRp(saldoAwal)}.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveDepositAsync(SetoranKasirRequest req)
    {
        var res = await _apiClient.PostAsync("/api/cash/deposits", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan setoran kasir."; return false; }
        StatusMessage = "Setoran kasir berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveGiroAsync(GiroRequest req)
    {
        var res = await _apiClient.PostAsync("/api/purchasing/giro", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan bilyet giro."; return false; }
        StatusMessage = $"Bilyet Giro '{req.NoBg}' berhasil ditambahkan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> UpdateGiroAsync(string noBg, decimal nominal, DateTime jatuhTempo, string? noRef, string? ket)
    {
        var res = await _apiClient.PutAsync($"/api/purchasing/giro/{Uri.EscapeDataString(noBg)}", new
        {
            jmlBg = nominal,
            jatuhTempo,
            noRef,
            keterangan = ket
        });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mengubah bilyet giro."; return false; }
        StatusMessage = $"Bilyet Giro '{noBg}' berhasil diperbarui.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> ClearGiroAsync(string noBg, GiroClearRequestDto req)
    {
        var res = await _apiClient.ClearGiroAsync(noBg, req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mencairkan bilyet giro."; return false; }
        StatusMessage = req.AutoPostToCashBook
            ? $"Bilyet Giro '{noBg}' dicairkan & dicatat sebagai Kas Keluar ({req.CashBookGroup})."
            : $"Bilyet Giro '{noBg}' ditandai sudah cair.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteGiroAsync(string noBg)
    {
        var res = await _apiClient.DeleteAsync($"/api/purchasing/giro/{Uri.EscapeDataString(noBg)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus bilyet giro."; return false; }
        StatusMessage = $"Bilyet Giro '{noBg}' dihapus.";
        SelectedRow = null;
        await LoadAsync();
        return true;
    }

    public async Task<List<FilterOption>> LoadSuppliersAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/master/suppliers");
        var list = new List<FilterOption>();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                var kd = r.GetString("KODE_PEMASOK", r.GetString("kodePemasok", ""));
                if (string.IsNullOrWhiteSpace(kd)) continue;
                var nm = r.GetString("NAMA_PEMASOK", r.GetString("namaPemasok", kd));
                list.Add(new FilterOption(kd, $"{kd} - {nm}"));
            }
        }
        return list;
    }

    public async Task<List<FilterOption>> LoadCustomersAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/master/customers");
        var list = new List<FilterOption>();
        if (res.Success && res.Data is not null)
        {
            foreach (var r in res.Data)
            {
                var kd = r.GetString("KODE_PELANGGAN", r.GetString("kodePelanggan", ""));
                if (string.IsNullOrWhiteSpace(kd)) continue;
                var nm = r.GetString("NAMA_PELANGGAN", r.GetString("namaPelanggan", kd));
                list.Add(new FilterOption(kd, $"{kd} - {nm}"));
            }
        }
        return list;
    }

    public string BuildCurrentTabCsv()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"\"{Col1Header}\",\"{Col2Header}\",\"{Col3Header}\",\"{Col4Header}\",\"{Col5Header}\"");
        foreach (var r in Rows)
        {
            static string Esc(string s) => $"\"{(s ?? "").Replace("\"", "\"\"")}\"";
            sb.AppendLine($"{Esc(r.Col1)},{Esc(r.Col2)},{Esc(r.Col3)},{Esc(r.Col4)},{Esc(r.Col5)}");
        }
        return sb.ToString();
    }

    private static string FormatRp(decimal v) => $"Rp {v.ToString("N0", IdCulture)}";
    private static string EmptyDash(string? s) => string.IsNullOrWhiteSpace(s) ? "-" : s.Trim();
    private static bool TryParseDate(string? s, out DateTime dt) =>
        DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt);
    private static decimal GetDec(DataRowItem r, params string[] keys)
    {
        foreach (var k in keys)
        {
            var v = r.GetDecimal(k);
            if (v != 0m) return v;
        }
        return 0m;
    }
    private static bool GetBool(DataRowItem r, string key)
    {
        var s = r.GetString(key, "");
        return s.Equals("true", StringComparison.OrdinalIgnoreCase) || s == "1";
    }
    private static string GetJsonStr(System.Text.Json.JsonElement el, string prop)
    {
        if (el.ValueKind != System.Text.Json.JsonValueKind.Object) return string.Empty;
        foreach (var p in el.EnumerateObject())
        {
            if (p.Name.Equals(prop, StringComparison.OrdinalIgnoreCase))
                return p.Value.ValueKind == System.Text.Json.JsonValueKind.Null ? string.Empty : p.Value.ToString().Trim();
        }
        return string.Empty;
    }
    private static decimal GetJsonDec(System.Text.Json.JsonElement el, string prop)
    {
        if (el.ValueKind != System.Text.Json.JsonValueKind.Object) return 0m;
        foreach (var p in el.EnumerateObject())
        {
            if (p.Name.Equals(prop, StringComparison.OrdinalIgnoreCase))
            {
                if (p.Value.ValueKind == System.Text.Json.JsonValueKind.Number && p.Value.TryGetDecimal(out var d)) return d;
                if (p.Value.ValueKind == System.Text.Json.JsonValueKind.String && decimal.TryParse(p.Value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var ds)) return ds;
                return 0m;
            }
        }
        return 0m;
    }
}
