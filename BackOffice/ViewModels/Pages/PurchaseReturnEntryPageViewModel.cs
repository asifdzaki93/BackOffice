using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Contracts.ViewModels;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record PurchaseReturnEntryNavArgs(string? RefPurchaseNo = null);

public partial class PurchaseReturnLineVm : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly Action? _onChanged;

    [ObservableProperty] private int _index;
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _satuan = "PCS";
    [ObservableProperty] private decimal _stokAkhir;
    [ObservableProperty] private decimal _maxQty;
    [ObservableProperty] private decimal _qtyRetur;
    [ObservableProperty] private decimal _hargaBeli;
    [ObservableProperty] private decimal _discPercent;
    [ObservableProperty] private bool _isSelected = true;

    public string IndexText => Index.ToString();
    public string MaxQtyText => MaxQty.ToString("0.##", IdCulture);
    public double MaxQtyDouble => (double)MaxQty;
    public string StokText => StokAkhir.ToString("0.##", IdCulture);
    public string HargaBeliText => $"Rp {HargaBeli.ToString("N0", IdCulture)}";
    public decimal Subtotal => IsSelected ? Math.Max(0m, QtyRetur * HargaBeli * (1m - Math.Clamp(DiscPercent, 0m, 100m) / 100m)) : 0m;
    public string SubtotalText => $"Rp {Subtotal.ToString("N0", IdCulture)}";

    public double QtyReturDouble
    {
        get => (double)QtyRetur;
        set { if (!double.IsNaN(value)) QtyRetur = Math.Clamp((decimal)value, 0m, MaxQty); }
    }

    public PurchaseReturnLineVm(Action? onChanged = null) => _onChanged = onChanged;

    partial void OnQtyReturChanged(decimal value)
    {
        OnPropertyChanged(nameof(QtyReturDouble));
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalText));
        _onChanged?.Invoke();
    }

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalText));
        _onChanged?.Invoke();
    }

    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(IndexText));
    partial void OnMaxQtyChanged(decimal value)
    {
        OnPropertyChanged(nameof(MaxQtyText));
        OnPropertyChanged(nameof(MaxQtyDouble));
    }
    partial void OnHargaBeliChanged(decimal value) => OnPropertyChanged(nameof(HargaBeliText));
}

