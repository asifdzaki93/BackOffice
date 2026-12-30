using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Contracts.ViewModels;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Pages;

public sealed record AiSuggestedPoLineNav(
    string ItemId,
    string ItemName,
    int Qty,
    string Unit = "PCS",
    decimal EstimatedUnitCost = 0m);

public sealed record PurchaseEntryNavArgs(
    string? PendingPoNotrans = null,
    bool StartAsOrder = false,
    string? SuggestedSupplier = null,
    string? SuggestedWarehouse = null,
    string? DraftNotes = null,
    IReadOnlyList<AiSuggestedPoLineNav>? SuggestedLines = null,
    BackOffice.Helpers.ReceiptAppliedOutcome? ReceiptDraft = null);

public partial class PurchaseEntryPageViewModel : ObservableRecipient, INavigationAware
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private static readonly Regex QtyPrefixRegex = new(@"^\s*(\d+(?:[.,]\d+)?)\s*\*\s*(.+)$", RegexOptions.Compiled);

    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private bool _isSyncingTotals;
    private bool _filtersLoaded;
    private string? _pendingPoToLoad;
    private PurchaseEntryNavArgs? _pendingAiDraft;
    private BackOffice.Helpers.ReceiptAppliedOutcome? _pendingReceiptDraft;

    public void OnNavigatedTo(object parameter)
    {
        if (parameter is PurchaseEntryNavArgs args)
        {
            if (args.ReceiptDraft is not null)
                _pendingReceiptDraft = args.ReceiptDraft;
            else if (!string.IsNullOrWhiteSpace(args.PendingPoNotrans))
                _pendingPoToLoad = args.PendingPoNotrans.Trim();
            else if (args.StartAsOrder || (args.SuggestedLines?.Count ?? 0) > 0)
                _pendingAiDraft = args;
        }
        else if (parameter is string s && !string.IsNullOrWhiteSpace(s))
        {
            _pendingPoToLoad = s.Trim();
        }
    }

    public void OnNavigatedFrom() { }

    public async Task<bool> ApplyPendingNavigationIfAnyAsync()
    {
        if (_pendingReceiptDraft is not null)
        {
            var rDraft = _pendingReceiptDraft;
            _pendingReceiptDraft = null;
            Clear();
            BackOffice.Helpers.ReceiptApplyHelper.ApplyToViewModel(this, rDraft);
            return true;
        }
        if (!string.IsNullOrWhiteSpace(_pendingPoToLoad))
        {
            var po = _pendingPoToLoad;
            _pendingPoToLoad = null;
            return await LoadPendingOrderAsync(po);
        }
        if (_pendingAiDraft is not null)
        {
            var draft = _pendingAiDraft;
            _pendingAiDraft = null;
            await ApplyAiDraftAsync(draft);
            return true;
        }
        return false;
    }

    private async Task ApplyAiDraftAsync(PurchaseEntryNavArgs draft)
    {
        Clear();
        IsOrderOnly = draft.StartAsOrder;
        LinkedPoNotrans = null;

        if (!string.IsNullOrWhiteSpace(draft.DraftNotes))
            Catatan = draft.DraftNotes;

        if (!string.IsNullOrWhiteSpace(draft.SuggestedSupplier))
        {
            var matchSup = Suppliers.FirstOrDefault(s =>
                string.Equals(s.Kode, draft.SuggestedSupplier, StringComparison.OrdinalIgnoreCase) ||
                s.Nama.Contains(draft.SuggestedSupplier, StringComparison.OrdinalIgnoreCase));
            if (matchSup is not null)
                SelectedSupplier = matchSup;
        }

        if (!string.IsNullOrWhiteSpace(draft.SuggestedWarehouse))
        {
            var matchWh = Warehouses.FirstOrDefault(w =>
                string.Equals(w.Kode, draft.SuggestedWarehouse, StringComparison.OrdinalIgnoreCase) ||
                w.Nama.Contains(draft.SuggestedWarehouse, StringComparison.OrdinalIgnoreCase));
            if (matchWh is not null)
                SelectedWarehouse = matchWh;
        }

        if (draft.SuggestedLines is { Count: > 0 })
        {
            int added = 0;
            foreach (var sug in draft.SuggestedLines)
            {
                if (string.IsNullOrWhiteSpace(sug.ItemId) || sug.Qty <= 0) continue;
                var line = new PurchaseLineVm(RecalcTotals)
                {
                    KodeBarang = sug.ItemId,
                    NamaBarang = sug.ItemName,
                    Satuan = string.IsNullOrWhiteSpace(sug.Unit) ? "PCS" : sug.Unit,
                    Qty = sug.Qty,
                    HrgBeliLama = sug.EstimatedUnitCost
                };
                decimal hb = sug.EstimatedUnitCost;
                decimal hj = 0m;
                try
                {
                    var scanRes = await _apiClient.ScanItemAsync(sug.ItemId);
                    if (scanRes.Success && scanRes.Data is not null)
                    {
                        line.NamaBarang = string.IsNullOrWhiteSpace(scanRes.Data.NamaBarang) ? line.NamaBarang : scanRes.Data.NamaBarang;
                        line.Satuan = string.IsNullOrWhiteSpace(scanRes.Data.SatuanDasar) ? line.Satuan : scanRes.Data.SatuanDasar;
                        line.StokAkhir = scanRes.Data.StokAkhir;
                        if (scanRes.Data.HrgBeli > 0m) hb = scanRes.Data.HrgBeli;
                        hj = scanRes.Data.HrgJualDasar;
                        line.HrgBeliLama = hb;
                    }
                }
                catch
                {
                    // Fallback ke nilai saran dari kartu AI
                }
                line.InitializePrices(hb, hj);
                Lines.Add(line);
                added++;
            }
            SelectedLine ??= Lines.FirstOrDefault();
            StatusMessage = added > 0
                ? $"Draf PO dari Asisten AI dimuat ({added} barang). Silakan tinjau sebelum menyimpan."
                : "Draf PO siap diisi.";
        }
        RecalcTotals();
    }

    public IKasirApiClient ApiClient => _apiClient;

    public ObservableCollection<FilterOption> Suppliers { get; } = [];
    public ObservableCollection<FilterOption> Warehouses { get; } = [];
    public ObservableCollection<FilterOption> Banks { get; } = [];
    public ObservableCollection<PurchaseLineVm> Lines { get; } = [];
    public ObservableCollection<string> SelectedItemLevels { get; } = [];
    public ObservableCollection<string> SelectedItemTiers { get; } = [];

    public IReadOnlyList<string> PaymentMethods { get; } = ["Tunai", "Transfer", "Kredit", "Giro"];
    public IReadOnlyList<string> JenisCicilanOptions { get; } = ["Bulanan", "Mingguan", "Harian"];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotBusy))]
    private bool _isBusy;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string _userLabel = "Admin";

    // Mode: default false = Penerimaan Barang (matching approved plan & KASIR.exe screenshot)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsReceiptMode))]
    [NotifyPropertyChangedFor(nameof(ModeLabel))]
    [NotifyPropertyChangedFor(nameof(DocumentNoPreview))]
    [NotifyPropertyChangedFor(nameof(ShowCashFields))]
    [NotifyPropertyChangedFor(nameof(ShowNonCashFields))]
    [NotifyPropertyChangedFor(nameof(ShowCreditFields))]
    [NotifyPropertyChangedFor(nameof(ShowGiroFields))]
    private bool _isOrderOnly;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLinkedPo))]
    [NotifyPropertyChangedFor(nameof(DocumentNoPreview))]
    private string? _linkedPoNotrans;

    [ObservableProperty] private FilterOption? _selectedSupplier;
    [ObservableProperty] private FilterOption? _selectedWarehouse;
    [ObservableProperty] private FilterOption? _selectedBank;
    [ObservableProperty] private string _noFaktur = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCashPayment))]
    [NotifyPropertyChangedFor(nameof(IsNonCashPayment))]
    [NotifyPropertyChangedFor(nameof(IsCreditPayment))]
    [NotifyPropertyChangedFor(nameof(IsGiroPayment))]
    [NotifyPropertyChangedFor(nameof(ShowCashFields))]
    [NotifyPropertyChangedFor(nameof(ShowNonCashFields))]
    [NotifyPropertyChangedFor(nameof(ShowCreditFields))]
    [NotifyPropertyChangedFor(nameof(ShowGiroFields))]
    [NotifyPropertyChangedFor(nameof(BayarFieldHeader))]
    private string _caraBayar = "Tunai";

    [ObservableProperty] private DateTimeOffset _tglTrans = DateTimeOffset.Now;
    [ObservableProperty] private DateTimeOffset _tglAntar = DateTimeOffset.Now;
    [ObservableProperty] private DateTimeOffset _tglJatuhTempo = DateTimeOffset.Now.AddDays(30);
    [ObservableProperty] private DateTimeOffset _tglCairBg = DateTimeOffset.Now.AddDays(30);
    [ObservableProperty] private string _noRefBayar = string.Empty;
    [ObservableProperty] private decimal _biayaAdminPersen;
    [ObservableProperty] private decimal _biayaAdmin;
    [ObservableProperty] private string _selectedJenisCicilan = "Bulanan";
    [ObservableProperty] private string _noBg = string.Empty;
    [ObservableProperty] private decimal _jmlBg;
    [ObservableProperty] private string _bagPembelian = string.Empty;
    [ObservableProperty] private string _catatan = string.Empty;
    [ObservableProperty] private bool _updateHargaJual;
    [ObservableProperty] private int _jmlCicilan = 1;
    [ObservableProperty] private string _scanInput = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedLine))]
    [NotifyPropertyChangedFor(nameof(SelectedLineTitle))]
    [NotifyPropertyChangedFor(nameof(SelectedLineStockInfo))]
    [NotifyPropertyChangedFor(nameof(SelectedLineLastCostInfo))]
    private PurchaseLineVm? _selectedLine;

    // Totals
    [ObservableProperty] private decimal _subtotal;
    [ObservableProperty] private decimal _diskonFakturPercent;
    [ObservableProperty] private decimal _potongan;
    [ObservableProperty] private decimal _biayaLain;
    [ObservableProperty] private decimal _grandTotal;
    [ObservableProperty] private decimal _bayar;
    [ObservableProperty] private decimal _sisa;

    public bool IsNotBusy => !IsBusy;
    public bool IsReceiptMode => !IsOrderOnly;
    public bool IsCashPayment => string.Equals(CaraBayar, "Tunai", StringComparison.OrdinalIgnoreCase);
    public bool IsNonCashPayment => string.Equals(CaraBayar, "Transfer", StringComparison.OrdinalIgnoreCase);
    public bool IsCreditPayment => string.Equals(CaraBayar, "Kredit", StringComparison.OrdinalIgnoreCase);
    public bool IsGiroPayment => string.Equals(CaraBayar, "Giro", StringComparison.OrdinalIgnoreCase);
    public bool ShowCashFields => IsReceiptMode && IsCashPayment;
    public bool ShowNonCashFields => IsReceiptMode && IsNonCashPayment;
    public bool ShowCreditFields => IsReceiptMode && IsCreditPayment;
    public bool ShowGiroFields => IsReceiptMode && IsGiroPayment;
    public string BayarFieldHeader => IsCreditPayment || IsGiroPayment ? "Uang Muka / DP (Rp)" : "Bayar Tunai (Rp)";
    public string SisaLabel => IsCashPayment && Bayar > GrandTotal ? "Kembalian" : "Sisa / Hutang";
    public string SisaDisplayText => IsCashPayment && Bayar > GrandTotal
        ? $"Rp {(Bayar - GrandTotal).ToString("N0", IdCulture)}"
        : $"Rp {Sisa.ToString("N0", IdCulture)}";
    public string CreditSchedulePreviewText
    {
        get
        {
            var count = Math.Clamp(JmlCicilan, 1, 36);
            var per = count > 0 ? Math.Round(Sisa / count, 0) : 0m;
            return $"{count}× {SelectedJenisCicilan} · Rp {per.ToString("N0", IdCulture)}/cicilan · Mulai {TglJatuhTempo:dd/MM/yyyy}";
        }
    }
    public string GiroPreviewText =>
        $"BG {(string.IsNullOrWhiteSpace(NoBg) ? "(belum diisi)" : NoBg.Trim())} · Cair {TglCairBg:dd/MM/yyyy} · Rp {JmlBg.ToString("N0", IdCulture)}";
    public bool HasGiroShortfall => IsGiroPayment && Sisa > 0m;
    public bool HasLinkedPo => !string.IsNullOrWhiteSpace(LinkedPoNotrans);
    public bool HasSelectedLine => SelectedLine is not null;
    public bool HasLines => Lines.Count > 0;
    public bool IsEmpty => Lines.Count == 0;
    public string ModeLabel => IsOrderOnly ? "Order Pembelian (PO)" : HasLinkedPo ? $"Terima PO: {LinkedPoNotrans}" : "Penerimaan Barang";
    public string DocumentNoPreview => HasLinkedPo ? LinkedPoNotrans! : "POXXXXXXXXXX#";
    public string TotalItemSummary => $"{Lines.Count} Item · {Lines.Sum(x => x.Qty):0.##} Qty";
    public string SubtotalText => $"Rp {Subtotal.ToString("N0", IdCulture)}";
    public string GrandTotalText => $"Rp {GrandTotal.ToString("N0", IdCulture)}";
    public string SisaText => $"Rp {Sisa.ToString("N0", IdCulture)}";
    public string SelectedLineTitle => SelectedLine is null ? "Pilih baris barang" : $"{SelectedLine.KodeBarang} · {SelectedLine.NamaBarang}";
    public string SelectedLineStockInfo => SelectedLine is null ? "-" : $"Stok Akhir: {SelectedLine.StokText} {SelectedLine.Satuan}";
    public string SelectedLineLastCostInfo => SelectedLine is null ? "-" : $"Hrg Beli Terakhir: Rp {SelectedLine.HrgBeliLama.ToString("N0", IdCulture)}";

    public double DiskonFakturPercentDouble
    {
        get => (double)DiskonFakturPercent;
        set { if (!double.IsNaN(value)) DiskonFakturPercent = Math.Clamp((decimal)value, 0m, 100m); }
    }

    public double PotonganDouble
    {
        get => (double)Potongan;
        set { if (!double.IsNaN(value)) Potongan = Math.Max(0m, (decimal)value); }
    }

    public double BiayaLainDouble
    {
        get => (double)BiayaLain;
        set { if (!double.IsNaN(value)) BiayaLain = Math.Max(0m, (decimal)value); }
    }

    public double BayarDouble
    {
        get => (double)Bayar;
        set { if (!double.IsNaN(value)) Bayar = Math.Max(0m, (decimal)value); }
    }

    public double JmlCicilanDouble
    {
        get => JmlCicilan;
        set { if (!double.IsNaN(value)) JmlCicilan = Math.Clamp((int)Math.Round(value), 1, 36); }
    }

    public double BiayaAdminPersenDouble
    {
        get => (double)BiayaAdminPersen;
        set { if (!double.IsNaN(value)) BiayaAdminPersen = Math.Clamp((decimal)value, 0m, 100m); }
    }

    public double BiayaAdminDouble
    {
        get => (double)BiayaAdmin;
        set { if (!double.IsNaN(value)) BiayaAdmin = Math.Max(0m, (decimal)value); }
    }

    public double JmlBgDouble
    {
        get => (double)JmlBg;
        set { if (!double.IsNaN(value)) JmlBg = Math.Max(0m, (decimal)value); }
    }

    [RelayCommand]
    private void SetTempoDays(string? daysStr)
    {
        if (!int.TryParse(daysStr, out var days) || days <= 0) return;
        var target = DateTimeOffset.Now.AddDays(days);
        if (IsGiroPayment) TglCairBg = target;
        else TglJatuhTempo = target;
    }

    public PurchaseEntryPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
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

    public async Task EnsureLookupsLoadedAsync()
    {
        if (_filtersLoaded) return;
        _filtersLoaded = true;
        try
        {
            var supTask = _apiClient.GetMasterLookupsAsync();
            var whTask = _apiClient.GetRowsAsync("/api/master/warehouses");
            var bankTask = _apiClient.GetRowsAsync("/api/master/banks");
            await Task.WhenAll(supTask, whTask, bankTask);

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

            Banks.Clear();
            var bankRes = bankTask.Result;
            if (bankRes.Success && bankRes.Data is not null)
            {
                foreach (var r in bankRes.Data)
                {
                    var kd = r.GetString("KODE_BANK", "");
                    if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeBank", "");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = r.GetString("NAMA_BANK", "");
                    if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaBank", kd);
                    Banks.Add(new FilterOption(kd, nm));
                }
            }
            if (Banks.Count == 0)
                Banks.Add(new FilterOption("BCA", "BCA"));
            SelectedBank = Banks.FirstOrDefault();
        }
        catch (Exception ex)
        {
            _filtersLoaded = false;
            ErrorMessage = $"Gagal memuat referensi pemasok/gudang: {ex.Message}";
        }
    }

    public static (decimal Qty, string Code) ParseScanFormula(string input)
    {
        var raw = (input ?? string.Empty).Trim();
        var m = QtyPrefixRegex.Match(raw);
        if (m.Success)
        {
            var qtyText = m.Groups[1].Value.Replace(',', '.');
            if (decimal.TryParse(qtyText, NumberStyles.Any, CultureInfo.InvariantCulture, out var q) && q > 0m)
                return (q, m.Groups[2].Value.Trim());
        }
        return (1m, raw);
    }

    [RelayCommand]
    public async Task AddByScanAsync()
    {
        ErrorMessage = null;
        StatusMessage = null;
        var (qty, code) = ParseScanFormula(ScanInput);
        if (string.IsNullOrWhiteSpace(code)) return;

        var res = await _apiClient.ScanItemAsync(code);
        if (!res.Success || res.Data is null)
        {
            ErrorMessage = res.Error ?? $"Barang '{code}' tidak ditemukan.";
            return;
        }
        AddOrMergeItem(res.Data, qty);
        ScanInput = string.Empty;
    }

    public PurchaseLineVm AddOrMergeItem(ScannedItemDto item, decimal qty = 1m)
    {
        var existing = Lines.FirstOrDefault(x => string.Equals(x.KodeBarang, item.KodeBarang, StringComparison.OrdinalIgnoreCase));
        if (existing is not null)
        {
            existing.Qty += Math.Max(0.01m, qty);
            SelectedLine = existing;
            return existing;
        }

        var line = new PurchaseLineVm(RecalcTotals)
        {
            KodeBarang = item.KodeBarang,
            NamaBarang = item.NamaBarang,
            Satuan = string.IsNullOrWhiteSpace(item.SatuanDasar) ? "PCS" : item.SatuanDasar,
            StokAkhir = item.StokAkhir,
            HrgBeliLama = item.HrgBeli,
            Qty = Math.Max(0.01m, qty),
            Levels = item.Levels ?? [],
            Tiers = item.Tiers ?? []
        };
        line.InitializePrices(item.HrgBeli, item.HrgJualDasar);
        Lines.Add(line);
        SelectedLine = line;
        return line;
    }

    [RelayCommand]
    public void RemoveSelectedLine()
    {
        if (SelectedLine is null) return;
        var idx = Lines.IndexOf(SelectedLine);
        Lines.Remove(SelectedLine);
        SelectedLine = Lines.Count == 0 ? null : Lines[Math.Clamp(idx, 0, Lines.Count - 1)];
    }

    public void RemoveLine(PurchaseLineVm line)
    {
        Lines.Remove(line);
        if (ReferenceEquals(SelectedLine, line))
            SelectedLine = Lines.FirstOrDefault();
    }

    [RelayCommand]
    public void Clear()
    {
        Lines.Clear();
        LinkedPoNotrans = null;
        NoFaktur = string.Empty;
        Catatan = string.Empty;
        BagPembelian = string.Empty;
        DiskonFakturPercent = 0m;
        Potongan = 0m;
        BiayaLain = 0m;
        BiayaAdminPersen = 0m;
        BiayaAdmin = 0m;
        NoRefBayar = string.Empty;
        NoBg = string.Empty;
        JmlBg = 0m;
        TglCairBg = DateTimeOffset.Now.AddDays(30);
        TglJatuhTempo = DateTimeOffset.Now.AddDays(30);
        SelectedJenisCicilan = "Bulanan";
        Bayar = 0m;
        CaraBayar = "Tunai";
        JmlCicilan = 1;
        SelectedLine = null;
        ErrorMessage = null;
        StatusMessage = null;
        RecalcTotals();
    }

    public async Task<bool> LoadPendingOrderAsync(string notrans)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.GetRowAsync($"/api/purchasing/receipts/{Uri.EscapeDataString(notrans)}");
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? $"PO '{notrans}' gagal dimuat.";
                return false;
            }

            await EnsureLookupsLoadedAsync();
            IsOrderOnly = false;
            LinkedPoNotrans = notrans;

            if (res.Data.Fields.TryGetValue("header", out var hdr) && hdr.ValueKind == JsonValueKind.Object)
            {
                var kdSup = GetJsonStr(hdr, "KODE_PEMASOK", "kodePemasok");
                var match = Suppliers.FirstOrDefault(s => string.Equals(s.Kode, kdSup, StringComparison.OrdinalIgnoreCase));
                if (match is not null) SelectedSupplier = match;
                Potongan = GetJsonDec(hdr, "POTONGAN", "potongan");
                BiayaLain = GetJsonDec(hdr, "BIAYA_LAIN", "biayaLain");
                Catatan = GetJsonStr(hdr, "KETERANGAN", "keterangan");
            }

            Lines.Clear();
            if (res.Data.Fields.TryGetValue("items", out var arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (var it in arr.EnumerateArray())
                {
                    var kd = GetJsonStr(it, "KODE_BARANG", "kodeBarang");
                    if (string.IsNullOrWhiteSpace(kd)) continue;
                    var nm = GetJsonStr(it, "NAMA_BARANG", "namaBarang");
                    if (string.IsNullOrWhiteSpace(nm)) nm = kd;
                    var sat = GetJsonStr(it, "SATUAN", "satuan");
                    if (string.IsNullOrWhiteSpace(sat)) sat = "PCS";
                    var q = GetJsonDec(it, "QTY", "qty");
                    var hb = GetJsonDec(it, "HRG_BELI", "hrgBeli");
                    var hj = GetJsonDec(it, "HRG_JUAL", "hrgJual");
                    var line = new PurchaseLineVm(RecalcTotals)
                    {
                        KodeBarang = kd,
                        NamaBarang = nm,
                        Satuan = sat,
                        HrgBeliLama = hb,
                        Qty = q > 0m ? q : 1m
                    };
                    line.InitializePrices(hb, hj);
                    Lines.Add(line);
                }
            }
            SelectedLine = Lines.FirstOrDefault();
            RecalcTotals();
            StatusMessage = $"PO {notrans} berhasil dimuat ({Lines.Count} item).";
            return true;
        }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    public async Task LoadLowStockAsync()
    {
        ErrorMessage = null;
        var supKode = SelectedSupplier?.Kode ?? string.Empty;
        var ep = string.IsNullOrEmpty(supKode)
            ? "/api/purchasing/low-stock-suggestions"
            : $"/api/purchasing/low-stock-suggestions?supplier={Uri.EscapeDataString(supKode)}";
        var res = await _apiClient.GetRowsAsync(ep);
        if (!res.Success || res.Data is null)
        {
            ErrorMessage = res.Error ?? "Gagal memuat saran stok minimum.";
            return;
        }
        int added = 0;
        foreach (var r in res.Data.Take(40))
        {
            var kd = r.GetString("KODE_BARANG", "");
            if (string.IsNullOrWhiteSpace(kd)) kd = r.GetString("kodeBarang", "");
            if (string.IsNullOrWhiteSpace(kd) || Lines.Any(x => string.Equals(x.KodeBarang, kd, StringComparison.OrdinalIgnoreCase)))
                continue;
            var nm = r.GetString("NAMA_BARANG", "");
            if (string.IsNullOrWhiteSpace(nm)) nm = r.GetString("namaBarang", kd);
            var sat = r.GetString("SATUAN", "");
            if (string.IsNullOrWhiteSpace(sat)) sat = r.GetString("satuan", "PCS");
            var hb = r.GetDecimal("HRG_BELI");
            if (hb == 0m) hb = r.GetDecimal("hrgBeli");
            var hj = r.GetDecimal("HRG_JUAL");
            if (hj == 0m) hj = r.GetDecimal("hrgJual");
            var stok = r.GetDecimal("STOK_AKHIR");
            var sug = r.GetDecimal("SUGGEST_QTY");
            var line = new PurchaseLineVm(RecalcTotals)
            {
                KodeBarang = kd,
                NamaBarang = nm,
                Satuan = sat,
                StokAkhir = stok,
                HrgBeliLama = hb,
                Qty = Math.Max(1m, sug)
            };
            line.InitializePrices(hb, hj);
            Lines.Add(line);
            added++;
        }
        SelectedLine ??= Lines.FirstOrDefault();
        StatusMessage = added > 0 ? $"Menambahkan {added} barang stok minimum." : "Tidak ada tambahan barang stok minimum.";
    }

    public string BuildKeterangan()
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(Catatan)) parts.Add(Catatan.Trim());
        parts.Add($"Antar: {TglAntar:dd/MM/yyyy}");
        if (!string.IsNullOrWhiteSpace(BagPembelian)) parts.Add($"Bag: {BagPembelian.Trim()}");
        return string.Join(" · ", parts);
    }

    public CreatePurchaseRequest BuildCreateRequest() => new()
    {
        KodePemasok = SelectedSupplier?.Kode ?? string.Empty,
        NoFaktur = IsOrderOnly || string.IsNullOrWhiteSpace(NoFaktur) ? null : NoFaktur.Trim(),
        CaraBayar = IsOrderOnly ? "Tunai" : CaraBayar,
        KodeGudang = SelectedWarehouse?.Kode ?? "GD01",
        Keterangan = BuildKeterangan(),
        Potongan = Potongan,
        BiayaLain = BiayaLain,
        BiayaAdminPersen = IsNonCashPayment ? BiayaAdminPersen : 0m,
        BiayaAdmin = IsNonCashPayment ? BiayaAdmin : 0m,
        KodeBank = (IsNonCashPayment || IsGiroPayment) ? SelectedBank?.Kode : null,
        NoRef = IsNonCashPayment && !string.IsNullOrWhiteSpace(NoRefBayar) ? NoRefBayar.Trim() : null,
        NoBg = IsGiroPayment && !string.IsNullOrWhiteSpace(NoBg) ? NoBg.Trim() : null,
        JmlBg = IsGiroPayment ? JmlBg : 0m,
        TglBg = IsGiroPayment ? TglCairBg.Date : null,
        JmlBayar = IsOrderOnly ? 0m : Bayar,
        JmlCicilan = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? Math.Max(1, JmlCicilan) : 0,
        JenisCicilan = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? SelectedJenisCicilan : null,
        TglJatuhTempo = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? TglJatuhTempo.Date : null,
        IsOrderOnly = IsOrderOnly,
        Items = Lines.Select(l => new PurchaseItemRequest
        {
            KodeBarang = l.KodeBarang,
            Qty = l.Qty,
            HargaBeli = l.HrgBeli,
            HargaJual = UpdateHargaJual && l.HrgJual > 0m ? l.HrgJual : null,
            Diskon = l.DiskonNominal,
            ExpDate = l.ExpDate?.Date
        }).ToList()
    };

    public ReceiveOrderRequest BuildReceiveRequest() => new()
    {
        KodeGudang = SelectedWarehouse?.Kode ?? "GD01",
        NoFaktur = string.IsNullOrWhiteSpace(NoFaktur) ? null : NoFaktur.Trim(),
        CaraBayar = CaraBayar,
        Potongan = Potongan,
        BiayaLain = BiayaLain,
        BiayaAdminPersen = IsNonCashPayment ? BiayaAdminPersen : 0m,
        BiayaAdmin = IsNonCashPayment ? BiayaAdmin : 0m,
        KodeBank = (IsNonCashPayment || IsGiroPayment) ? SelectedBank?.Kode : null,
        NoRef = IsNonCashPayment && !string.IsNullOrWhiteSpace(NoRefBayar) ? NoRefBayar.Trim() : null,
        NoBg = IsGiroPayment && !string.IsNullOrWhiteSpace(NoBg) ? NoBg.Trim() : null,
        JmlBg = IsGiroPayment ? JmlBg : 0m,
        TglBg = IsGiroPayment ? TglCairBg.Date : null,
        JmlBayar = Bayar,
        JmlCicilan = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? Math.Max(1, JmlCicilan) : 0,
        JenisCicilan = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? SelectedJenisCicilan : null,
        TglJatuhTempo = (ShowCreditFields || (ShowGiroFields && Sisa > 0m)) ? TglJatuhTempo.Date : null,
        Catatan = BuildKeterangan(),
        Items = Lines.Select(l => new PurchaseItemRequest
        {
            KodeBarang = l.KodeBarang,
            Qty = l.Qty,
            HargaBeli = l.HrgBeli,
            HargaJual = UpdateHargaJual && l.HrgJual > 0m ? l.HrgJual : null,
            Diskon = l.DiskonNominal,
            ExpDate = l.ExpDate?.Date
        }).ToList()
    };

    public string? Validate()
    {
        if (SelectedSupplier is null || string.IsNullOrWhiteSpace(SelectedSupplier.Kode))
            return "Pemasok wajib dipilih.";
        if (Lines.Count == 0)
            return "Daftar barang masih kosong.";
        if (Lines.Any(l => l.Qty <= 0m))
            return "Semua baris barang harus memiliki Qty > 0.";
        if (Lines.Any(l => l.HrgBeli < 0m))
            return "Harga beli tidak boleh negatif.";
        if (IsReceiptMode && IsGiroPayment)
        {
            if (string.IsNullOrWhiteSpace(NoBg))
                return "Nomor Bilyet Giro wajib diisi.";
            if (JmlBg <= 0m)
                return "Nominal Bilyet Giro harus lebih dari 0.";
        }
        return null;
    }

    public async Task<(bool Success, string? Notrans, string? Error)> SaveAsync()
    {
        if (IsBusy) return (false, null, "Sedang memproses...");
        var err = Validate();
        if (err is not null)
        {
            ErrorMessage = err;
            return (false, null, err);
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            if (HasLinkedPo && !IsOrderOnly)
            {
                var r = await _apiClient.ReceiveOrderWithBodyAsync(LinkedPoNotrans!, BuildReceiveRequest());
                if (!r.Success)
                {
                    ErrorMessage = r.Error ?? "Gagal menerima PO.";
                    return (false, null, ErrorMessage);
                }
                return (true, LinkedPoNotrans, null);
            }

            var req = BuildCreateRequest();
            var res = await _apiClient.PostAsync("/api/purchasing/receipts", req);
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menyimpan transaksi pembelian.";
                return (false, null, ErrorMessage);
            }
            string? no = null;
            if (res.Data is JsonElement je && je.ValueKind == JsonValueKind.Object)
            {
                if (je.TryGetProperty("notrans", out var n1)) no = n1.GetString();
                else if (je.TryGetProperty("NOTRANS", out var n2)) no = n2.GetString();
            }
            return (true, no, null);
        }
        finally { IsBusy = false; }
    }

    private void ReindexLines()
    {
        for (int i = 0; i < Lines.Count; i++)
            Lines[i].Index = i + 1;
    }

    public void RecalcTotals()
    {
        _isSyncingTotals = true;
        try
        {
            Subtotal = Lines.Sum(l => l.SubTotal);
            if (DiskonFakturPercent > 0m)
                Potongan = Math.Round(Subtotal * DiskonFakturPercent / 100m, 0);
            var baseTotal = Math.Max(0m, Subtotal - Potongan + BiayaLain);
            if (IsNonCashPayment && BiayaAdminPersen > 0m)
                BiayaAdmin = Math.Round(baseTotal * BiayaAdminPersen / 100m, 0);
            var effectiveAdmin = IsNonCashPayment ? BiayaAdmin : 0m;
            GrandTotal = Math.Max(0m, baseTotal + effectiveAdmin);

            if (!IsOrderOnly)
            {
                if (IsCashPayment || IsNonCashPayment)
                    Bayar = GrandTotal;
                else if (IsGiroPayment && JmlBg == 0m && Bayar == 0m)
                    JmlBg = GrandTotal;
            }

            Sisa = IsGiroPayment
                ? Math.Max(0m, GrandTotal - Bayar - JmlBg)
                : Math.Max(0m, GrandTotal - Bayar);
        }
        finally { _isSyncingTotals = false; }

        OnPropertyChanged(nameof(SubtotalText));
        OnPropertyChanged(nameof(GrandTotalText));
        OnPropertyChanged(nameof(SisaText));
        OnPropertyChanged(nameof(SisaLabel));
        OnPropertyChanged(nameof(SisaDisplayText));
        OnPropertyChanged(nameof(CreditSchedulePreviewText));
        OnPropertyChanged(nameof(GiroPreviewText));
        OnPropertyChanged(nameof(HasGiroShortfall));
        OnPropertyChanged(nameof(TotalItemSummary));
        OnPropertyChanged(nameof(PotonganDouble));
        OnPropertyChanged(nameof(DiskonFakturPercentDouble));
        OnPropertyChanged(nameof(BiayaLainDouble));
        OnPropertyChanged(nameof(BiayaAdminPersenDouble));
        OnPropertyChanged(nameof(BiayaAdminDouble));
        OnPropertyChanged(nameof(JmlBgDouble));
        OnPropertyChanged(nameof(BayarDouble));
    }

    partial void OnDiskonFakturPercentChanged(decimal value)
    {
        if (_isSyncingTotals) return;
        _isSyncingTotals = true;
        try { Potongan = Math.Round(Subtotal * Math.Clamp(value, 0m, 100m) / 100m, 0); }
        finally { _isSyncingTotals = false; }
        RecalcTotals();
    }

    partial void OnPotonganChanged(decimal value)
    {
        if (_isSyncingTotals) return;
        _isSyncingTotals = true;
        try { DiskonFakturPercent = Subtotal > 0m ? Math.Round(value / Subtotal * 100m, 2) : 0m; }
        finally { _isSyncingTotals = false; }
        RecalcTotals();
    }

    partial void OnBiayaLainChanged(decimal value)
    {
        if (!_isSyncingTotals) RecalcTotals();
    }

    partial void OnBiayaAdminPersenChanged(decimal value)
    {
        if (_isSyncingTotals) return;
        _isSyncingTotals = true;
        try
        {
            var baseTotal = Math.Max(0m, Subtotal - Potongan + BiayaLain);
            BiayaAdmin = Math.Round(baseTotal * Math.Clamp(value, 0m, 100m) / 100m, 0);
        }
        finally { _isSyncingTotals = false; }
        RecalcTotals();
    }

    partial void OnBiayaAdminChanged(decimal value)
    {
        if (_isSyncingTotals) return;
        _isSyncingTotals = true;
        try
        {
            var baseTotal = Math.Max(0m, Subtotal - Potongan + BiayaLain);
            BiayaAdminPersen = baseTotal > 0m ? Math.Round(value / baseTotal * 100m, 2) : 0m;
        }
        finally { _isSyncingTotals = false; }
        RecalcTotals();
    }

    partial void OnJmlBgChanged(decimal value)
    {
        if (!_isSyncingTotals) RecalcTotals();
    }

    partial void OnJmlCicilanChanged(int value)
    {
        OnPropertyChanged(nameof(CreditSchedulePreviewText));
        OnPropertyChanged(nameof(JmlCicilanDouble));
    }

    partial void OnSelectedJenisCicilanChanged(string value) =>
        OnPropertyChanged(nameof(CreditSchedulePreviewText));

    partial void OnTglJatuhTempoChanged(DateTimeOffset value) =>
        OnPropertyChanged(nameof(CreditSchedulePreviewText));

    partial void OnTglCairBgChanged(DateTimeOffset value) =>
        OnPropertyChanged(nameof(GiroPreviewText));

    partial void OnNoBgChanged(string value) =>
        OnPropertyChanged(nameof(GiroPreviewText));

    partial void OnBayarChanged(decimal value)
    {
        if (!_isSyncingTotals)
        {
            Sisa = IsGiroPayment
                ? Math.Max(0m, GrandTotal - value - JmlBg)
                : Math.Max(0m, GrandTotal - value);
            OnPropertyChanged(nameof(SisaText));
            OnPropertyChanged(nameof(SisaLabel));
            OnPropertyChanged(nameof(SisaDisplayText));
            OnPropertyChanged(nameof(CreditSchedulePreviewText));
            OnPropertyChanged(nameof(HasGiroShortfall));
            OnPropertyChanged(nameof(BayarDouble));
        }
    }

    partial void OnCaraBayarChanged(string value)
    {
        _isSyncingTotals = true;
        try
        {
            if (string.Equals(value, "Tunai", StringComparison.OrdinalIgnoreCase))
            {
                BiayaAdmin = 0m;
                BiayaAdminPersen = 0m;
                JmlBg = 0m;
            }
            else if (string.Equals(value, "Transfer", StringComparison.OrdinalIgnoreCase))
            {
                JmlBg = 0m;
            }
            else if (string.Equals(value, "Kredit", StringComparison.OrdinalIgnoreCase))
            {
                BiayaAdmin = 0m;
                BiayaAdminPersen = 0m;
                JmlBg = 0m;
                Bayar = 0m;
            }
            else if (string.Equals(value, "Giro", StringComparison.OrdinalIgnoreCase))
            {
                BiayaAdmin = 0m;
                BiayaAdminPersen = 0m;
                Bayar = 0m;
                JmlBg = Math.Max(0m, Subtotal - Potongan + BiayaLain);
            }
        }
        finally { _isSyncingTotals = false; }
        RecalcTotals();
    }

    private static string GetJsonStr(JsonElement obj, params string[] keys)
    {
        foreach (var p in obj.EnumerateObject())
        {
            foreach (var k in keys)
            {
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString()?.Trim() ?? string.Empty;
                    if (p.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return string.Empty;
                    return p.Value.ToString();
                }
            }
        }
        return string.Empty;
    }

    private static decimal GetJsonDec(JsonElement obj, params string[] keys)
    {
        foreach (var p in obj.EnumerateObject())
        {
            foreach (var k in keys)
            {
                if (string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase))
                {
                    if (p.Value.ValueKind == JsonValueKind.Number && p.Value.TryGetDecimal(out var d)) return d;
                    return decimal.TryParse(p.Value.ToString(), out var parsed) ? parsed : 0m;
                }
            }
        }
        return 0m;
    }

    partial void OnSelectedLineChanged(PurchaseLineVm? value)
    {
        SelectedItemLevels.Clear();
        SelectedItemTiers.Clear();
        if (value is not null)
        {
            foreach (var lv in value.Levels.Where(l => l.Harga > 0m).OrderBy(l => l.Level))
                SelectedItemLevels.Add($"Level {lv.Level}: Rp {lv.Harga.ToString("N0", IdCulture)} (min {lv.MinQty:0.##})");
            foreach (var tr in value.Tiers.Where(t => t.Harga > 0m && (t.QtyDari > 0m || t.QtySampai > 0m)).OrderBy(t => t.QtyDari))
                SelectedItemTiers.Add($"{tr.QtyDari:0.##}–{tr.QtySampai:0.##}: Rp {tr.Harga.ToString("N0", IdCulture)}");
        }
    }
}
