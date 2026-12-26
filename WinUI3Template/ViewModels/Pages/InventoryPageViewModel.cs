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
using WinUI3Template.Models;

namespace WinUI3Template.ViewModels.Pages;

public sealed record InventoryRowModel(string Col1, string Col2, string Col3, string Col4, string Col5, string Kind = "", string Key = "");

public partial class InventoryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private string _searchOrCode = string.Empty;

    [ObservableProperty]
    private string _warehouseCode = string.Empty;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private ApiErrorKind _errorKind = ApiErrorKind.None;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private IncrementalLoadingCollection<InventoryRowModel>? _rows;

    [ObservableProperty]
    private InventoryRowModel? _selectedRow;

    [ObservableProperty] private string _sortColumn = "col2";
    [ObservableProperty] private bool _sortDescending;
    [ObservableProperty] private string _col1Header = "Kode";
    [ObservableProperty] private string _col2Header = "Nama Barang";
    [ObservableProperty] private string _col3Header = "Gudang";
    [ObservableProperty] private string _col4Header = "Stok Akhir";
    [ObservableProperty] private string _col5Header = "Satuan";

    public bool CanKartuStok => _sessionService.HasMenuAccess("MN0128");
    public bool CanOpname => _sessionService.HasMenuAccess("MN0047");
    public bool CanWarehouseMut => _sessionService.HasMenuAccess("MN0042");
    public bool CanBranchMut => _sessionService.HasMenuAccess("MN0043");
    public bool CanPromo => _sessionService.HasMenuAccess("MN0048");
    public bool CanVoucher => _sessionService.HasMenuAccess("MN0049");

    public bool CanAddInTab => SelectedTabIndex is 2 or 3 or 4;
    public bool CanReceiveSelectedBranch => SelectedTabIndex == 2 && SelectedRow is not null && !string.Equals(SelectedRow.Col5, "Diterima", StringComparison.OrdinalIgnoreCase);
    public bool CanEditSelectedPromoOrVoucher => SelectedTabIndex is 3 or 4 && SelectedRow is not null;

    partial void OnSelectedRowChanged(InventoryRowModel? value)
    {
        OnPropertyChanged(nameof(CanReceiveSelectedBranch));
        OnPropertyChanged(nameof(CanEditSelectedPromoOrVoucher));
    }

    private InventoryNavigationArgs? _pendingNavArgs;

    public InventoryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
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
        SelectedTabIndex = args.TabIndex;
        ApplyTabHeaders(args.TabIndex);
        await LoadAsync();
        return true;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        SelectedRow = null;
        OnPropertyChanged(nameof(CanAddInTab));
        SortColumn = value == 1 ? "col1" : "col2";
        SortDescending = value is 1 or 2 or 5 or 6;
        ApplyTabHeaders(value);
        _ = LoadAsync();
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        (Col1Header, Col2Header, Col3Header, Col4Header, Col5Header) = tabIndex switch
        {
            0 => ("Kode", "Nama Barang", "Gudang", "Stok Akhir", "Satuan"),
            1 => ("Tanggal", "No. Trans", "Periode", "Masuk / Keluar", "Saldo"),
            2 => ("No. Mutasi", "Tanggal", "Jenis", "Rute Cabang", "Status"),
            3 => ("Kode / Barang", "Detail", "Syarat / Periode", "Tipe", "Status"),
            4 => ("Kode Voucher", "Nilai", "Kuota", "Masa Berlaku", "Status"),
            5 => ("No. Trans", "Tanggal", "Petugas", "Keterangan", "Kode"),
            6 => ("Kode Mutasi", "Tanggal", "Asal -> Tujuan", "Petugas", "Catatan"),
            _ => ("Kode", "Keterangan", "Info", "Detail", "Status")
        };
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
            SortDescending = columnKey is "col4" or "col5" && SelectedTabIndex is 0 or 1;
        }
        await LoadAsync();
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
            switch (SelectedTabIndex)
            {
                case 0: await LoadGudangStockAsync(); break;
                case 1: await LoadKartuStokAsync(); break;
                case 2: await LoadBranchMutationsAsync(); break;
                case 3: await LoadPromosAsync(); break;
                case 4: await LoadVouchersAsync(); break;
                case 5: await LoadAdjustmentsHistoryAsync(); break;
                case 6: await LoadWarehouseMutationsHistoryAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadGudangStockAsync()
    {
        var gParam = string.IsNullOrWhiteSpace(WarehouseCode) ? "" : $"&gudang={Uri.EscapeDataString(WarehouseCode.Trim())}";
        var qParam = string.IsNullOrWhiteSpace(SearchOrCode) ? "" : $"&q={Uri.EscapeDataString(SearchOrCode.Trim())}";
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";

        var collection = new IncrementalLoadingCollection<InventoryRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/inventory/gudang-stock?page={page}&limit={limit}{gParam}{qParam}{sortParam}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat stok gudang.";
                return ([], false);
            }

            var list = new List<InventoryRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var kode = r.GetString("KODE_BARANG");
                var nama = r.GetString("NAMA_BARANG", kode);
                list.Add(new InventoryRowModel(
                    kode,
                    nama,
                    r.GetString("KODE_GUDANG", "UTAMA"),
                    r.GetDecimal("STOK_AKHIR").ToString("N2", IdCulture),
                    r.GetString("SATUAN", "PCS")));
            }
            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;
    }

    private async Task LoadKartuStokAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchOrCode))
        {
            Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>(([], false)), 25);
            StatusMessage = "Masukkan kode barang lalu tekan Enter untuk melihat Kartu Stok.";
            return;
        }

        var kode = Uri.EscapeDataString(SearchOrCode.Trim());
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";
        var collection = new IncrementalLoadingCollection<InventoryRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/inventory/kartu-stok/{kode}?page={page}&limit={limit}{sortParam}");
            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memuat kartu stok.";
                return ([], false);
            }

            var list = new List<InventoryRowModel>(res.Data.Count);
            foreach (var r in res.Data)
            {
                var masuk = r.GetDecimal("STOK_MASUK");
                if (masuk == 0) masuk = r.GetDecimal("MASUK");
                var keluar = r.GetDecimal("STOK_KELUAR");
                if (keluar == 0) keluar = r.GetDecimal("KELUAR");
                list.Add(new InventoryRowModel(
                    r.GetString("TGL_TRANS").Split('T')[0],
                    r.GetString("NOTRANS", r.GetString("NO_TRANS")),
                    r.GetString("KODE_PERIODE", r.GetString("JENIS_TRANS", "-")),
                    $"M: {masuk:N0} | K: {keluar:N0}",
                    $"Saldo: {r.GetDecimal("STOK_AKHIR"):N0}"));
            }
            return (list, res.Meta?.HasMore == true);
        }, pageSize: 25);

        await collection.LoadMoreItemsAsync(25);
        Rows = collection;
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
            list.Add(new InventoryRowModel(
                no,
                tgl.Split('T')[0],
                r.GetString("JENIS"),
                $"{r.GetString("CABANG_ASAL")} -> {r.GetString("CABANG_TUJUAN")}",
                st,
                "branch",
                no));
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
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
            _ => r => r.Col1
        };
        return NaturalSortHelper.Sort(list, selector, SortDescending);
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
                list.Add(new InventoryRowModel(kb, jns, $"{op} {jml}", "Diskon Jumlah", st, "qty", kb));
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
                list.Add(new InventoryRowModel(kd, jp, dt, "Promo Periode", st, "promo", kd));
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
                list.Add(new InventoryRowModel(kd, "Total Belanja", $"{op} Rp {nom}", "Promo Total", st, "total", kd));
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
                list.Add(new InventoryRowModel(kb, $"Bonus: {bonus}", $"{op} {jml}", "Promo Bonus", st, "bonus", kb));
            }
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    private async Task LoadAdjustmentsHistoryAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/adjustments");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat histori opname."; return; }

        var list = new List<InventoryRowModel>();
        foreach (var r in res.Data)
        {
            var no = r.GetString("NOTRANS");
            var ket = r.GetString("KETERANGAN");
            if (!Matches(no, ket)) continue;
            list.Add(new InventoryRowModel(no, r.GetString("TGL_TRANS").Split('T')[0], r.GetString("NAMA_KARYAWAN"), ket, r.GetString("KODE")));
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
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
            list.Add(new InventoryRowModel(km, r.GetString("TGL_MUTASI").Split('T')[0], $"{r.GetString("GUDANG_ASAL")} -> {r.GetString("GUDANG_TUJUAN")}", r.GetString("MUSER"), ket));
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
            list.Add(new InventoryRowModel(
                r.GetString("KODE_VOUCHER"),
                $"Rp {r.GetDecimal("NILAI").ToString("N0", IdCulture)}",
                $"Kuota: {r.GetInt("JML")}",
                $"{r.GetString("TGL_MULAI").Split('T')[0]} s/d {r.GetString("TGL_AKHIR").Split('T')[0]}",
                r.GetInt("STATUS") == 1 ? "Aktif" : "Nonaktif"));
        }
        list = SortInventoryRows(list);
        Rows = new IncrementalLoadingCollection<InventoryRowModel>((_, _) => Task.FromResult<(IReadOnlyList<InventoryRowModel>, bool)>((list, false)), 100);
        await Rows.LoadMoreItemsAsync(100);
    }

    private bool Matches(string a, string b)
    {
        if (string.IsNullOrWhiteSpace(SearchOrCode)) return true;
        var q = SearchOrCode.Trim();
        return a.Contains(q, StringComparison.OrdinalIgnoreCase) || b.Contains(q, StringComparison.OrdinalIgnoreCase);
    }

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