public partial class PurchaseReturnEntryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private string? _pendingRefNo;

    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<PurchaseReturnLineVm> Lines { get; } = [];
    public IReadOnlyList<string> SettlementMethods { get; } = ["Potong Hutang", "Tunai", "Transfer", "Tukar Barang"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    [ObservableProperty] private string _refNotrans = string.Empty;
    [ObservableProperty] private string _supplierName = "-";
    [ObservableProperty] private DateTimeOffset _tglRetur = DateTimeOffset.Now;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private string _metodePenyelesaian = "Potong Hutang";
    [ObservableProperty] private string _keterangan = "Retur Pembelian";

    [ObservableProperty] private decimal _totalRetur;
    [ObservableProperty] private int _jmlJenis;
    [ObservableProperty] private decimal _jmlItem;

    public bool IsNotBusy => !IsBusy;
    public bool HasLines => Lines.Count > 0;
    public bool IsEmpty => Lines.Count == 0;
    public string TotalReturText => $"Rp {TotalRetur.ToString("N0", IdCulture)}";
    public string SummaryText => $"{JmlJenis} Jenis · {JmlItem:0.##} Item";
    public IKasirApiClient ApiClient => _apiClient;

    public PurchaseReturnEntryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is PurchaseReturnEntryNavArgs args && !string.IsNullOrWhiteSpace(args.RefPurchaseNo))
            _pendingRefNo = args.RefPurchaseNo.Trim();
        else if (parameter is string s && !string.IsNullOrWhiteSpace(s))
            _pendingRefNo = s.Trim();
    }

    public void OnNavigatedFrom() { }

    public async Task InitializeAsync()
    {
        if (Warehouses.Count == 0)
        {
            var whRes = await _apiClient.GetRowsAsync("/api/master/warehouses");
            if (whRes.Success && whRes.Data is not null)
            {
                foreach (var r in whRes.Data)
                {
                    var kd = r.GetString("KODE_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeGudang", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = r.GetString("NAMA_GUDANG", "");
                    if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaGudang", kd);
                    Warehouses.Add(new FilterOption(kd, nm));
                }
            }
            if (Warehouses.Count == 0) Warehouses.Add(new FilterOption("GD01", "Gudang Utama"));
            SelectedWarehouse = Warehouses[0];
        }

        if (!string.IsNullOrWhiteSpace(_pendingRefNo))
        {
            var refNo = _pendingRefNo;
            _pendingRefNo = null;
            await LoadPurchaseInvoiceAsync(refNo);
        }
    }

    public async Task<bool> LoadPurchaseInvoiceAsync(string notrans)
    {
        if (string.IsNullOrWhiteSpace(notrans)) return false;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(notrans.Trim())}");
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? $"Faktur pembelian '{notrans}' tidak ditemukan.";
                return false;
            }

            RefNotrans = notrans.Trim();
            if (res.Data.Fields.TryGetValue("header", out var hdr) && hdr.ValueKind == JsonValueKind.Object)
            {
                SupplierName = GetJsonStr(hdr, "NAMA_PEMASOK", "namaPemasok", "KODE_PEMASOK", "kodePemasok");
                if (string.IsNullOrWhiteSpace(SupplierName)) SupplierName = "-";
            }

            Lines.Clear();
            if (res.Data.Fields.TryGetValue("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                int idx = 1;
                foreach (var it in arr.EnumerateArray())
                {
                    var kd = GetJsonStr(it, "KODE_BARANG", "kodeBarang");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = GetJsonStr(it, "NAMA_BARANG", "namaBarang");
                    if (string.IsNullOrWhiteSpace(nm)) nm = kd;
                    var sat = GetJsonStr(it, "SATUAN", "satuan");
                    if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
                    var qty = GetJsonDec(it, "QTY", "qty");
                    if (qty <= 0m) qty = GetJsonDec(it, "QTY_BELI", "qtyBeli");
                    var hrg = GetJsonDec(it, "HRG_BELI", "hrgBeli");
                    var stok = GetJsonDec(it, "STOK_AKHIR", "stokAkhir");
                    if (qty <= 0m) continue;

                    Lines.Add(new PurchaseReturnLineVm(RecalcTotals)
                    {
                        Index = idx++,
                        KodeBarang = kd,
                        NamaBarang = nm,
                        Satuan = sat,
                        MaxQty = qty,
                        QtyRetur = 0m,
                        HargaBeli = hrg,
                        StokAkhir = stok,
                        IsSelected = false
                    });
                }
            }

            OnPropertyChanged(nameof(HasLines));
            OnPropertyChanged(nameof(IsEmpty));
            RecalcTotals();
            StatusMessage = $"Faktur {RefNotrans} dimuat ({Lines.Count} item). Isi kolom Qty Retur untuk barang yang dikembalikan.";
            return true;
        }
        finally { IsBusy = false; }
    }

    public void RecalcTotals()
    {
        var active = Lines.Where(l => l.IsSelected && l.QtyRetur > 0m).ToList();
        JmlJenis = active.Count;
        JmlItem = active.Sum(l => l.QtyRetur);
        TotalRetur = active.Sum(l => l.Subtotal);
        OnPropertyChanged(nameof(TotalReturText));
        OnPropertyChanged(nameof(SummaryText));
    }

    [RelayCommand]
    public void Clear()
    {
        RefNotrans = string.Empty;
        SupplierName = "-";
        Lines.Clear();
        Keterangan = "Retur Pembelian";
        ErrorMessage = null;
        StatusMessage = null;
        OnPropertyChanged(nameof(HasLines));
        OnPropertyChanged(nameof(IsEmpty));
        RecalcTotals();
    }

    public async Task<(bool Success, string? Notrans, string? Error)> SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(RefNotrans))
            return (false, null, ErrorMessage = "Pilih faktur pembelian asal terlebih dahulu.");

        var toReturn = Lines.Where(l => l.IsSelected && l.QtyRetur > 0m).ToList();
        if (toReturn.Count == 0)
            return (false, null, ErrorMessage = "Centang dan isi Qty Retur (> 0) minimal 1 barang.");

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var req = new PurchaseReturnRequest
            {
                NoRefPembelian = RefNotrans,
                KodeGudang = SelectedWarehouse?.Kode ?? "GD01",
                MetodePenyelesaian = MetodePenyelesaian,
                TglRetur = TglRetur.Date,
                Keterangan = string.IsNullOrWhiteSpace(Keterangan) ? $"Retur faktur {RefNotrans}" : Keterangan.Trim(),
                Items = toReturn.Select(l => new QtyItemRequest { KodeBarang = l.KodeBarang, Qty = l.QtyRetur }).ToList()
            };
            var res = await _apiClient.PostAsync("/api/purchasing/returns", req);
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menyimpan retur pembelian.";
                return (false, null, ErrorMessage);
            }
            string? notrans = null;
            if (res.Data is JsonElement je && je.ValueKind == JsonValueKind.Object)
            {
                notrans = GetJsonStr(je, "notrans", "returnNo");
                if (string.IsNullOrWhiteSpace(notrans)) notrans = null;
            }
            return (true, notrans, null);
        }
        finally { IsBusy = false; }
    }

    private static string GetJsonStr(JsonElement obj, params string[] keys)
    {
        foreach (var p in obj.EnumerateObject())
            foreach (var k in keys)
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                    return p.Value.ValueKind == JsonValueKind.String ? (p.Value.GetString()?.Trim() ?? "") : (p.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? "" : p.Value.ToString());
        return string.Empty;
    }

    private static decimal GetJsonDec(JsonElement obj, params string[] keys)
    {
        foreach (var p in obj.EnumerateObject())
            foreach (var k in keys)
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                    return p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDecimal(out var d) ? d : (decimal.TryParse(p.Value.ToString(), out var pd) ? pd : 0m);
        return 0m;
    }
}

