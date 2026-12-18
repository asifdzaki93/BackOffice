using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.ViewModels.Pages;

public sealed record InventoryRowModel(string Col1, string Col2, string Col3, string Col4, string Col5);

public partial class InventoryPageViewModel : ObservableRecipient
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private string _searchOrCode = string.Empty;

    [ObservableProperty]
    private string _warehouseCode = "GD01";

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private ApiErrorKind _errorKind = ApiErrorKind.None;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    public ObservableCollection<InventoryRowModel> Rows { get; } = [];

    public bool CanKartuStok => _sessionService.HasMenuAccess("MN0128");
    public bool CanOpname => _sessionService.HasMenuAccess("MN0047");
    public bool CanWarehouseMut => _sessionService.HasMenuAccess("MN0042");
    public bool CanBranchMut => _sessionService.HasMenuAccess("MN0043");
    public bool CanPromo => _sessionService.HasMenuAccess("MN0048");
    public bool CanVoucher => _sessionService.HasMenuAccess("MN0049");

    public bool CanAddInTab => SelectedTabIndex is 2 or 3 or 4;

    public InventoryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(CanAddInTab));
        _ = LoadAsync();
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
            Rows.Clear();
            switch (SelectedTabIndex)
            {
                case 0: await LoadGudangStockAsync(); break;
                case 1: await LoadKartuStokAsync(); break;
                case 2: await LoadBranchMutationsAsync(); break;
                case 3: await LoadPromosAsync(); break;
                case 4: await LoadVouchersAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadGudangStockAsync()
    {
        var qs = string.IsNullOrWhiteSpace(WarehouseCode) ? "" : $"?gudang={Uri.EscapeDataString(WarehouseCode.Trim())}";
        var res = await _apiClient.GetRowsAsync($"/api/inventory/gudang-stock{qs}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat stok gudang."; return; }

        foreach (var r in res.Data)
        {
            var kode = r.GetString("KODE_BARANG");
            var nama = r.GetString("NAMA_BARANG", kode);
            if (!Matches(kode, nama)) continue;

            Rows.Add(new InventoryRowModel(
                kode,
                nama,
                r.GetString("KODE_GUDANG"),
                r.GetDecimal("STOK_AKHIR").ToString("N2", IdCulture),
                r.GetString("SATUAN")));
        }
    }

    private async Task LoadKartuStokAsync()
    {
        if (string.IsNullOrWhiteSpace(SearchOrCode))
        {
            StatusMessage = "Masukkan kode barang lalu tekan Enter untuk melihat Kartu Stok.";
            return;
        }

        var res = await _apiClient.GetRowsAsync($"/api/inventory/kartu-stok/{Uri.EscapeDataString(SearchOrCode.Trim())}?limit=100");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat kartu stok."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new InventoryRowModel(
                r.GetString("TGL_TRANS").Split('T')[0],
                r.GetString("NO_TRANS"),
                r.GetString("JENIS_TRANS"),
                $"M: {r.GetDecimal("MASUK")} | K: {r.GetDecimal("KELUAR")}",
                $"Saldo: {r.GetDecimal("STOK_AKHIR")}"));
        }
    }

    private async Task LoadBranchMutationsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/branch-mutations");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat mutasi cabang."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new InventoryRowModel(
                r.GetString("NOTRANS"),
                r.GetString("TGL_TRANS").Split('T')[0],
                r.GetString("JENIS"),
                $"{r.GetString("CABANG_ASAL")} -> {r.GetString("CABANG_TUJUAN")}",
                r.GetString("CATATAN")));
        }
    }

    private async Task LoadPromosAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/promos");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat daftar promo."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new InventoryRowModel(
                r.GetString("KODE_BARANG"),
                r.GetString("JENIS_DISKON"),
                $"{r.GetString("OPERATOR")} {r.GetDecimal("JUMLAH")}",
                $"{r.GetString("DARI_TGL").Split('T')[0]} s/d {r.GetString("SAMPAI_TGL").Split('T')[0]}",
                r.GetInt("STATUS") == 1 ? "Aktif" : "Nonaktif"));
        }
    }

    private async Task LoadVouchersAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/inventory/vouchers");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat daftar voucher."; return; }

        foreach (var r in res.Data)
        {
            Rows.Add(new InventoryRowModel(
                r.GetString("KODE_VOUCHER"),
                $"Rp {r.GetDecimal("NILAI").ToString("N0", IdCulture)}",
                $"Kuota: {r.GetInt("JML")}",
                $"{r.GetString("TGL_MULAI").Split('T')[0]} s/d {r.GetString("TGL_AKHIR").Split('T')[0]}",
                r.GetInt("STATUS") == 1 ? "Aktif" : "Nonaktif"));
        }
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

    public async Task<bool> SavePromoQtyAsync(PromoQtyRequest req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/promos/qty", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan promo."; return false; }
        StatusMessage = "Aturan promo berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> SaveVoucherAsync(VoucherRequest req)
    {
        var res = await _apiClient.PostAsync("/api/inventory/vouchers", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan voucher."; return false; }
        StatusMessage = $"Voucher {req.KodeVoucher} disimpan.";
        await LoadAsync();
        return true;
    }
}

