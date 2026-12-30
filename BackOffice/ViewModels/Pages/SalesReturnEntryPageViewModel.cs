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

public sealed record SalesReturnEntryNavArgs(string? RefSaleNo = null);

public partial class SalesReturnLineVm : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly Action? _onChanged;

    [ObservableProperty] private int _index;
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _satuan = "PCS";
    [ObservableProperty] private decimal _qtyTerjual;
    [ObservableProperty] private decimal _maxQty;
    [ObservableProperty] private decimal _qtyRetur;
    [ObservableProperty] private decimal _hargaJual;
    [ObservableProperty] private bool _isSelected;

    public string IndexText => Index.ToString();
    public string QtyTerjualText => QtyTerjual.ToString("0.##", IdCulture);
    public string MaxQtyText => MaxQty.ToString("0.##", IdCulture);
    public double MaxQtyDouble => (double)MaxQty;
    public string HargaJualText => $"Rp {HargaJual.ToString("N0", IdCulture)}";
    public decimal Subtotal => IsSelected ? Math.Max(0m, QtyRetur * HargaJual) : 0m;
    public string SubtotalText => $"Rp {Subtotal.ToString("N0", IdCulture)}";

    public double QtyReturDouble
    {
        get => (double)QtyRetur;
        set { if (!double.IsNaN(value)) QtyRetur = Math.Clamp((decimal)value, 0m, MaxQty); }
    }

    public SalesReturnLineVm(Action? onChanged = null) => _onChanged = onChanged;

    partial void OnQtyReturChanged(decimal value)
    {
        if (value > 0m && !IsSelected) IsSelected = true;
        OnPropertyChanged(nameof(QtyReturDouble));
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalText));
        _onChanged?.Invoke();
    }

    partial void OnIsSelectedChanged(bool value)
    {
        if (value && QtyRetur == 0m && MaxQty > 0m) QtyRetur = MaxQty;
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalText));
        _onChanged?.Invoke();
    }

    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(IndexText));
    partial void OnQtyTerjualChanged(decimal value) => OnPropertyChanged(nameof(QtyTerjualText));
    partial void OnMaxQtyChanged(decimal value)
    {
        OnPropertyChanged(nameof(MaxQtyText));
        OnPropertyChanged(nameof(MaxQtyDouble));
    }
    partial void OnHargaJualChanged(decimal value) => OnPropertyChanged(nameof(HargaJualText));
}

