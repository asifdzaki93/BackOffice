using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.ViewModels.Pages;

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

public partial class SalesPageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-6);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty] private string _searchQuery = string.Empty;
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
    [ObservableProperty] private string _detailPelanggan = string.Empty;
    [ObservableProperty] private string _detailMetode = string.Empty;
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private string _detailStatus = "Selesai";
    [ObservableProperty] private bool _detailCanPay;
    private SalesRowModel? _selectedRow;

    [ObservableProperty]
    private IncrementalLoadingCollection<SalesRowModel>? _rows;
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];

    public bool CanSalesHistory => _sessionService.HasMenuAccess("MN0052");
    public bool CanSalesReturns => _sessionService.HasMenuAccess("MN0095");
    public bool CanReceivables => _sessionService.HasAnyMenuAccess("MN0054", "MN0013");
    public bool IsSalesHistoryTab => SelectedTabIndex == 0;

    public SalesPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        IsDetailOpen = false;
        OnPropertyChanged(nameof(IsSalesHistoryTab));
        _ = LoadAsync();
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
            switch (SelectedTabIndex)
            {
                case 0: await LoadSalesAsync(); break;
                case 1: await LoadReturnsAsync(); break;
                case 2: await LoadReceivablesAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadSalesAsync()
    {
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
        var qParam = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"&q={Uri.EscapeDataString(SearchQuery.Trim())}";

        decimal totalAll = 0, totalTunai = 0, totalNonTunai = 0, totalKredit = 0;
        int cntAll = 0, cntTunai = 0, cntNonTunai = 0, cntKredit = 0;

        var dashRes = await _apiClient.GetDashboardAsync(FromDate.Date, ToDate.Date);
        if (dashRes.Success && dashRes.Data is not null)
        {
            KpiTotalText = $"Rp {dashRes.Data.OmzetHariIni.ToString("N0", IdCulture)}";
            KpiTotalSub = $"{dashRes.Data.TotalTransaksiHariIni:N0} transaksi";
            KpiPiutangText = $"Rp {dashRes.Data.TotalPiutang.ToString("N0", IdCulture)}";
        }

        var collection = new IncrementalLoadingCollection<SalesRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/pos/sales?from={from}&to={to}&page={page}&limit={limit}{qParam}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat riwayat penjualan.";
                return ([], false);
            }

            var list = new List<SalesRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var notrans = r.GetString("NOTRANS");
                var pelanggan = r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"));
                var cara = r.GetCaraBayar();
                var tot = r.GetTotalJual();
                totalAll += tot; cntAll++;
                if (cara.Contains("Tunai", StringComparison.OrdinalIgnoreCase)) { totalTunai += tot; cntTunai++; }
                else if (cara.Contains("Kredit", StringComparison.OrdinalIgnoreCase)) { totalKredit += tot; cntKredit++; }
                else { totalNonTunai += tot; cntNonTunai++; }

                list.Add(new SalesRowModel(
                    notrans,
                    r.GetString("TGL_TRANS").Split('T')[0],
                    pelanggan,
                    cara,
                    $"Rp {tot.ToString("N0", IdCulture)}",
                    "-",
                    false,
                    r));
            }

            KpiTunaiText = $"Rp {totalTunai.ToString("N0", IdCulture)}";
            KpiTunaiSub = $"{cntTunai} transaksi (dimuat)";
            KpiNonTunaiText = $"Rp {totalNonTunai.ToString("N0", IdCulture)}";
            KpiNonTunaiSub = $"{cntNonTunai} transaksi (dimuat)";
            KpiPiutangSub = $"{res.Meta?.Total ?? cntAll} total struk";
            SubtitleText = $"Menampilkan bertahap ({res.Meta?.Total ?? list.Count} transaksi)";
            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;
    }

    private async Task LoadReturnsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/reports/returns/sales");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat retur penjualan."; return; }

        var list = new List<SalesRowModel>();
        foreach (var r in res.Data.Take(50))
        {
            var notrans = r.GetString("NOTRANS");
            var refNo = r.GetString("NOREF");
            if (!MatchesQuery(notrans, refNo)) continue;

            list.Add(new SalesRowModel(
                notrans,
                r.GetString("TGL_TRANS").Split('T')[0],
                $"Ref: {refNo}",
                "Retur",
                $"Rp {r.GetTotalJual().ToString("N0", IdCulture)}",
                "-",
                false,
                r));
        }
        Rows = new IncrementalLoadingCollection<SalesRowModel>((_, _) => Task.FromResult<(IReadOnlyList<SalesRowModel>, bool)>((list, false)), 50);
        await Rows.LoadMoreItemsAsync(50);
        SubtitleText = $"Menampilkan {Rows.Count} retur penjualan";
    }

    private async Task LoadReceivablesAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/pos/receivables");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data piutang."; return; }

        decimal totalSaldo = 0;
        var list = new List<SalesRowModel>();
        foreach (var r in res.Data.Take(100))
        {
            var notrans = r.GetString("NOTRANS");
            var pelanggan = r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"));
            if (!MatchesQuery(notrans, pelanggan)) continue;

            var saldo = r.GetDecimal("JML_SALDO");
            totalSaldo += saldo;
            list.Add(new SalesRowModel(
                notrans,
                r.GetString("TGL_TRANS").Split('T')[0],
                pelanggan,
                "Kredit",
                $"Rp {r.GetTotalJual().ToString("N0", IdCulture)}",
                $"Rp {saldo.ToString("N0", IdCulture)}",
                saldo > 0 && _sessionService.HasMenuAccess("MN0013"),
                r));
        }

        Rows = new IncrementalLoadingCollection<SalesRowModel>((_, _) => Task.FromResult<(IReadOnlyList<SalesRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
        KpiPiutangText = $"Rp {totalSaldo.ToString("N0", IdCulture)}";
        KpiPiutangSub = $"{Rows.Count} tagihan";
        SubtitleText = $"Menampilkan {Rows.Count} piutang pelanggan";
    }

    public async Task OpenDetailAsync(SalesRowModel row)
    {
        _selectedRow = row;
        DetailNotrans = row.Notrans;
        DetailTanggal = row.Tanggal;
        DetailPelanggan = row.Pelanggan;
        DetailMetode = row.CaraBayar;
        DetailTotal = row.TotalText;
        DetailStatus = row.CanPay ? "Piutang" : row.CaraBayar == "Retur" ? "Retur" : "Selesai";
        DetailCanPay = row.CanPay;
        DetailItems.Clear();
        IsDetailOpen = true;

        if (SelectedTabIndex == 0)
        {
            var res = await _apiClient.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(row.Notrans)}");
            if (res.Success && res.Data is not null && res.Data.Fields.TryGetValue("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in itemsEl.EnumerateArray())
                {
                    var nm = it.TryGetProperty("NAMA_BARANG", out var np) ? np.GetString()?.Trim() ?? "-" : "-";
                    var qty = it.TryGetProperty("JML", out var qp) ? qp.GetDecimal() : 0m;
                    var hrg = it.TryGetProperty("HRG_JUAL", out var hp) ? hp.GetDecimal() : 0m;
                    var sub = it.TryGetProperty("SUBTOTAL", out var sp) ? sp.GetDecimal() : qty * hrg;
                    DetailItems.Add(new DetailLineItem(nm, $"{qty:N0} x Rp {hrg.ToString("N0", IdCulture)}", $"Rp {sub.ToString("N0", IdCulture)}"));
                }
            }
        }
    }

    public SalesRowModel? GetSelectedRow() => _selectedRow;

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
        StatusMessage = $"Cicilan piutang {notrans} berhasil dibayar.";
        IsDetailOpen = false;
        await LoadAsync();
        return true;
    }
}
