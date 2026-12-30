using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Contracts.ViewModels;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record ConsignmentEntryNavArgs(
    bool StartInReturnMode = false,
    string? PresetSupplierCode = null,
    string? PresetItemCode = null);

public sealed partial class ConsignmentLineVm : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly Action _onChanged;
    private bool _isSyncing;

    [ObservableProperty] private int _index;
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _satuan = "PCS";
    [ObservableProperty] private decimal _hrgBeli;
    [ObservableProperty] private decimal _markupPercent;
    [ObservableProperty] private decimal _hrgJual;
    [ObservableProperty] private decimal _qty = 1m;
    [ObservableProperty] private decimal _stokAkhir;
    [ObservableProperty] private decimal _hrgBeliLama;
    [ObservableProperty] private bool _isExistingConsignment = true;
    [ObservableProperty] private bool _isReturnMode;

    public ConsignmentLineVm(Action onChanged) => _onChanged = onChanged;

    public string IndexText => Index.ToString(CultureInfo.InvariantCulture);
    public string StokText => StokAkhir.ToString("0.##", IdCulture);
    public decimal SubTotal => Math.Max(0m, Qty * HrgBeli);
    public string SubTotalText => $"Rp {SubTotal.ToString("N0", IdCulture)}";
    public decimal MarginRp => HrgJual - HrgBeli;
    public string MarginRpText => $"Rp {MarginRp.ToString("N0", IdCulture)}";
    public bool IsMarginNegative => !IsReturnMode && HrgBeli > 0m && HrgJual > 0m && HrgJual < HrgBeli;
    public bool IsReceiveMode => !IsReturnMode;
    public bool ShowWillBeConsignmentBadge => !IsReturnMode && !IsExistingConsignment;

    public double HrgBeliDouble
    {
        get => (double)HrgBeli;
        set { if (!double.IsNaN(value)) HrgBeli = Math.Max(0m, (decimal)value); }
    }

    public double MarkupDouble
    {
        get => (double)MarkupPercent;
        set { if (!double.IsNaN(value)) MarkupPercent = (decimal)value; }
    }

    public double HrgJualDouble
    {
        get => (double)HrgJual;
        set { if (!double.IsNaN(value)) HrgJual = Math.Max(0m, (decimal)value); }
    }

    public double QtyDouble
    {
        get => (double)Qty;
        set { if (!double.IsNaN(value)) Qty = Math.Max(0.01m, (decimal)value); }
    }

    public void InitializePrices(decimal hrgBeli, decimal hrgJual)
    {
        _isSyncing = true;
        try
        {
            HrgBeli = Math.Max(0m, hrgBeli);
            HrgJual = Math.Max(0m, hrgJual);
            MarkupPercent = HrgBeli > 0m && HrgJual > 0m
                ? Math.Round((HrgJual - HrgBeli) / HrgBeli * 100m, 2)
                : 0m;
        }
        finally
        {
            _isSyncing = false;
        }
        NotifyComputed();
    }

    partial void OnIndexChanged(int value) => OnPropertyChanged(nameof(IndexText));
    partial void OnStokAkhirChanged(decimal value) => OnPropertyChanged(nameof(StokText));
    partial void OnIsExistingConsignmentChanged(bool value) => OnPropertyChanged(nameof(ShowWillBeConsignmentBadge));
    partial void OnIsReturnModeChanged(bool value)
    {
        OnPropertyChanged(nameof(IsReceiveMode));
        OnPropertyChanged(nameof(ShowWillBeConsignmentBadge));
        OnPropertyChanged(nameof(IsMarginNegative));
    }

    partial void OnHrgBeliChanged(decimal value)
    {
        OnPropertyChanged(nameof(HrgBeliDouble));
        if (!_isSyncing)
        {
            _isSyncing = true;
            try
            {
                if (value > 0m && HrgJual > 0m)
                    MarkupPercent = Math.Round((HrgJual - value) / value * 100m, 2);
                else if (value > 0m && MarkupPercent != 0m)
                    HrgJual = Math.Max(0m, Math.Round(value * (1m + MarkupPercent / 100m), 0));
            }
            finally { _isSyncing = false; }
        }
        NotifyComputed();
        _onChanged();
    }

    partial void OnMarkupPercentChanged(decimal value)
    {
        OnPropertyChanged(nameof(MarkupDouble));
        if (!_isSyncing && HrgBeli > 0m)
        {
            _isSyncing = true;
            try
            {
                HrgJual = Math.Max(0m, Math.Round(HrgBeli * (1m + value / 100m), 0));
            }
            finally { _isSyncing = false; }
        }
        NotifyComputed();
        _onChanged();
    }

    partial void OnHrgJualChanged(decimal value)
    {
        OnPropertyChanged(nameof(HrgJualDouble));
        if (!_isSyncing && HrgBeli > 0m)
        {
            _isSyncing = true;
            try
            {
                MarkupPercent = Math.Round((value - HrgBeli) / HrgBeli * 100m, 2);
            }
            finally { _isSyncing = false; }
        }
        NotifyComputed();
        _onChanged();
    }

    partial void OnQtyChanged(decimal value)
    {
        OnPropertyChanged(nameof(QtyDouble));
        NotifyComputed();
        _onChanged();
    }

    private void NotifyComputed()
    {
        OnPropertyChanged(nameof(SubTotal));
        OnPropertyChanged(nameof(SubTotalText));
        OnPropertyChanged(nameof(MarginRp));
        OnPropertyChanged(nameof(MarginRpText));
        OnPropertyChanged(nameof(IsMarginNegative));
    }
}

