using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

namespace WinUI3Template.ViewModels.Dialogs;

public sealed partial class PriceLevelRow : ObservableObject
{
    private readonly Func<decimal> _getHrgJual;
    private bool _syncing;

    public int Level { get; }
    public string Label => $"Level {Level}";

    [ObservableProperty] private double _discountPercent;
    [ObservableProperty] private double _price;

    public PriceLevelRow(int level, Func<decimal> getHrgJual)
    {
        Level = level;
        _getHrgJual = getHrgJual;
    }

    partial void OnDiscountPercentChanged(double value)
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            var hj = _getHrgJual();
            if (hj > 0m)
                Price = (double)ItemPricingCalculator.ComputeLevelPrice(hj, ItemPricingCalculator.SafeSignedDecimal(value));
        }
        finally { _syncing = false; }
    }

    partial void OnPriceChanged(double value)
    {
        if (_syncing) return;
        _syncing = true;
        try
        {
            var hj = _getHrgJual();
            if (hj > 0m)
                DiscountPercent = (double)ItemPricingCalculator.ComputeLevelDiscountPercent(hj, ItemPricingCalculator.SafeDecimal(value));
        }
        finally { _syncing = false; }
    }

    public void LoadValues(decimal marginPercent, decimal levelPrice)
    {
        _syncing = true;
        try
        {
            DiscountPercent = (double)marginPercent;
            Price = (double)levelPrice;
        }
        finally { _syncing = false; }
    }

    public void RecalculateFromSellingPrice(decimal hrgJual)
    {
        if (hrgJual <= 0m || DiscountPercent == 0d) return;
        _syncing = true;
        try
        {
            Price = (double)ItemPricingCalculator.ComputeLevelPrice(hrgJual, ItemPricingCalculator.SafeSignedDecimal(DiscountPercent));
        }
        finally { _syncing = false; }
    }
}

public sealed partial class PriceTierRow : ObservableObject
{
    public int Tier { get; }
    public string Label => $"Tingkat {Tier}";

    [ObservableProperty] private double _minQty;
    [ObservableProperty] private double _maxQty;
    [ObservableProperty] private double _price;

    public PriceTierRow(int tier) => Tier = tier;
}

public sealed class UnitConversionRow
{
    public string KodeSatuan { get; set; } = string.Empty;
    public int JmlKonversi { get; set; } = 1;
    public decimal HrgPersatuan { get; set; }
    public string SBarcode { get; set; } = string.Empty;

    public string HrgText => $"Rp {HrgPersatuan.ToString("N0", CultureInfo.GetCultureInfo("id-ID"))}";
    public string KonversiText => $"1 {KodeSatuan} = {JmlKonversi:N0}";
}

public sealed class BundleComponentRow
{
    public string KodeBarang { get; set; } = string.Empty;
    public string NamaBarang { get; set; } = string.Empty;
    public string Satuan { get; set; } = "PCS";
    public decimal Jml { get; set; } = 1;
    public decimal HrgJual { get; set; }

    public string JmlText => $"{Jml:N0} {Satuan}";
}