public partial class SalesReturnEntryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private string? _pendingRefNo;

    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<SalesReturnLineVm> Lines { get; } = [];
    public IReadOnlyList<string> RefundMethods { get; } = ["Tunai", "Tukar Barang", "Potong Piutang", "Saldo Pelanggan", "Transfer"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    [ObservableProperty] private string _refNotrans = string.Empty;
    [ObservableProperty] private string _saleDateText = "-";
    [ObservableProperty] private string _customerName = "-";
    [ObservableProperty] private string _cashierName = "-";
    [ObservableProperty] private string _saleTotalText = "Rp 0";
    [ObservableProperty] private DateTimeOffset _tglRetur = DateTimeOffset.Now;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private string _metodeRefund = "Tunai";
    [ObservableProperty] private string _keterangan = "Retur Penjualan";

    [ObservableProperty] private decimal _totalRetur;
    [ObservableProperty] private int _jmlJenis;
    [ObservableProperty] private decimal _jmlItem;

    public bool IsNotBusy => !IsBusy;
    public bool HasLines => Lines.Count > 0;
    public bool IsEmpty => Lines.Count == 0;
    public string TotalReturText => $"Rp {TotalRetur.ToString("N0", IdCulture)}";
    public string SummaryText => $"{JmlJenis} Jenis · {JmlItem:0.##} Item";
    public IKasirApiClient ApiClient => _apiClient;

    public SalesReturnEntryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is SalesReturnEntryNavArgs args && !string.IsNullOrWhiteSpace(args.RefSaleNo))
            _pendingRefNo = args.RefSaleNo.Trim();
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
            await LoadSaleInvoiceAsync(refNo);
        }
    }

    public async Task<bool> LoadSaleInvoiceAsync(string notrans)
    {
        if (string.IsNullOrWhiteSpace(notrans)) return false;
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        try
        {
            var res = await _apiClient.GetRowAsync($"/api/pos/sales/{Uri.EscapeDataString(notrans.Trim())}");
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? $"Nota penjualan '{notrans}' tidak ditemukan.";
                return false;
            }

            RefNotrans = notrans.Trim();
            if (res.Data.Fields.TryGetValue("header", out var hdr) && hdr.ValueKind == JsonValueKind.Object)
            {
                var tgl = GetJsonStr(hdr, "TGL_TRANS", "tglTrans").Split('T')[0];
                var jam = GetJsonStr(hdr, "JAM_TRANS", "jamTrans");
                SaleDateText = string.IsNullOrWhiteSpace(tgl) ? "-" : (string.IsNullOrWhiteSpace(jam) ? tgl : $"{tgl} {jam}");
                var pel = GetJsonStr(hdr, "NAMA_PELANGGAN", "namaPelanggan");
                CustomerName = string.IsNullOrWhiteSpace(pel) ? "Tunai" : pel;
                var kasir = GetJsonStr(hdr, "NAMA_KARYAWAN", "namaKaryawan");
                CashierName = string.IsNullOrWhiteSpace(kasir) ? "-" : kasir;
                var tot = GetJsonDec(hdr, "TOTAL_TRANS", "totalTrans");
                SaleTotalText = $"Rp {tot.ToString("N0", IdCulture)}";
            }

            Lines.Clear();
            if ((res.Data.Fields.TryGetValue("details", out var listEl) || res.Data.Fields.TryGetValue("items", out listEl))
                && listEl.ValueKind == JsonValueKind.Array)
            {
                int idx = 1;
                foreach (var it in listEl.EnumerateArray())
                {
                    var kd = GetJsonStr(it, "KODE_BARANG", "kodeBarang");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = GetJsonStr(it, "NAMA_BARANG", "namaBarang");
                    if (string.IsNullOrWhiteSpace(nm)) nm = kd;
                    var sat = GetJsonStr(it, "SATUAN_JUAL", "SATUAN", "satuan");
                    if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
                    var qty = GetJsonDec(it, "QTY", "QTY_JUAL", "qty");
                    var ret = GetJsonDec(it, "JML_RETUR", "jmlRetur");
                    var hrg = GetJsonDec(it, "HRG_JUAL", "hrgJual");
                    var sisa = qty - ret;
                    if (sisa <= 0m) continue;

                    Lines.Add(new SalesReturnLineVm(RecalcTotals)
                    {
                        Index = idx++,
                        KodeBarang = kd,
                        NamaBarang = nm,
                        Satuan = sat,
                        QtyTerjual = qty,
                        MaxQty = sisa,
                        QtyRetur = 0m,
                        HargaJual = hrg,
                        IsSelected = false
                    });
                }
            }

            OnPropertyChanged(nameof(HasLines));
            OnPropertyChanged(nameof(IsEmpty));
            RecalcTotals();
            if (Lines.Count == 0)
                StatusMessage = $"Semua barang pada nota {RefNotrans} sudah diretur.";
            else
                StatusMessage = $"Nota {RefNotrans} dimuat ({Lines.Count} item dapat diretur). Centang atau isi Qty Retur.";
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
        SaleDateText = "-";
        CustomerName = "-";
        CashierName = "-";
        SaleTotalText = "Rp 0";
        Lines.Clear();
        Keterangan = "Retur Penjualan";
        ErrorMessage = null;
        StatusMessage = null;
        OnPropertyChanged(nameof(HasLines));
        OnPropertyChanged(nameof(IsEmpty));
        RecalcTotals();
    }

    public async Task<(bool Success, string? Notrans, string? Error)> SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(RefNotrans))
            return (false, null, ErrorMessage = "Pilih struk / nota penjualan asal terlebih dahulu.");

        var toReturn = Lines.Where(l => l.IsSelected && l.QtyRetur > 0m).ToList();
        if (toReturn.Count == 0)
            return (false, null, ErrorMessage = "Centang dan isi Qty Retur (> 0) minimal 1 barang.");

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var req = new SaleReturnRequest
            {
                NoRefPenjualan = RefNotrans,
                KodeGudang = SelectedWarehouse?.Kode ?? "GD01",
                MetodeRefund = MetodeRefund,
                TglRetur = TglRetur.Date,
                Keterangan = string.IsNullOrWhiteSpace(Keterangan) ? $"Retur nota {RefNotrans}" : Keterangan.Trim(),
                Items = toReturn.Select(l => new QtyItemRequest { KodeBarang = l.KodeBarang, Qty = l.QtyRetur }).ToList()
            };
            var res = await _apiClient.PostAsync("/api/pos/returns", req);
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menyimpan retur penjualan.";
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
        foreach (var k in keys)
            foreach (var p in obj.EnumerateObject())
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                    return p.Value.ValueKind == JsonValueKind.String ? (p.Value.GetString()?.Trim() ?? "") : (p.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined ? "" : p.Value.ToString());
        return string.Empty;
    }

    private static decimal GetJsonDec(JsonElement obj, params string[] keys)
    {
        foreach (var k in keys)
            foreach (var p in obj.EnumerateObject())
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                    return p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDecimal(out var d) ? d : (decimal.TryParse(p.Value.ToString(), out var pd) ? pd : 0m);
        return 0m;
    }
}