public partial class ConsignmentEntryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Regex QtyPrefixRegex = new(@"^\s*(\d+(?:[.,]\d+)?)\s*\*\s*(.+)$", RegexOptions.Compiled);

    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private bool _filtersLoaded;
    private ConsignmentEntryNavArgs? _pendingNavArgs;

    public IKasirApiClient ApiClient => _apiClient;

    public ObservableCollection<FilterOption> Suppliers { get; } = [];
    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<ConsignmentLineVm> Lines { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;

    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReceiveMode))]
    [NotifyPropertyChangedFor(nameof(ModeLabel))]
    [NotifyPropertyChangedFor(nameof(DocumentNoPreview))]
    [NotifyPropertyChangedFor(nameof(HeroTitle))]
    [NotifyPropertyChangedFor(nameof(HeroSubNote))]
    [NotifyPropertyChangedFor(nameof(SaveButtonText))]
    [NotifyPropertyChangedFor(nameof(QtyColumnHeader))]
    [NotifyPropertyChangedFor(nameof(ValueColumnHeader))]
    private bool _isReturnMode;

    [ObservableProperty] private FilterOption? _selectedSupplier;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private DateTimeOffset _tglTrans = DateTimeOffset.Now;
    [ObservableProperty] private string _catatan = string.Empty;
    [ObservableProperty] private bool _updateHargaMaster = true;
    [ObservableProperty] private string _scanInput = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedLine))]
    [NotifyPropertyChangedFor(nameof(SelectedLineTitle))]
    [NotifyPropertyChangedFor(nameof(SelectedLineStockInfo))]
    [NotifyPropertyChangedFor(nameof(SelectedLineLastCostInfo))]
    [NotifyPropertyChangedFor(nameof(SelectedLineMarginInfo))]
    private ConsignmentLineVm? _selectedLine;

    [ObservableProperty] private decimal _grandTotal;

    public bool IsNotBusy => !IsBusy;
    public bool IsReceiveMode => !IsReturnMode;
    public bool HasSelectedLine => SelectedLine is not null;
    public bool HasLines => Lines.Count > 0;
    public bool IsEmpty => Lines.Count == 0;
    public string ModeLabel => IsReturnMode ? "Retur / Ambil Konsinyasi" : "Penerimaan Konsinyasi";
    public string DocumentNoPreview => IsReturnMode ? "KRXXXXXXXXXX#" : "KNXXXXXXXXXX#";
    public string HeroTitle => IsReturnMode ? "TOTAL NILAI RETUR" : "TOTAL NILAI TITIPAN";
    public string HeroSubNote => IsReturnMode ? "Pengambilan sisa barang ke penitip" : "Titip jual · Settlement saat terjual";
    public string SaveButtonText => IsReturnMode ? "[F4] SIMPAN RETUR KONSINYASI" : "[F4] SIMPAN TERIMA KONSINYASI";
    public string QtyColumnHeader => IsReturnMode ? "Jml Retur" : "Jml";
    public string ValueColumnHeader => IsReturnMode ? "Nilai Retur" : "Nilai Titipan";
    public string TotalItemSummary => $"{Lines.Count} Item · {Lines.Sum(x => x.Qty):0.##} Qty";
    public string GrandTotalText => $"Rp {GrandTotal.ToString("N0", IdCulture)}";
    public string SelectedLineTitle => SelectedLine is null ? "Pilih baris barang" : $"{SelectedLine.KodeBarang} · {SelectedLine.NamaBarang}";
    public string SelectedLineStockInfo => SelectedLine is null ? "-" : $"Stok Akhir: {SelectedLine.StokText} {SelectedLine.Satuan}";
    public string SelectedLineLastCostInfo => SelectedLine is null ? "-" : $"Hrg Titip Terakhir: Rp {SelectedLine.HrgBeliLama.ToString("N0", IdCulture)}";
    public string SelectedLineMarginInfo => SelectedLine is null
        ? "-"
        : $"Margin / Komisi: {SelectedLine.MarginRpText} ({SelectedLine.MarkupPercent.ToString("N1", IdCulture)}%)";

    public ConsignmentEntryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        UserLabel = _sessionService.CurrentUser?.NamaKaryawan ?? "Admin";
        Lines.CollectionChanged += (_, _) =>
        {
            ReindexLines();
            OnPropertyChanged(nameof(HasLines));
            OnPropertyChanged(nameof(IsEmpty));
            RecalcTotals();
        };
    }

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is ConsignmentEntryNavArgs args)
            _pendingNavArgs = args;
    }

    public void OnNavigatedFrom() { }

    partial void OnIsReturnModeChanged(bool value)
    {
        foreach (var line in Lines)
            line.IsReturnMode = value;
        OnPropertyChanged(nameof(SelectedLineMarginInfo));
    }

    public async Task EnsureLookupsLoadedAsync()
    {
        if (_filtersLoaded) return;
        _filtersLoaded = true;
        try
        {
            var supTask = _apiClient.GetMasterLookupsAsync();
            var whTask = _apiClient.GetRowsAsync("/api/master/warehouses");
            await Task.WhenAll(supTask, whTask);

            Suppliers.Clear();
            var supRes = supTask.Result;
            if (supRes.Success && supRes.Data?.Suppliers is not null)
            {
                foreach (var s in supRes.Data.Suppliers)
                {
                    var kd = (s.Kode ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = string.IsNullOrWhiteSpace(s.Nama) ? kd : s.Nama.Trim();
                    Suppliers.Add(new FilterOption(kd, nm));
                }
            }
            if (Suppliers.Count == 0)
            {
                var fallbackRes = await _apiClient.GetRowsAsync("/api/master/suppliers?limit=500");
                if (fallbackRes.Success && fallbackRes.Data is not null)
                {
                    foreach (var r in fallbackRes.Data)
                    {
                        var kd = r.GetString("kodePemasok", "");
                        if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("KODE_PEMASOK", "");
                        if (string.IsNullOrWhiteSpace(kd)) continue;
                        var nm = r.GetString("namaPemasok", "");
                        if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("NAMA_PEMASOK", kd);
                        Suppliers.Add(new FilterOption(kd, nm));
                    }
                }
            }
            SelectedSupplier = Suppliers.FirstOrDefault();

            Warehouses.Clear();
            var whRes = whTask.Result;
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
            if (Warehouses.Count == 0)
                Warehouses.Add(new FilterOption("GD01", "Gudang Utama"));
            SelectedWarehouse = Warehouses.FirstOrDefault();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Gagal memuat data pemasok/gudang: {ex.Message}";
        }
    }

    public async Task ApplyPendingNavigationIfAnyAsync()
    {
        if (_pendingNavArgs is null) return;
        var args = _pendingNavArgs;
        _pendingNavArgs = null;

        Clear();
        IsReturnMode = args.StartInReturnMode;

        if (!string.IsNullOrWhiteSpace(args.PresetSupplierCode))
        {
            var sup = Suppliers.FirstOrDefault(s => string.Equals(s.Kode, args.PresetSupplierCode.Trim(), StringComparison.OrdinalIgnoreCase));
            if (sup is not null)
                SelectedSupplier = sup;
        }

        if (!string.IsNullOrWhiteSpace(args.PresetItemCode))
        {
            var scan = await _apiClient.ScanItemAsync(args.PresetItemCode.Trim());
            if (scan.Success && scan.Data is not null)
                AddOrMergeItem(scan.Data, 1m);
        }
    }

    public ConsignmentLineVm? AddOrMergeItem(ScannedItemDto item, decimal qty = 1m)
    {
        ErrorMessage = null;
        if (IsReturnMode && item.Konsinyasi == 0)
        {
            ErrorMessage = $"Barang '{item.NamaBarang}' ({item.KodeBarang}) bukan produk konsinyasi dan tidak dapat diretur di menu konsinyasi.";
            return null;
        }

        var existing = Lines.FirstOrDefault(x => string.Equals(x.KodeBarang, item.KodeBarang, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Qty += Math.Max(0.01m, qty);
            SelectedLine = existing;
            RecalcTotals();
            return existing;
        }

        var line = new ConsignmentLineVm(RecalcTotals)
        {
            KodeBarang = item.KodeBarang,
            NamaBarang = item.NamaBarang,
            Satuan = string.IsNullOrWhiteSpace(item.SatuanDasar) ? "PCS" : item.SatuanDasar,
            Qty = Math.Max(0.01m, qty),
            StokAkhir = item.StokAkhir,
            HrgBeliLama = item.HrgBeli,
            IsExistingConsignment = item.Konsinyasi != 0,
            IsReturnMode = IsReturnMode
        };
        line.InitializePrices(item.HrgBeli, item.HrgJualDasar);
        Lines.Add(line);
        SelectedLine = line;
        RecalcTotals();
        return line;
    }

    public async Task ScanAndAddAsync()
    {
        ErrorMessage = null;
        StatusMessage = null;
        var raw = (ScanInput ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        decimal qty = 1m;
        string code = raw;
        var m = QtyPrefixRegex.Match(raw);
        if (m.Success &&
            decimal.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedQty) &&
            parsedQty > 0m)
        {
            qty = parsedQty;
            code = m.Groups[2].Value.Trim();
        }

        var res = await _apiClient.ScanItemAsync(code);
        if (!res.Success || res.Data is null)
        {
            ErrorMessage = res.Error ?? $"Barang '{code}' tidak ditemukan.";
            return;
        }

        var added = AddOrMergeItem(res.Data, qty);
        if (added is not null)
        {
            ScanInput = string.Empty;
            if (!IsReturnMode && res.Data.Konsinyasi == 0)
                StatusMessage = $"'{res.Data.NamaBarang}' belum bertanda Konsinyasi — akan otomatis ditandai Konsinyasi saat disimpan.";
        }
    }

    public void RemoveLine(ConsignmentLineVm line)
    {
        if (Lines.Remove(line) && ReferenceEquals(SelectedLine, line))
            SelectedLine = Lines.FirstOrDefault();
    }

    [RelayCommand]
    public async Task LoadLowStockConsignmentAsync()
    {
        if (!IsReceiveMode) return;
        ErrorMessage = null;
        StatusMessage = null;
        IsBusy = true;
        try
        {
            ApiResponse<List<DataRowItem>>? res = null;
            if (!string.IsNullOrWhiteSpace(SelectedSupplier?.Kode))
            {
                res = await _apiClient.GetRowsAsync($"/api/master/items?konsinyasi=1&stockStatus=low&limit=40&pemasok={Uri.EscapeDataString(SelectedSupplier.Kode)}");
            }
            if (res is null || !res.Success || res.Data is null || res.Data.Count == 0)
            {
                res = await _apiClient.GetRowsAsync("/api/master/items?konsinyasi=1&stockStatus=low&limit=40");
            }

            if (!res.Success || res.Data is null || res.Data.Count == 0)
            {
                StatusMessage = "Tidak ada produk konsinyasi yang stoknya menipis / di bawah minimum.";
                return;
            }

            int added = 0;
            foreach (var r in res.Data)
            {
                var kd = ReadStr(r, "KODE_BARANG", "kodeBarang");
                if (string.IsNullOrWhiteSpace(kd)) continue;
                if (Lines.Any(x => string.Equals(x.KodeBarang, kd, StringComparison.OrdinalIgnoreCase))) continue;

                decimal stok = ReadDec(r, "STOK_AKHIR", "stokAkhir");
                decimal stokMin = ReadDec(r, "STOK_MIN", "stokMin");
                decimal qtySuggest = Math.Max(1m, stokMin > stok ? Math.Ceiling(stokMin - stok) : 1m);

                AddOrMergeItem(new ScannedItemDto
                {
                    KodeBarang = kd,
                    NamaBarang = ReadStr(r, "NAMA_BARANG", "namaBarang", kd),
                    SatuanDasar = ReadStr(r, "SATUAN", "satuan", "PCS"),
                    HrgBeli = ReadDec(r, "HRG_BELI", "hrgBeli"),
                    HrgJualDasar = ReadDec(r, "HRG_JUAL", "hrgJual"),
                    StokAkhir = stok,
                    Konsinyasi = 1
                }, qtySuggest);
                added++;
            }

            StatusMessage = added > 0
                ? $"Ditambahkan {added} produk konsinyasi stok minimum."
                : "Semua produk konsinyasi stok minimum sudah ada di daftar.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task LoadRemainingStockAsync()
    {
        if (!IsReturnMode) return;
        ErrorMessage = null;
        StatusMessage = null;
        if (SelectedSupplier is null || string.IsNullOrWhiteSpace(SelectedSupplier.Kode))
        {
            ErrorMessage = "Pilih pemasok terlebih dahulu untuk memuat sisa stok konsinyasi.";
            return;
        }

        IsBusy = true;
        try
        {
            var res = await _apiClient.GetRowsAsync($"/api/master/items?konsinyasi=1&pemasok={Uri.EscapeDataString(SelectedSupplier.Kode)}&limit=100");
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? "Gagal memuat sisa stok konsinyasi.";
                return;
            }

            int added = 0;
            foreach (var r in res.Data)
            {
                decimal stok = ReadDec(r, "STOK_AKHIR", "stokAkhir");
                if (stok <= 0m) continue;
                var kd = ReadStr(r, "KODE_BARANG", "kodeBarang");
                if (string.IsNullOrWhiteSpace(kd)) continue;
                if (Lines.Any(x => string.Equals(x.KodeBarang, kd, StringComparison.OrdinalIgnoreCase))) continue;

                AddOrMergeItem(new ScannedItemDto
                {
                    KodeBarang = kd,
                    NamaBarang = ReadStr(r, "NAMA_BARANG", "namaBarang", kd),
                    SatuanDasar = ReadStr(r, "SATUAN", "satuan", "PCS"),
                    HrgBeli = ReadDec(r, "HRG_BELI", "hrgBeli"),
                    HrgJualDasar = ReadDec(r, "HRG_JUAL", "hrgJual"),
                    StokAkhir = stok,
                    Konsinyasi = 1
                }, stok);
                added++;
            }

            StatusMessage = added > 0
                ? $"Dimuat {added} produk konsinyasi bersisa dari {SelectedSupplier.Nama}."
                : $"Tidak ada produk konsinyasi bersisa untuk pemasok {SelectedSupplier.Nama}.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<(bool Success, string? Notrans, string? Error)> SaveAsync()
    {
        ErrorMessage = null;
        StatusMessage = null;

        if (SelectedSupplier is null || string.IsNullOrWhiteSpace(SelectedSupplier.Kode))
        {
            ErrorMessage = "Pemasok / penitip wajib dipilih.";
            return (false, null, ErrorMessage);
        }
        if (Lines.Count == 0)
        {
            ErrorMessage = "Daftar barang konsinyasi masih kosong.";
            return (false, null, ErrorMessage);
        }

        IsBusy = true;
        try
        {
            ApiResponse<object> res;
            if (IsReturnMode)
            {
                res = await _apiClient.PostAsync("/api/purchasing/consignments/return", new
                {
                    kodePemasok = SelectedSupplier.Kode,
                    kodeGudang = SelectedWarehouse?.Kode ?? "GD01",
                    keterangan = string.IsNullOrWhiteSpace(Catatan) ? null : Catatan.Trim(),
                    items = Lines.Select(l => new { kodeBarang = l.KodeBarang, qty = l.Qty }).ToList()
                });
            }
            else
            {
                res = await _apiClient.PostAsync("/api/purchasing/consignments/receive", new
                {
                    kodePemasok = SelectedSupplier.Kode,
                    kodeGudang = SelectedWarehouse?.Kode ?? "GD01",
                    keterangan = string.IsNullOrWhiteSpace(Catatan) ? null : Catatan.Trim(),
                    updateHarga = UpdateHargaMaster,
                    items = Lines.Select(l => new
                    {
                        kodeBarang = l.KodeBarang,
                        qty = l.Qty,
                        hargaBeli = l.HrgBeli,
                        hargaJual = l.HrgJual > 0m ? (decimal?)l.HrgJual : null
                    }).ToList()
                });
            }

            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menyimpan transaksi konsinyasi.";
                return (false, null, ErrorMessage);
            }

            string? notrans = null;
            if (res.Data is JsonElement je && je.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in je.EnumerateObject())
                {
                    if (prop.Name.Equals("notrans", StringComparison.OrdinalIgnoreCase))
                    {
                        notrans = prop.Value.GetString();
                        break;
                    }
                }
            }

            StatusMessage = IsReturnMode
                ? $"Retur/ambil konsinyasi {notrans ?? ""} berhasil disimpan."
                : $"Penerimaan konsinyasi {notrans ?? ""} berhasil disimpan.";
            return (true, notrans, null);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void Clear()
    {
        Lines.Clear();
        SelectedLine = null;
        Catatan = string.Empty;
        ScanInput = string.Empty;
        ErrorMessage = null;
        StatusMessage = null;
        TglTrans = DateTimeOffset.Now;
        UpdateHargaMaster = true;
        RecalcTotals();
    }

    public void RecalcTotals()
    {
        decimal total = 0m;
        foreach (var l in Lines)
            total += l.SubTotal;
        GrandTotal = total;
        OnPropertyChanged(nameof(GrandTotalText));
        OnPropertyChanged(nameof(TotalItemSummary));
        OnPropertyChanged(nameof(SelectedLineMarginInfo));
    }

    private void ReindexLines()
    {
        for (int i = 0; i < Lines.Count; i++)
            Lines[i].Index = i + 1;
    }

    private static string ReadStr(DataRowItem row, string primary, string fallback, string def = "")
    {
        var v = row.GetString(primary, "");
        if (!string.IsNullOrWhiteSpace(v)) return v;
        v = row.GetString(fallback, "");
        return string.IsNullOrWhiteSpace(v) ? def : v;
    }

    private static decimal ReadDec(DataRowItem row, string primary, string fallback)
    {
        var v = row.GetDecimal(primary);
        return v != 0m ? v : row.GetDecimal(fallback);
    }
}

