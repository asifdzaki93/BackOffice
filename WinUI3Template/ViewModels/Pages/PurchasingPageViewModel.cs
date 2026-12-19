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

public partial class PurchasingPageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty] private int _selectedTabIndex;
    [ObservableProperty] private DateTimeOffset _fromDate = DateTimeOffset.Now.AddDays(-29);
    [ObservableProperty] private DateTimeOffset _toDate = DateTimeOffset.Now;
    [ObservableProperty] private string _searchQuery = string.Empty;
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
    [ObservableProperty] private string _detailStatus = string.Empty;
    [ObservableProperty] private string _detailTotal = "Rp 0";
    [ObservableProperty] private bool _detailCanReceive;
    [ObservableProperty] private bool _detailCanPay;
    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending = true;
    private PurchasingRowModel? _selectedRow;

    [ObservableProperty]
    private IncrementalLoadingCollection<PurchasingRowModel>? _rows;
    public ObservableCollection<DetailLineItem> DetailItems { get; } = [];

    public bool CanReceiptsOrPo => _sessionService.HasAnyMenuAccess("MN0026", "MN0027", "MN0057");
    public bool CanPayables => _sessionService.HasAnyMenuAccess("MN0059", "MN0028");
    public bool CanReturns => _sessionService.HasMenuAccess("MN0031");
    public bool CanGiro => _sessionService.HasMenuAccess("MN0113");
    public bool CanAddInCurrentTab => SelectedTabIndex is 0 or 2 or 3;
    public bool IsDateFilterVisible => SelectedTabIndex is 0 or 2;

    public PurchasingPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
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
        OnPropertyChanged(nameof(CanAddInCurrentTab));
        OnPropertyChanged(nameof(IsDateFilterVisible));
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
            switch (SelectedTabIndex)
            {
                case 0: await LoadReceiptsAsync(); break;
                case 1: await LoadPayablesAsync(); break;
                case 2: await LoadReturnsAsync(); break;
                case 3: await LoadGirosAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadReceiptsAsync()
    {
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
        var qParam = string.IsNullOrWhiteSpace(SearchQuery) ? "" : $"&q={Uri.EscapeDataString(SearchQuery.Trim())}";

        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";

        var collection = new IncrementalLoadingCollection<PurchasingRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/purchasing/receipts?from={from}&to={to}&page={page}&limit={limit}{qParam}{sortParam}");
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
                SubtitleText = $"Total {res.Meta.Total:N0} transaksi ({from} s/d {to})";
            }

            var list = new List<PurchasingRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var no = r.GetString("NOTRANS");
                var sup = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
                var statusBeli = r.GetInt("STATUS_BELI");
                var tot = r.GetDecimal("TOTAL_TRANS");
                if (tot == 0) tot = r.GetDecimal("JML_BAYAR");

                list.Add(new PurchasingRowModel(
                    no,
                    r.GetString("TGL_TRANS").Split('T')[0],
                    sup,
                    r.GetString("CARA_BAYAR"),
                    $"Rp {tot.ToString("N0", IdCulture)}",
                    statusBeli == 0 ? "Order (PO)" : "Diterima",
                    statusBeli == 0 && _sessionService.HasMenuAccess("MN0027"),
                    false,
                    r));
            }

            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;
    }

    private async Task LoadPayablesAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/purchasing/payables");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat hutang."; return; }

        decimal sumSaldo = 0m;
        var list = new List<PurchasingRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var sup = r.GetString("NAMA_PEMASOK", r.GetString("KODE_PEMASOK"));
            if (!Matches(no, sup)) continue;

            var saldo = r.GetDecimal("JML_SALDO");
            sumSaldo += saldo;
            list.Add(new PurchasingRowModel(
                no,
                r.GetString("TGL_TRANS").Split('T')[0],
                sup,
                $"Total: Rp {r.GetDecimal("TOTAL_TRANS").ToString("N0", IdCulture)}",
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
        var from = FromDate.ToString("yyyy-MM-dd");
        var to = ToDate.ToString("yyyy-MM-dd");
        var res = await _apiClient.GetRowsAsync($"/api/reports/returns/purchases?from={from}&to={to}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat retur pembelian."; return; }

        var list = new List<PurchasingRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var refNo = r.GetString("NOREF");
            if (!Matches(no, refNo)) continue;

            list.Add(new PurchasingRowModel(
                no,
                r.GetString("TGL_TRANS").Split('T')[0],
                $"Ref: {refNo}",
                "Retur Beli",
                $"Rp {r.GetDecimal("TOTAL_TRANS").ToString("N0", IdCulture)}",
                "Selesai",
                false,
                false,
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

            list.Add(new PurchasingRowModel(
                no,
                r.GetString("JATUH_TEMPO").Split('T')[0],
                refNo,
                r.GetString("KETERANGAN"),
                $"Rp {r.GetDecimal("JML_BG").ToString("N0", IdCulture)}",
                "Giro",
                false,
                false,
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
        SubtitleText = $"Menampilkan bertahap ({list.Count:N0} bilyet giro)";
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
        _selectedRow = row;
        DetailNomor = row.Nomor;
        DetailTanggal = row.Tanggal;
        DetailPihak = row.Pihak;
        DetailStatus = row.StatusText;
        DetailTotal = row.TotalText;
        DetailCanReceive = row.CanReceivePo;
        DetailCanPay = row.CanPayDebt;
        DetailItems.Clear();
        IsDetailOpen = true;

        if (SelectedTabIndex == 0)
        {
            var res = await _apiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(row.Nomor)}");
            if (res.Success && res.Data is not null && res.Data.Fields.TryGetValue("items", out var itemsEl) && itemsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in itemsEl.EnumerateArray())
                {
                    var nm = it.TryGetProperty("NAMA_BARANG", out var np) ? np.GetString()?.Trim() ?? "-" : "-";
                    var sat = it.TryGetProperty("SATUAN_BELI", out var sbp) ? sbp.GetString()?.Trim() ?? "PCS"
                        : (it.TryGetProperty("SATUAN", out var sp2) ? sp2.GetString()?.Trim() ?? "PCS" : "PCS");
                    var qty = it.TryGetProperty("QTY", out var qp) && qp.ValueKind == JsonValueKind.Number ? qp.GetDecimal()
                        : (it.TryGetProperty("QTY_BELI", out var qbp) && qbp.ValueKind == JsonValueKind.Number ? qbp.GetDecimal() : 0m);
                    var hrg = it.TryGetProperty("HRG_BELI", out var hp) && hp.ValueKind == JsonValueKind.Number ? hp.GetDecimal() : 0m;
                    var sub = it.TryGetProperty("SUBTOTAL", out var sp) && sp.ValueKind == JsonValueKind.Number ? sp.GetDecimal() : qty * hrg;
                    DetailItems.Add(new DetailLineItem(nm, $"{qty:N0} {sat} x Rp {hrg.ToString("N0", IdCulture)}", $"Rp {sub.ToString("N0", IdCulture)}"));
                }
            }
        }
    }

    public PurchasingRowModel? GetSelectedRow() => _selectedRow;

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
}