public sealed partial class ItemEditorViewModel : ObservableObject
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;

    private bool _isPricingCalc;
    private bool _isLoadingRef;
    private bool _isInitializing;
    private string? _pendingImagePath;

    public bool IsNew { get; private set; } = true;
    public bool SavedAtLeastOnce { get; private set; }
    public string? LastSavedKode { get; private set; }

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _errorMessage;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private string _dialogTitle = "Tambah Barang Baru";

    // Flags
    [ObservableProperty] private bool _aktif = true;
    [ObservableProperty] private bool _cekFisik;
    [ObservableProperty] private bool _stPoin;
    [ObservableProperty] private bool _dptVoucher = true;
    [ObservableProperty] private bool _konsinyasi;

    // Identitas umum
    [ObservableProperty] private string _kodeBarang = string.Empty;
    [ObservableProperty] private string _kodeCari = string.Empty;
    [ObservableProperty] private string _barcode = string.Empty;
    [ObservableProperty] private string _barcode2 = string.Empty;
    [ObservableProperty] private string _namaBarang = string.Empty;
    [ObservableProperty] private string _alias = string.Empty;
    [ObservableProperty] private string _jenis = "Barang";
    [ObservableProperty] private string _thnProduksi = DateTime.Today.Year.ToString();
    [ObservableProperty] private double _poinPenukaran;
    [ObservableProperty] private string _keterangan = string.Empty;

    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _selectedDivisi;
    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _selectedKelompok;
    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _selectedSatuan;
    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _selectedRak;
    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _selectedPemasok;

    // Gambar
    [ObservableProperty] private string? _imagePreviewPath;
    [ObservableProperty] private bool _hasImage;
    [ObservableProperty] private bool _imageRemoved;

    // Tab 1: Stok & Harga
    [ObservableProperty] private double _stokMin;
    [ObservableProperty] private double _stokMaks;
    [ObservableProperty] private double _jmlReorder = 1;
    [ObservableProperty] private double _stokAwal;
    [ObservableProperty] private double _stokMasuk;
    [ObservableProperty] private double _stokKeluar;
    [ObservableProperty] private double _stokOpname;
    [ObservableProperty] private double _stokAkhir;
    [ObservableProperty] private string _tglBeliAkhirText = "-";
    [ObservableProperty] private bool _hasExpired;
    [ObservableProperty] private DateTimeOffset _expiredDate = DateTimeOffset.Now.AddYears(1);
    [ObservableProperty] private double _hrgBeli;
    [ObservableProperty] private double _marginPercent;
    [ObservableProperty] private double _labaRp;
    [ObservableProperty] private double _hrgJual;
    [ObservableProperty] private double _hpp;
    [ObservableProperty] private double _poin;
    [ObservableProperty] private double _komisi;

    // Tab 3: Tambah satuan inline
    [ObservableProperty] private WinUI3Template.ViewModels.Pages.FilterOption? _newUnitOption;
    [ObservableProperty] private double _newUnitKonversi = 12;
    [ObservableProperty] private double _newUnitHarga;
    [ObservableProperty] private string _newUnitBarcode = string.Empty;

    // Tab 5: Tambah komponen bundle
    [ObservableProperty] private string _bundleSearchQuery = string.Empty;
    [ObservableProperty] private double _bundleQty = 1;
    [ObservableProperty] private ItemDto? _selectedBundleCandidate;

    public bool IsBundleType => string.Equals(Jenis, "Barang Gabungan", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<string> JenisOptions { get; } = ["Barang", "BHP", "Barang Gabungan", "Jasa"];
    public ObservableCollection<WinUI3Template.ViewModels.Pages.FilterOption> DivisiOptions { get; } = [];
    public ObservableCollection<WinUI3Template.ViewModels.Pages.FilterOption> KelompokOptions { get; } = [];
    public ObservableCollection<WinUI3Template.ViewModels.Pages.FilterOption> SatuanOptions { get; } = [];
    public ObservableCollection<WinUI3Template.ViewModels.Pages.FilterOption> RakOptions { get; } = [];
    public ObservableCollection<WinUI3Template.ViewModels.Pages.FilterOption> PemasokOptions { get; } = [];

    public ObservableCollection<PriceLevelRow> PriceLevels { get; } = [];
    public ObservableCollection<PriceTierRow> PriceTiers { get; } = [];
    public ObservableCollection<UnitConversionRow> UnitConversions { get; } = [];
    public ObservableCollection<BundleComponentRow> BundleComponents { get; } = [];
    public ObservableCollection<ItemDto> BundleSearchResults { get; } = [];

    private readonly List<WinUI3Template.ViewModels.Pages.FilterOption> _allKelompok = [];

    public ItemEditorViewModel(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        for (int i = 1; i <= 5; i++)
        {
            PriceLevels.Add(new PriceLevelRow(i, () => ItemPricingCalculator.SafeDecimal(HrgJual)));
            PriceTiers.Add(new PriceTierRow(i));
        }
    }

    partial void OnJenisChanged(string value) => OnPropertyChanged(nameof(IsBundleType));

    partial void OnKodeBarangChanged(string value)
    {
        if (IsNew && !_isInitializing)
            Barcode = value;
    }

    partial void OnSelectedDivisiChanged(WinUI3Template.ViewModels.Pages.FilterOption? value)
    {
        if (_isLoadingRef || _isInitializing) return;
        RebuildKelompokOptions(value?.Kode);
        if (IsNew)
            _ = GenerateNextPluAsync();
    }

    partial void OnSelectedKelompokChanged(WinUI3Template.ViewModels.Pages.FilterOption? value)
    {
        if (_isLoadingRef || _isInitializing) return;
        if (IsNew && value is not null)
            _ = GenerateNextPluAsync();
    }

    partial void OnHrgBeliChanged(double value)
    {
        if (_isPricingCalc || _isInitializing) return;
        _isPricingCalc = true;
        try
        {
            var hb = ItemPricingCalculator.SafeDecimal(value);
            var hj = ItemPricingCalculator.SafeDecimal(HrgJual);
            if (IsNew) Hpp = (double)hb;
            if (hj > 0m)
            {
                MarginPercent = (double)ItemPricingCalculator.ComputeMarkupPercent(hb, hj);
                LabaRp = (double)ItemPricingCalculator.ComputeProfit(hb, hj);
            }
            else if (hb > 0m && MarginPercent != 0d)
            {
                var newHj = ItemPricingCalculator.ComputeSellingPriceFromMarkup(hb, ItemPricingCalculator.SafeSignedDecimal(MarginPercent));
                HrgJual = (double)newHj;
                LabaRp = (double)ItemPricingCalculator.ComputeProfit(hb, newHj);
                RecalcLevelPrices(newHj);
            }
        }
        finally { _isPricingCalc = false; }
    }

    partial void OnMarginPercentChanged(double value)
    {
        if (_isPricingCalc || _isInitializing) return;
        _isPricingCalc = true;
        try
        {
            var hb = ItemPricingCalculator.SafeDecimal(HrgBeli);
            if (hb > 0m)
            {
                var hj = ItemPricingCalculator.ComputeSellingPriceFromMarkup(hb, ItemPricingCalculator.SafeSignedDecimal(value));
                HrgJual = (double)hj;
                LabaRp = (double)ItemPricingCalculator.ComputeProfit(hb, hj);
                RecalcLevelPrices(hj);
            }
        }
        finally { _isPricingCalc = false; }
    }

    partial void OnLabaRpChanged(double value)
    {
        if (_isPricingCalc || _isInitializing) return;
        _isPricingCalc = true;
        try
        {
            var hb = ItemPricingCalculator.SafeDecimal(HrgBeli);
            var laba = ItemPricingCalculator.SafeSignedDecimal(value);
            var hj = ItemPricingCalculator.ComputeSellingPriceFromProfit(hb, laba);
            HrgJual = (double)hj;
            MarginPercent = (double)ItemPricingCalculator.ComputeMarkupPercent(hb, hj);
            RecalcLevelPrices(hj);
        }
        finally { _isPricingCalc = false; }
    }

    partial void OnHrgJualChanged(double value)
    {
        if (_isPricingCalc || _isInitializing) return;
        _isPricingCalc = true;
        try
        {
            var hb = ItemPricingCalculator.SafeDecimal(HrgBeli);
            var hj = ItemPricingCalculator.SafeDecimal(value);
            MarginPercent = (double)ItemPricingCalculator.ComputeMarkupPercent(hb, hj);
            LabaRp = (double)ItemPricingCalculator.ComputeProfit(hb, hj);
            RecalcLevelPrices(hj);
        }
        finally { _isPricingCalc = false; }
    }

    private void RecalcLevelPrices(decimal hrgJual)
    {
        foreach (var lv in PriceLevels)
            lv.RecalculateFromSellingPrice(hrgJual);
    }

    public async Task InitializeAsync(string? editKode = null)
    {
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        _isInitializing = true;
        try
        {
            await LoadReferencesAsync();
            if (string.IsNullOrWhiteSpace(editKode))
            {
                ResetForNew();
                await GenerateNextPluAsync();
            }
            else
            {
                await LoadExistingAsync(editKode);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Gagal menyiapkan form barang: {ex.Message}";
        }
        finally
        {
            _isInitializing = false;
            IsBusy = false;
        }
    }

    public async Task ResetAndGenerateNextAsync()
    {
        _isInitializing = true;
        try
        {
            ErrorMessage = null;
            StatusMessage = "Barang sebelumnya tersimpan. Siap menambah barang baru.";
            ResetForNew();
            await GenerateNextPluAsync();
        }
        finally
        {
            _isInitializing = false;
        }
    }

    private void ResetForNew()
    {
        IsNew = true;
        DialogTitle = "Tambah Barang Baru";
        Aktif = true;
        CekFisik = false;
        StPoin = false;
        DptVoucher = true;
        Konsinyasi = false;
        KodeBarang = string.Empty;
        KodeCari = string.Empty;
        Barcode = string.Empty;
        Barcode2 = string.Empty;
        NamaBarang = string.Empty;
        Alias = string.Empty;
        Jenis = "Barang";
        ThnProduksi = DateTime.Today.Year.ToString();
        PoinPenukaran = 0;
        Keterangan = string.Empty;
        StokMin = 0;
        StokMaks = 0;
        JmlReorder = 1;
        StokAwal = 0;
        StokMasuk = 0;
        StokKeluar = 0;
        StokOpname = 0;
        StokAkhir = 0;
        TglBeliAkhirText = "-";
        HasExpired = false;
        ExpiredDate = DateTimeOffset.Now.AddYears(1);

        _isPricingCalc = true;
        HrgBeli = 0;
        MarginPercent = 0;
        LabaRp = 0;
        HrgJual = 0;
        Hpp = 0;
        _isPricingCalc = false;

        Poin = 0;
        Komisi = 0;
        _pendingImagePath = null;
        ImagePreviewPath = null;
        HasImage = false;
        ImageRemoved = false;

        foreach (var lv in PriceLevels) lv.LoadValues(0m, 0m);
        foreach (var t in PriceTiers) { t.MinQty = 0; t.MaxQty = 0; t.Price = 0; }
        UnitConversions.Clear();
        BundleComponents.Clear();

        if (SelectedDivisi is null && DivisiOptions.Count > 0) SelectedDivisi = DivisiOptions[0];
        RebuildKelompokOptions(SelectedDivisi?.Kode);
        if (SelectedKelompok is null && KelompokOptions.Count > 0) SelectedKelompok = KelompokOptions[0];
        SelectedSatuan = SatuanOptions.FirstOrDefault(s => string.Equals(s.Kode, "PCS", StringComparison.OrdinalIgnoreCase))
            ?? SatuanOptions.FirstOrDefault();
    }

    private async Task LoadExistingAsync(string kode)
    {
        IsNew = false;
        DialogTitle = $"Edit Barang — {kode}";
        var res = await _apiClient.GetItemDetailAsync(kode);
        if (!res.Success || res.Data is null)
        {
            ErrorMessage = res.Error ?? "Gagal memuat detail barang.";
            return;
        }

        var el = res.Data.Item;
        KodeBarang = GetStr(el, "KODE_BARANG");
        KodeCari = GetStr(el, "KODE_CARI");
        Barcode = GetStr(el, "BARCODE");
        Barcode2 = GetStr(el, "BARCODE2");
        NamaBarang = GetStr(el, "NAMA_BARANG");
        Alias = GetStr(el, "ALIAS");
        var jns = GetStr(el, "JENIS");
        Jenis = string.IsNullOrWhiteSpace(jns) ? "Barang" : jns;
        ThnProduksi = GetStr(el, "THN_PRODUKSI", DateTime.Today.Year.ToString());
        Keterangan = GetStr(el, "KETERANGAN");

        var divKode = GetStr(el, "DIVISI");
        SelectedDivisi = DivisiOptions.FirstOrDefault(d => string.Equals(d.Kode, divKode, StringComparison.OrdinalIgnoreCase)) ?? DivisiOptions.FirstOrDefault();
        RebuildKelompokOptions(SelectedDivisi?.Kode);
        var kelKode = GetStr(el, "KELOMPOK");
        SelectedKelompok = KelompokOptions.FirstOrDefault(k => string.Equals(k.Kode, kelKode, StringComparison.OrdinalIgnoreCase))
            ?? _allKelompok.FirstOrDefault(k => string.Equals(k.Kode, kelKode, StringComparison.OrdinalIgnoreCase));
        if (SelectedKelompok is not null && !KelompokOptions.Contains(SelectedKelompok))
            KelompokOptions.Add(SelectedKelompok);

        var satKode = GetStr(el, "SATUAN", "PCS");
        SelectedSatuan = SatuanOptions.FirstOrDefault(s => string.Equals(s.Kode, satKode, StringComparison.OrdinalIgnoreCase)) ?? SatuanOptions.FirstOrDefault();
        var rakKode = GetStr(el, "KODE_RAK");
        SelectedRak = RakOptions.FirstOrDefault(r => string.Equals(r.Kode, rakKode, StringComparison.OrdinalIgnoreCase));
        var pemKode = GetStr(el, "PEMASOK");
        SelectedPemasok = PemasokOptions.FirstOrDefault(p => string.Equals(p.Kode, pemKode, StringComparison.OrdinalIgnoreCase));

        Aktif = GetInt(el, "AKTIF", 1) == 1;
        CekFisik = GetInt(el, "CEKFISIK") == 1;
        StPoin = GetInt(el, "STPOIN") == 1;
        DptVoucher = GetInt(el, "DPT_VOUCHER") == 1;
        Konsinyasi = GetInt(el, "KONSINYASI") == 1;
        Poin = GetInt(el, "POIN");
        PoinPenukaran = GetInt(el, "POIN_PENUKARAN");
        Komisi = GetInt(el, "KOMISI");

        StokMin = (double)GetDec(el, "STOK_MIN");
        StokMaks = (double)GetDec(el, "STOK_MAKS");
        JmlReorder = (double)GetDec(el, "JML_REORDER");
        StokAwal = (double)GetDec(el, "STOK_AWAL");
        StokMasuk = (double)GetDec(el, "STOK_MASUK");
        StokKeluar = (double)GetDec(el, "STOK_KELUAR");
        StokOpname = (double)GetDec(el, "STOK_OPNAME");
        StokAkhir = (double)GetDec(el, "STOK_AKHIR");

        var tglBeli = GetStr(el, "TGL_BELI_AKHIR");
        TglBeliAkhirText = DateTime.TryParse(tglBeli, out var dtBeli) ? dtBeli.ToString("dd MMM yyyy", IdCulture) : "-";

        var expStr = GetStr(el, "EXP");
        if (DateTime.TryParse(expStr, out var dtExp))
        {
            HasExpired = true;
            ExpiredDate = new DateTimeOffset(dtExp.Date);
        }
        else
        {
            HasExpired = false;
        }

        _isPricingCalc = true;
        var hb = GetDec(el, "HRG_BELI");
        var hj = GetDec(el, "HRG_JUAL");
        var mrg = GetDec(el, "MARGIN");
        HrgBeli = (double)hb;
        HrgJual = (double)hj;
        MarginPercent = (double)(mrg != 0m ? mrg : ItemPricingCalculator.ComputeMarkupPercent(hb, hj));
        LabaRp = (double)ItemPricingCalculator.ComputeProfit(hb, hj);
        Hpp = (double)GetDec(el, "HPP");
        _isPricingCalc = false;

        for (int i = 0; i < 5; i++)
        {
            var lv = i + 1;
            PriceLevels[i].LoadValues(GetDec(el, $"MARGIN{lv}"), GetDec(el, $"LEVELHRG{lv}"));
            PriceTiers[i].MinQty = (double)GetDec(el, $"HTINGKAT{lv}MIN");
            PriceTiers[i].MaxQty = (double)GetDec(el, $"HTINGKAT{lv}MAX");
            PriceTiers[i].Price = (double)GetDec(el, $"HRGTINGKAT{lv}");
        }

        UnitConversions.Clear();
        foreach (var u in res.Data.KonversiSatuan)
        {
            UnitConversions.Add(new UnitConversionRow
            {
                KodeSatuan = DictStr(u, "KODE_SATUAN"),
                JmlKonversi = (int)DictDec(u, "JML_KONVERSI", 1),
                HrgPersatuan = DictDec(u, "HRG_PERSATUAN"),
                SBarcode = DictStr(u, "SBARCODE")
            });
        }

        BundleComponents.Clear();
        foreach (var b in res.Data.BundleComponents)
        {
            BundleComponents.Add(new BundleComponentRow
            {
                KodeBarang = DictStr(b, "KODE_BARANG"),
                NamaBarang = DictStr(b, "NAMA_BARANG"),
                Satuan = DictStr(b, "SATUAN", "PCS"),
                Jml = DictDec(b, "JML", 1),
                HrgJual = DictDec(b, "HRG_JUAL")
            });
        }

        var gbr = GetStr(el, "GAMBAR");
        _pendingImagePath = null;
        ImageRemoved = false;
        if (!string.IsNullOrWhiteSpace(gbr))
        {
            ImagePreviewPath = $"{_apiClient.GetItemImageUrl(KodeBarang)}?t={DateTime.Now.Ticks}";
            HasImage = true;
        }
        else
        {
            ImagePreviewPath = null;
            HasImage = false;
        }
    }

    public async Task LoadReferencesAsync(string? selectDivisi = null, string? selectKelompok = null, string? selectSatuan = null, string? selectRak = null, string? selectPemasok = null)
    {
        _isLoadingRef = true;
        try
        {
            var prevDiv = selectDivisi ?? SelectedDivisi?.Kode;
            var prevKel = selectKelompok ?? SelectedKelompok?.Kode;
            var prevSat = selectSatuan ?? SelectedSatuan?.Kode;
            var prevRak = selectRak ?? SelectedRak?.Kode;
            var prevPem = selectPemasok ?? SelectedPemasok?.Kode;

            var divTask = _apiClient.GetRowsAsync("/api/master/divisions");
            var kelTask = _apiClient.GetRowsAsync("/api/master/groups");
            var satTask = _apiClient.GetRowsAsync("/api/master/units");
            var rakTask = _apiClient.GetRowsAsync("/api/master/racks");
            var pemTask = _apiClient.GetRowsAsync("/api/master/suppliers");
            await Task.WhenAll(divTask, kelTask, satTask, rakTask, pemTask);

            if (divTask.Result.Success && divTask.Result.Data is not null)
            {
                DivisiOptions.Clear();
                foreach (var r in divTask.Result.Data)
                {
                    var k = r.GetString("KODE_DIVISI").Trim();
                    var n = r.GetString("NAMA_DIVISI").Trim();
                    if (!string.IsNullOrEmpty(k))
                        DivisiOptions.Add(new(k, string.IsNullOrEmpty(n) ? k : $"{k} - {n}"));
                }
                SelectedDivisi = DivisiOptions.FirstOrDefault(x => string.Equals(x.Kode, prevDiv, StringComparison.OrdinalIgnoreCase))
                    ?? DivisiOptions.FirstOrDefault();
            }

            if (kelTask.Result.Success && kelTask.Result.Data is not null)
            {
                _allKelompok.Clear();
                foreach (var r in kelTask.Result.Data)
                {
                    var k = r.GetString("KODE_KELOMPOK").Trim();
                    var n = r.GetString("NAMA_KELOMPOK").Trim();
                    var d = r.GetString("KODE_DIVISI").Trim();
                    if (!string.IsNullOrEmpty(k))
                        _allKelompok.Add(new(k, string.IsNullOrEmpty(n) ? k : $"{k} - {n}", d));
                }
                RebuildKelompokOptions(SelectedDivisi?.Kode, prevKel);
            }

            if (satTask.Result.Success && satTask.Result.Data is not null)
            {
                SatuanOptions.Clear();
                foreach (var r in satTask.Result.Data)
                {
                    var k = r.GetString("KODE_SATUAN").Trim();
                    var n = r.GetString("NAMA_SATUAN").Trim();
                    if (!string.IsNullOrEmpty(k))
                        SatuanOptions.Add(new(k, string.IsNullOrEmpty(n) ? k : n));
                }
                SelectedSatuan = SatuanOptions.FirstOrDefault(x => string.Equals(x.Kode, prevSat, StringComparison.OrdinalIgnoreCase))
                    ?? SatuanOptions.FirstOrDefault();
                NewUnitOption ??= SatuanOptions.FirstOrDefault();
            }

            if (rakTask.Result.Success && rakTask.Result.Data is not null)
            {
                RakOptions.Clear();
                RakOptions.Add(new("", "- Tanpa Rak -"));
                foreach (var r in rakTask.Result.Data)
                {
                    var k = r.GetString("KODE_RAK").Trim();
                    var n = r.GetString("NAMA_RAK").Trim();
                    if (!string.IsNullOrEmpty(k))
                        RakOptions.Add(new(k, string.IsNullOrEmpty(n) ? k : $"{k} - {n}"));
                }
                SelectedRak = RakOptions.FirstOrDefault(x => string.Equals(x.Kode, prevRak, StringComparison.OrdinalIgnoreCase))
                    ?? RakOptions.FirstOrDefault();
            }

            if (pemTask.Result.Success && pemTask.Result.Data is not null)
            {
                PemasokOptions.Clear();
                PemasokOptions.Add(new("", "- Tanpa Pemasok -"));
                foreach (var r in pemTask.Result.Data)
                {
                    var k = r.GetString("KODE_PEMASOK").Trim();
                    var n = r.GetString("NAMA_PEMASOK").Trim();
                    if (!string.IsNullOrEmpty(k))
                        PemasokOptions.Add(new(k, string.IsNullOrEmpty(n) ? k : $"{k} - {n}"));
                }
                SelectedPemasok = PemasokOptions.FirstOrDefault(x => string.Equals(x.Kode, prevPem, StringComparison.OrdinalIgnoreCase))
                    ?? PemasokOptions.FirstOrDefault();
            }
        }
        finally
        {
            _isLoadingRef = false;
        }
    }

    private void RebuildKelompokOptions(string? divisiKode, string? keepKode = null)
    {
        var current = keepKode ?? SelectedKelompok?.Kode;
        KelompokOptions.Clear();
        var filtered = string.IsNullOrWhiteSpace(divisiKode)
            ? _allKelompok
            : _allKelompok.Where(g => string.Equals(g.ParentKode, divisiKode, StringComparison.OrdinalIgnoreCase));
        foreach (var g in filtered)
            KelompokOptions.Add(g);

        SelectedKelompok = KelompokOptions.FirstOrDefault(g => string.Equals(g.Kode, current, StringComparison.OrdinalIgnoreCase))
            ?? KelompokOptions.FirstOrDefault();
    }

    public async Task GenerateNextPluAsync()
    {
        var res = await _apiClient.GetNextPluAsync(SelectedDivisi?.Kode, SelectedKelompok?.Kode);
        if (res.Success && res.Data is not null)
        {
            KodeBarang = res.Data.KodeBarang;
            KodeCari = res.Data.KodeCari;
            if (!string.IsNullOrWhiteSpace(res.Data.Barcode))
                Barcode = res.Data.Barcode;
        }
    }

    public void SetPendingImage(string filePath)
    {
        _pendingImagePath = filePath;
        ImagePreviewPath = filePath;
        HasImage = true;
        ImageRemoved = false;
    }

    public void ClearImage()
    {
        _pendingImagePath = null;
        ImagePreviewPath = null;
        HasImage = false;
        ImageRemoved = true;
    }

    public async Task<bool> AddUnitAsync()
    {
        ErrorMessage = null;
        var satKode = NewUnitOption?.Kode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(satKode))
        {
            ErrorMessage = "Pilih satuan konversi terlebih dahulu.";
            return false;
        }
        int konv = Math.Max(1, (int)Math.Round(ItemPricingCalculator.SafeDecimal(NewUnitKonversi)));
        decimal hrg = ItemPricingCalculator.SafeDecimal(NewUnitHarga);
        string bc = NewUnitBarcode.Trim();

        if (!IsNew && !string.IsNullOrWhiteSpace(KodeBarang))
        {
            var res = await _apiClient.AddItemUnitAsync(KodeBarang.Trim(), new UnitConversionRequest
            {
                KodeSatuan = satKode,
                JmlKonversi = konv,
                HrgPersatuan = hrg,
                SBarcode = bc
            });
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menambahkan satuan konversi.";
                return false;
            }
        }

        var existing = UnitConversions.FirstOrDefault(u => string.Equals(u.KodeSatuan, satKode, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) UnitConversions.Remove(existing);
        UnitConversions.Add(new UnitConversionRow
        {
            KodeSatuan = satKode,
            JmlKonversi = konv,
            HrgPersatuan = hrg,
            SBarcode = bc
        });
        NewUnitBarcode = string.Empty;
        StatusMessage = $"Satuan {satKode} ditambahkan.";
        return true;
    }

    public async Task RemoveUnitAsync(UnitConversionRow row)
    {
        if (!IsNew && !string.IsNullOrWhiteSpace(KodeBarang))
        {
            var res = await _apiClient.DeleteItemUnitAsync(KodeBarang.Trim(), row.KodeSatuan);
            if (!res.Success)
            {
                ErrorMessage = res.Error ?? "Gagal menghapus satuan konversi.";
                return;
            }
        }
        UnitConversions.Remove(row);
    }

    public async Task SearchBundleCandidatesAsync()
    {
        var q = BundleSearchQuery.Trim();
        var res = await _apiClient.GetItemsAsync(query: q, page: 1, limit: 15);
        BundleSearchResults.Clear();
        if (res.Success && res.Data is not null)
        {
            foreach (var item in res.Data)
            {
                if (!string.Equals(item.KodeBarang, KodeBarang, StringComparison.OrdinalIgnoreCase))
                    BundleSearchResults.Add(item);
            }
        }
    }

    public void AddBundleComponent(ItemDto item)
    {
        var existing = BundleComponents.FirstOrDefault(b => string.Equals(b.KodeBarang, item.KodeBarang, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) BundleComponents.Remove(existing);
        BundleComponents.Add(new BundleComponentRow
        {
            KodeBarang = item.KodeBarang,
            NamaBarang = item.NamaBarang,
            Satuan = item.Satuan ?? "PCS",
            Jml = Math.Max(1m, ItemPricingCalculator.SafeDecimal(BundleQty)),
            HrgJual = item.HrgJual
        });
    }

    public void RemoveBundleComponent(BundleComponentRow row) => BundleComponents.Remove(row);

    public async Task<bool> SaveAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(NamaBarang))
        {
            ErrorMessage = "Nama barang wajib diisi.";
            return false;
        }
        if (SelectedDivisi is null || string.IsNullOrWhiteSpace(SelectedDivisi.Kode))
        {
            ErrorMessage = "Divisi wajib dipilih.";
            return false;
        }
        if (SelectedKelompok is null || string.IsNullOrWhiteSpace(SelectedKelompok.Kode))
        {
            ErrorMessage = "Kelompok wajib dipilih.";
            return false;
        }
        if (SelectedSatuan is null || string.IsNullOrWhiteSpace(SelectedSatuan.Kode))
        {
            ErrorMessage = "Satuan wajib dipilih.";
            return false;
        }

        IsBusy = true;
        try
        {
            var req = new UpsertItemRequest
            {
                KodeBarang = KodeBarang.Trim(),
                KodeCari = KodeCari.Trim(),
                Barcode = string.IsNullOrWhiteSpace(Barcode) ? KodeBarang.Trim() : Barcode.Trim(),
                Barcode2 = Barcode2.Trim(),
                NamaBarang = NamaBarang.Trim(),
                Alias = string.IsNullOrWhiteSpace(Alias) ? NamaBarang.Trim() : Alias.Trim(),
                Divisi = SelectedDivisi.Kode,
                Kelompok = SelectedKelompok.Kode,
                Satuan = SelectedSatuan.Kode,
                KodeRak = SelectedRak?.Kode ?? "",
                Pemasok = SelectedPemasok?.Kode ?? "",
                Jenis = Jenis,
                ThnProduksi = ThnProduksi.Trim(),
                JmlReorder = ItemPricingCalculator.SafeDecimal(JmlReorder),
                HrgBeli = ItemPricingCalculator.SafeDecimal(HrgBeli),
                Margin = ItemPricingCalculator.SafeSignedDecimal(MarginPercent),
                HrgJual = ItemPricingCalculator.SafeDecimal(HrgJual),
                Hpp = IsNew ? ItemPricingCalculator.SafeDecimal(HrgBeli) : null,
                StokMin = ItemPricingCalculator.SafeDecimal(StokMin),
                StokMaks = ItemPricingCalculator.SafeDecimal(StokMaks),
                Exp = HasExpired ? ExpiredDate.Date.ToString("yyyy-MM-dd") : null,
                Keterangan = Keterangan.Trim(),
                Aktif = Aktif ? 1 : 0,
                CekFisik = CekFisik ? 1 : 0,
                DptVoucher = DptVoucher ? 1 : 0,
                StPoin = StPoin ? 1 : 0,
                Poin = (int)Math.Round(ItemPricingCalculator.SafeDecimal(Poin)),
                PoinPenukaran = (int)Math.Round(ItemPricingCalculator.SafeDecimal(PoinPenukaran)),
                Komisi = (int)Math.Round(ItemPricingCalculator.SafeDecimal(Komisi)),
                Konsinyasi = Konsinyasi ? 1 : 0
            };

            var saveRes = await _apiClient.UpsertItemAsync(req);
            if (!saveRes.Success)
            {
                ErrorMessage = saveRes.Error ?? "Gagal menyimpan data barang.";
                return false;
            }

            // Ambil PLU yang baru tersimpan bila auto-generated di server
            if (string.IsNullOrWhiteSpace(KodeBarang) && saveRes.Data is JsonElement je && je.TryGetProperty("kodeBarang", out var kbProp))
                KodeBarang = kbProp.GetString() ?? KodeBarang;

            string savedKode = KodeBarang.Trim();

            // Simpan seluruh Level Harga 1-5 & Harga Bertingkat 1-5
            var pricingReq = new ItemPricingRequest
            {
                Margin1 = ItemPricingCalculator.SafeSignedDecimal(PriceLevels[0].DiscountPercent),
                Margin2 = ItemPricingCalculator.SafeSignedDecimal(PriceLevels[1].DiscountPercent),
                Margin3 = ItemPricingCalculator.SafeSignedDecimal(PriceLevels[2].DiscountPercent),
                Margin4 = ItemPricingCalculator.SafeSignedDecimal(PriceLevels[3].DiscountPercent),
                Margin5 = ItemPricingCalculator.SafeSignedDecimal(PriceLevels[4].DiscountPercent),
                LevelHrg1 = ItemPricingCalculator.SafeDecimal(PriceLevels[0].Price),
                LevelHrg2 = ItemPricingCalculator.SafeDecimal(PriceLevels[1].Price),
                LevelHrg3 = ItemPricingCalculator.SafeDecimal(PriceLevels[2].Price),
                LevelHrg4 = ItemPricingCalculator.SafeDecimal(PriceLevels[3].Price),
                LevelHrg5 = ItemPricingCalculator.SafeDecimal(PriceLevels[4].Price),
                HrgTingkat1Min = ItemPricingCalculator.SafeDecimal(PriceTiers[0].MinQty),
                HrgTingkat1Max = ItemPricingCalculator.SafeDecimal(PriceTiers[0].MaxQty),
                HrgTingkat1 = ItemPricingCalculator.SafeDecimal(PriceTiers[0].Price),
                HrgTingkat2Min = ItemPricingCalculator.SafeDecimal(PriceTiers[1].MinQty),
                HrgTingkat2Max = ItemPricingCalculator.SafeDecimal(PriceTiers[1].MaxQty),
                HrgTingkat2 = ItemPricingCalculator.SafeDecimal(PriceTiers[1].Price),
                HrgTingkat3Min = ItemPricingCalculator.SafeDecimal(PriceTiers[2].MinQty),
                HrgTingkat3Max = ItemPricingCalculator.SafeDecimal(PriceTiers[2].MaxQty),
                HrgTingkat3 = ItemPricingCalculator.SafeDecimal(PriceTiers[2].Price),
                HrgTingkat4Min = ItemPricingCalculator.SafeDecimal(PriceTiers[3].MinQty),
                HrgTingkat4Max = ItemPricingCalculator.SafeDecimal(PriceTiers[3].MaxQty),
                HrgTingkat4 = ItemPricingCalculator.SafeDecimal(PriceTiers[3].Price),
                HrgTingkat5Min = ItemPricingCalculator.SafeDecimal(PriceTiers[4].MinQty),
                HrgTingkat5Max = ItemPricingCalculator.SafeDecimal(PriceTiers[4].MaxQty),
                HrgTingkat5 = ItemPricingCalculator.SafeDecimal(PriceTiers[4].Price)
            };
            var priceRes = await _apiClient.UpdateItemPricingAsync(savedKode, pricingReq);
            if (!priceRes.Success)
            {
                ErrorMessage = $"Barang tersimpan, namun gagal menyimpan level/tingkat harga: {priceRes.Error}";
                return false;
            }

            // Simpan konversi satuan saat mode baru
            if (IsNew)
            {
                foreach (var u in UnitConversions)
                {
                    await _apiClient.AddItemUnitAsync(savedKode, new UnitConversionRequest
                    {
                        KodeSatuan = u.KodeSatuan,
                        JmlKonversi = u.JmlKonversi,
                        HrgPersatuan = u.HrgPersatuan,
                        SBarcode = u.SBarcode
                    });
                }
            }

            // Simpan komponen bundle bila ada atau berjenis Barang Gabungan
            if (IsBundleType || BundleComponents.Count > 0)
            {
                var comps = BundleComponents.Select(c => new BundleComponentRequest { KodeBarang = c.KodeBarang, Jml = c.Jml }).ToList();
                await _apiClient.UpdateItemBundleAsync(savedKode, comps);
            }

            // Upload / hapus gambar BLOB
            if (!string.IsNullOrWhiteSpace(_pendingImagePath) && File.Exists(_pendingImagePath))
            {
                var imgRes = await _apiClient.UploadItemImageAsync(savedKode, _pendingImagePath);
                if (!imgRes.Success)
                {
                    ErrorMessage = $"Barang tersimpan, tetapi gagal mengunggah foto: {imgRes.Error}";
                    return false;
                }
            }
            else if (ImageRemoved && !IsNew)
            {
                await _apiClient.DeleteItemImageAsync(savedKode);
            }

            SavedAtLeastOnce = true;
            LastSavedKode = savedKode;
            StatusMessage = $"Barang {savedKode} berhasil disimpan.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private static string GetStr(JsonElement el, string key, string fallback = "")
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                return prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString()?.Trim() ?? fallback,
                    JsonValueKind.Number => prop.Value.ToString(),
                    JsonValueKind.Null or JsonValueKind.Undefined => fallback,
                    _ => prop.Value.ToString()
                };
            }
        }
        return fallback;
    }

    private static decimal GetDec(JsonElement el, string key, decimal fallback = 0m)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDecimal(out var d)) return d;
                if (prop.Value.ValueKind == JsonValueKind.String && decimal.TryParse(prop.Value.GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var s)) return s;
            }
        }
        return fallback;
    }

    private static int GetInt(JsonElement el, string key, int fallback = 0)
    {
        foreach (var prop in el.EnumerateObject())
        {
            if (string.Equals(prop.Name, key, StringComparison.OrdinalIgnoreCase))
            {
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetInt32(out var i)) return i;
                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDouble(out var d)) return (int)Math.Round(d);
                if (prop.Value.ValueKind == JsonValueKind.String && int.TryParse(prop.Value.GetString(), out var s)) return s;
            }
        }
        return fallback;
    }

    private static string DictStr(Dictionary<string, object?> dict, string key, string fallback = "")
    {
        foreach (var kv in dict)
        {
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                if (kv.Value is null) return fallback;
                if (kv.Value is JsonElement je)
                    return je.ValueKind == JsonValueKind.String ? je.GetString()?.Trim() ?? fallback : je.ToString();
                return kv.Value.ToString()?.Trim() ?? fallback;
            }
        }
        return fallback;
    }

    private static decimal DictDec(Dictionary<string, object?> dict, string key, decimal fallback = 0m)
    {
        var s = DictStr(dict, key, "");
        return decimal.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : fallback;
    }
}

