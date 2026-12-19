using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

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

    // Panel Detail Transaksi (lengkap seperti struk)
    [ObservableProperty] private bool _isDetailOpen;
    [ObservableProperty] private string _detailNotrans = string.Empty;
    [ObservableProperty] private string _detailTanggal = string.Empty;
    [ObservableProperty] private string _detailKasir = string.Empty;
    [ObservableProperty] private string _detailPelanggan = string.Empty;
    [ObservableProperty] private string _detailMetode = string.Empty;
    [ObservableProperty] private string _detailSubtotal = "Rp 0";
    [ObservableProperty] private string _detailDiskon = "Rp 0";
    [ObservableProperty] private string _detailBiayaLain = "Rp 0";
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private string _detailDibayar = "Rp 0";
    [ObservableProperty] private string _detailKembali = "Rp 0";
    [ObservableProperty] private string _detailStatus = "Selesai";
    [ObservableProperty] private bool _detailCanPay;
    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending = true;
    private SalesRowModel? _selectedRow;

    [ObservableProperty]
    private IncrementalLoadingCollection<SalesRowModel>? _rows;
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];

    public bool CanSalesHistory => _sessionService.HasMenuAccess("MN0052");
    public bool CanSalesReturns => _sessionService.HasMenuAccess("MN0095");
    public bool CanReceivables => _sessionService.HasAnyMenuAccess("MN0054", "MN0013");
    public bool IsSalesHistoryTab => SelectedTabIndex is 0 or 1;

    public SalesPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        IsDetailOpen = false;
        SortColumn = "col2";
        SortDescending = true;
        OnPropertyChanged(nameof(IsSalesHistoryTab));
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

        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";

        var collection = new IncrementalLoadingCollection<SalesRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/pos/sales?from={from}&to={to}&page={page}&limit={limit}{qParam}{sortParam}");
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
                SubtitleText = $"Total {res.Meta.Total:N0} transaksi ({from} s/d {to})";
            }

            var list = new List<SalesRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var notrans = r.GetString("NOTRANS");
                var pelanggan = r.GetString("NAMA_PELANGGAN", r.GetString("KODE_PELANGGAN"));
                var cara = r.GetCaraBayar();
                var tot = r.GetTotalJual();
                var jam = r.GetString("JAM_TRANS", "");
                var tgl = r.GetString("TGL_TRANS").Split('T')[0];
                var waktu = string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam[..Math.Min(5, jam.Length)]}";

                list.Add(new SalesRowModel(
                    notrans,
                    waktu,
                    pelanggan,
                    cara,
                    $"Rp {tot.ToString("N0", IdCulture)}",
                    "-",
                    false,
                    r));
            }

            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;
    }

    private async Task LoadReturnsAsync()
    {
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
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
            list.Add(new SalesRowModel(
                notrans,
                r.GetString("TGL_TRANS").Split('T')[0],
                $"Ref: {refNo}",
                "Retur",
                $"Rp {tot.ToString("N0", IdCulture)}",
                "-",
                false,
                r));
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
        var res = await _apiClient.GetRowsAsync("/api/pos/receivables");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data piutang."; return; }

        decimal totalSaldo = 0;
        var list = new List<SalesRowModel>();
        foreach (var r in res.Data)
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

    public async Task OpenDetailAsync(SalesRowModel row)
    {
        _selectedRow = row;
        DetailNotrans = row.Notrans;
        DetailTanggal = row.Tanggal;
        DetailKasir = row.Raw.GetString("NAMA_KARYAWAN", "Kasir");
        DetailPelanggan = row.Pelanggan;
        DetailMetode = row.CaraBayar;
        DetailTotal = row.TotalText;
        DetailSubtotal = row.TotalText;
        DetailDiskon = "Rp 0";
        DetailBiayaLain = "Rp 0";
        DetailDibayar = row.TotalText;
        DetailKembali = "Rp 0";
        DetailStatus = row.CanPay ? "Piutang" : row.CaraBayar == "Retur" ? "Retur" : "Selesai";
        DetailCanPay = row.CanPay;
        DetailItems.Clear();
        IsDetailOpen = true;

        if (SelectedTabIndex is 0 or 1)
        {
            var res = await _apiClient.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(row.Notrans)}");
            if (res.Success && res.Data is not null)
            {
                if (res.Data.Fields.TryGetValue("header", out var hdrEl) && hdrEl.ValueKind == JsonValueKind.Object)
                {
                    var kasir = GetJsonStr(hdrEl, "NAMA_KARYAWAN");
                    if (!string.IsNullOrWhiteSpace(kasir)) DetailKasir = kasir;
                    var jam = GetJsonStr(hdrEl, "JAM_TRANS");
                    var tgl = GetJsonStr(hdrEl, "TGL_TRANS").Split('T')[0];
                    DetailTanggal = string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam}";
                    DetailMetode = GetJsonStr(hdrEl, "CARA_BAYAR");
                    if (string.IsNullOrWhiteSpace(DetailMetode)) DetailMetode = row.CaraBayar;

                    decimal total = GetJsonDec(hdrEl, "TOTAL_TRANS");
                    decimal pot = GetJsonDec(hdrEl, "POTONGAN") + GetJsonDec(hdrEl, "DISKON");
                    decimal biaya = GetJsonDec(hdrEl, "BIAYA_LAIN");
                    decimal dibayar = GetJsonDec(hdrEl, "DIBAYAR");
                    if (dibayar == 0) dibayar = GetJsonDec(hdrEl, "JML_BAYAR");
                    decimal subtotal = total + pot - biaya;
                    decimal kembali = Math.Max(0, dibayar - total);

                    DetailSubtotal = $"Rp {subtotal.ToString("N0", IdCulture)}";
                    DetailDiskon = pot > 0 ? $"-Rp {pot.ToString("N0", IdCulture)}" : "Rp 0";
                    DetailBiayaLain = $"Rp {biaya.ToString("N0", IdCulture)}";
                    DetailTotal = $"Rp {total.ToString("N0", IdCulture)}";
                    DetailDibayar = $"Rp {dibayar.ToString("N0", IdCulture)}";
                    DetailKembali = $"Rp {kembali.ToString("N0", IdCulture)}";
                }

                JsonElement listEl = default;
                bool hasList = (res.Data.Fields.TryGetValue("details", out listEl) || res.Data.Fields.TryGetValue("items", out listEl))
                    && listEl.ValueKind == JsonValueKind.Array;

                if (hasList)
                {
                    foreach (var it in listEl.EnumerateArray())
                    {
                        var nm = GetJsonStr(it, "NAMA_BARANG");
                        var sat = GetJsonStr(it, "SATUAN_JUAL");
                        if (string.IsNullOrWhiteSpace(sat)) sat = GetJsonStr(it, "SATUAN");
                        decimal qty = GetJsonDec(it, "QTY");
                        if (qty == 0) qty = GetJsonDec(it, "QTY_JUAL");
                        decimal hrg = GetJsonDec(it, "HRG_JUAL");
                        decimal sub = GetJsonDec(it, "SUBTOTAL");
                        if (sub == 0) sub = qty * hrg;
                        DetailItems.Add(new DetailLineItem(
                            string.IsNullOrWhiteSpace(nm) ? "-" : nm,
                            $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}",
                            $"Rp {sub.ToString("N0", IdCulture)}"));
                    }
                }
            }
        }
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
