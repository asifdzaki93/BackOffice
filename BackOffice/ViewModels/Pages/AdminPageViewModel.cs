using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;

namespace BackOffice.ViewModels.Pages;

public sealed record AdminRowModel(
    string Col1,
    string Col2,
    string Col3,
    string Col4,
    bool ShowUserActions = false,
    DataRowItem? Raw = null,
    bool ShowRefActions = false,
    string ExtraMeta = "",
    bool IsStatusActive = true,
    bool IsAdminLevel = false)
{
    public string ToggleActiveTooltip => IsStatusActive ? "Nonaktifkan user" : "Aktifkan kembali user";
    public string ToggleActiveGlyph => IsStatusActive ? "\uE711" : "\uE73E";
}

public sealed record BackupFileVm(
    string FileName,
    string SizeFormatted,
    string CreatedAtFormatted,
    long RawBytes,
    string Folder);

public sealed record PeriodHistoryVm(string KodePeriode, string Label, bool IsActive);

public partial class AdminPageViewModel : ObservableRecipient
{
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty] private string _namaPerusahaan = string.Empty;
    [ObservableProperty] private string _bidangUsaha = string.Empty;
    [ObservableProperty] private string _alamatPerusahaan = string.Empty;
    [ObservableProperty] private string _kotaPerusahaan = string.Empty;
    [ObservableProperty] private string _kodePosPerusahaan = string.Empty;
    [ObservableProperty] private string _provinsiPerusahaan = string.Empty;
    [ObservableProperty] private string _telpPerusahaan = string.Empty;
    [ObservableProperty] private string _faxPerusahaan = string.Empty;
    [ObservableProperty] private string _emailPerusahaan = string.Empty;
    [ObservableProperty] private string _websitePerusahaan = string.Empty;
    [ObservableProperty] private string _npwpPerusahaan = string.Empty;
    [ObservableProperty] private string _pemilikPerusahaan = string.Empty;

    [ObservableProperty] private string _fakturHeader1 = string.Empty;
    [ObservableProperty] private string _fakturHeader2 = string.Empty;
    [ObservableProperty] private string _headerStruk3 = string.Empty;
    [ObservableProperty] private string _fakturFooter1 = string.Empty;
    [ObservableProperty] private string _fakturFooter2 = string.Empty;
    [ObservableProperty] private string _fakturFooter3 = string.Empty;
    [ObservableProperty] private int _fieldNamaStrukIndex;
    [ObservableProperty] private string _ukuranKertasStruk = "58";
    [ObservableProperty] private bool _cetakLogoStruk;
    [ObservableProperty] private bool _autoCetakStruk;

    [ObservableProperty] private string _gudangPembelian = "GD01";
    [ObservableProperty] private string _gudangPenjualan = "GD01";
    [ObservableProperty] private string _pelangganDefault = "Tunai";
    [ObservableProperty] private string _pemasokDefault = string.Empty;
    [ObservableProperty] private string _cabangDefault = string.Empty;
    [ObservableProperty] private string _printerDefault = string.Empty;
    [ObservableProperty] private string _satuanDefault = "PCS";
    [ObservableProperty] private string _idPencarian = "Barcode";
    [ObservableProperty] private string _promoNote = string.Empty;
    [ObservableProperty] private string _poNote = string.Empty;

    [ObservableProperty] private bool _updateHrgBeli;
    [ObservableProperty] private bool _updateHrgJual;
    [ObservableProperty] private bool _ijinUserUpdateJual;
    [ObservableProperty] private bool _ijinUserUpdateDiskon;
    [ObservableProperty] private bool _ijinStokMin;
    [ObservableProperty] private bool _aktifSetoranKasir = true;
    [ObservableProperty] private bool _aktifKas;
    [ObservableProperty] private bool _konfirmasiCetak = true;
    [ObservableProperty] private bool _barcodeSmKode = true;
    [ObservableProperty] private bool _blockBelowCost;
    [ObservableProperty] private bool _aktifMultiSatuan = true;
    [ObservableProperty] private bool _tampilHrgGrosir;
    [ObservableProperty] private double _ppnPersen;

    [ObservableProperty] private string _posisiCabang = "001-Pusat";
    [ObservableProperty] private bool _proteksiDeleteKasir;
    [ObservableProperty] private bool _simpanHrgJualBarang;
    [ObservableProperty] private bool _updateJmlBarangSama = true;
    [ObservableProperty] private bool _aktifPromo = true;
    [ObservableProperty] private bool _tampilBhpTransaksi;
    [ObservableProperty] private bool _aktifHargaBertingkat;
    [ObservableProperty] private bool _aktifDualDisplay;
    [ObservableProperty] private bool _hadiahMember;
    [ObservableProperty] private bool _aktifLevel = true;
    [ObservableProperty] private bool _hrgLevelDgnPersen;
    [ObservableProperty] private bool _aktifAndroidOnline;
    [ObservableProperty] private double _maxCari = 100;

    // Keamanan & Log Aktivitas (SETING)
    [ObservableProperty] private bool _usrLogin;
    [ObservableProperty] private bool _aktifUserLog;
    [ObservableProperty] private double _logMaks = 1000;
    [ObservableProperty] private bool _backupLogSblmHapus = true;

    // Member, Poin, Promo & Voucher (dipusatkan dari SettingsPage)
    [ObservableProperty] private bool _poinDariTotalJual = true;
    [ObservableProperty] private string _operatorPoin = ">=";
    [ObservableProperty] private double _nominalPoin = 20000;
    [ObservableProperty] private double _poinBonus = 1;
    [ObservableProperty] private double _nilaiPoin = 750;
    [ObservableProperty] private double _minBeliVoucher = 100000;
    [ObservableProperty] private bool _promoVcrAktif;
    [ObservableProperty] private double _promoVcrMinTrans = 100000;
    [ObservableProperty] private double _promoVcrNominal = 5000;
    [ObservableProperty] private double _promoVcrMasa = 30;
    [ObservableProperty] private string _promoVcrKet1 = string.Empty;
    [ObservableProperty] private string _promoVcrKet2 = string.Empty;
    [ObservableProperty] private string _promoVcrKet3 = string.Empty;

    // Sync Metadata & Dropdown Lookups
    [ObservableProperty] private bool _settingIniSynced;
    [ObservableProperty] private string _settingIniStatusText = "Mode API / Extended Store";

    public ObservableCollection<string> GudangOptions { get; } = ["GD01", "UTAMA"];
    public ObservableCollection<string> SatuanOptions { get; } = ["PCS", "BOX", "DUS", "PAK", "LUSIN"];
    public ObservableCollection<string> PelangganOptions { get; } = ["Tunai"];
    public ObservableCollection<string> CabangOptions { get; } = ["001-Pusat"];
    public IReadOnlyList<string> SearchModeOptions { get; } = ["Barcode", "Kode", "Nama"];
    public IReadOnlyList<string> PointOperatorOptions { get; } = [">=", ">", "="];
    public IReadOnlyList<string> PaperSizeOptions { get; } = ["58", "80"];
    public IReadOnlyList<string> RoundingModeOptions { get; } = ["KEATAS", "KEBAWAH", "TERDEKAT"];

    // 7-Category Navigation, Search & Dirty Tracking
    [ObservableProperty] private int _selectedSettingsCategory;
    [ObservableProperty] private string _settingsSearchQuery = string.Empty;
    [ObservableProperty] private int _changedSettingsCount;

    public bool HasUnsavedSettingsChanges => ChangedSettingsCount > 0;
    public string UnsavedChangesText => ChangedSettingsCount > 0
        ? $"{ChangedSettingsCount} pengaturan diubah — belum disimpan"
        : "Semua pengaturan tersinkron dengan server";

    public bool IsCat0Selected => SelectedSettingsCategory == 0;
    public bool IsCat1Selected => SelectedSettingsCategory == 1;
    public bool IsCat2Selected => SelectedSettingsCategory == 2;
    public bool IsCat3Selected => SelectedSettingsCategory == 3;
    public bool IsCat4Selected => SelectedSettingsCategory == 4;
    public bool IsCat5Selected => SelectedSettingsCategory == 5;
    public bool IsCat6Selected => SelectedSettingsCategory == 6;

    public bool ShowCat0 => IsCategoryVisible(0);
    public bool ShowCat1 => IsCategoryVisible(1);
    public bool ShowCat2 => IsCategoryVisible(2);
    public bool ShowCat3 => IsCategoryVisible(3);
    public bool ShowCat4 => IsCategoryVisible(4);
    public bool ShowCat5 => IsCategoryVisible(5);
    public bool ShowCat6 => IsCategoryVisible(6);
    public bool HasNoSettingsSearchMatches => !string.IsNullOrWhiteSpace(SettingsSearchQuery) &&
        !ShowCat0 && !ShowCat1 && !ShowCat2 && !ShowCat3 && !ShowCat4 && !ShowCat5 && !ShowCat6;

    private static readonly string[] CategoryKeywords =
    [
        "profil identitas nama toko perusahaan bidang usaha pemilik alamat kota provinsi kode pos telepon telp fax email website npwp cabang logo",
        "struk nota header footer alias lebar kertas 58 80 cetak logo auto konfirmasi promo po catatan dokumen",
        "gudang pembelian penjualan default pelanggan satuan pencarian barcode kode nama max cari prefik penomoran nomor otomatis retur petty service jasa",
        "harga beli jual auto update izin kasir ubah diskon blokir hpp rugi grosir bertingkat multi satuan simpan barang ppn pajak pembulatan kelipatan keatas kebawah terdekat",
        "stok minus barcode kode gabung qty proteksi hapus delete bhp login setoran kasir buku kas log aktivitas user maksimal backup",
        "member poin belanja nilai tukar voucher promo ulang tahun hadiah level harga diskon persen masa aktif syarat ketentuan",
        "integrasi terminal dual display layar pelanggan android online setting.ini kasir.exe sinkron"
    ];

    private bool IsCategoryVisible(int idx)
    {
        if (string.IsNullOrWhiteSpace(SettingsSearchQuery))
            return SelectedSettingsCategory == idx;
        var q = SettingsSearchQuery.Trim();
        return idx >= 0 && idx < CategoryKeywords.Length &&
               CategoryKeywords[idx].Contains(q, StringComparison.OrdinalIgnoreCase);
    }

    public string NumberingPreviewBeli => $"{NormalizePrefix(PrefikBeli, "PO")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewReturBeli => $"{NormalizePrefix(PrefikReturBeli, "PR")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewPetty => $"{NormalizePrefix(PrefikPetty, "PC")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewJual => $"{NormalizePrefix(PrefikJual, "TS")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewReturJual => $"{NormalizePrefix(PrefikReturJual, "TR")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewPenyesuaian => $"{NormalizePrefix(PrefikPenyesuaian, "PS")}{DateTime.Today:yyMMdd}0001";
    public string NumberingPreviewService => $"{NormalizePrefix(PrefikService, "SV")}{DateTime.Today:yyMMdd}0001";

    private static string NormalizePrefix(string? raw, string fallback) =>
        string.IsNullOrWhiteSpace(raw) ? fallback : raw.Trim().ToUpperInvariant();

    public string RoundingSimulationText
    {
        get
        {
            const decimal sample = 12340m;
            var step = double.IsNaN(Pembulatan) ? 0m : (decimal)Pembulatan;
            if (step <= 1m) return "Simulasi: Rp 12.340 → Rp 12.340 (tanpa pembulatan)";
            var mode = (ModePembulatan ?? "KEATAS").Trim().ToUpperInvariant();
            decimal rounded = mode switch
            {
                "KEATAS" => Math.Ceiling(sample / step) * step,
                "KEBAWAH" => Math.Floor(sample / step) * step,
                _ => Math.Round(sample / step, 0, MidpointRounding.AwayFromZero) * step
            };
            var modeLabel = mode switch
            {
                "KEATAS" => "Ke Atas",
                "KEBAWAH" => "Ke Bawah",
                _ => "Terdekat"
            };
            var id = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
            return $"Simulasi: Rp {sample.ToString("N0", id)} → Rp {rounded.ToString("N0", id)} ({modeLabel}, kelipatan Rp {step.ToString("N0", id)})";
        }
    }

    public string LoyaltySummaryText
    {
        get
        {
            var id = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
            var poinPart = PoinDariTotalJual
                ? $"Belanja {OperatorPoin} Rp {SafeNum(NominalPoin):N0} → +{SafeNum(PoinBonus):N0} poin (1 poin = Rp {SafeNum(NilaiPoin):N0})"
                : "Poin otomatis dari total belanja nonaktif";
            var vcrPart = PromoVcrAktif
                ? $" · Voucher otomatis Rp {SafeNum(PromoVcrNominal):N0} (min. Rp {SafeNum(PromoVcrMinTrans):N0}, {Math.Max(1, (int)SafeNum(PromoVcrMasa, 30))} hari)"
                : " · Voucher otomatis nonaktif";
            return string.Format(id, "{0}{1}", poinPart, vcrPart);
        }
    }

    public string ReceiptPreviewText
    {
        get
        {
            var width = UkuranKertasStruk?.Trim() == "80" ? 38 : 30;
            var sep = new string('-', width);
            static string Center(string s, int w)
            {
                if (string.IsNullOrWhiteSpace(s)) return string.Empty;
                var t = s.Trim();
                if (t.Length >= w) return t[..w];
                return new string(' ', (w - t.Length) / 2) + t;
            }

            var lines = new List<string>();
            if (CetakLogoStruk) lines.Add(Center("[ LOGO TOKO ]", width));
            lines.Add(Center(string.IsNullOrWhiteSpace(NamaPerusahaan) ? "NAMA TOKO" : NamaPerusahaan, width));
            if (!string.IsNullOrWhiteSpace(AlamatPerusahaan)) lines.Add(Center(AlamatPerusahaan, width));
            if (!string.IsNullOrWhiteSpace(TelpPerusahaan)) lines.Add(Center($"Telp: {TelpPerusahaan}", width));
            if (!string.IsNullOrWhiteSpace(FakturHeader1)) lines.Add(Center(FakturHeader1, width));
            if (!string.IsNullOrWhiteSpace(FakturHeader2)) lines.Add(Center(FakturHeader2, width));
            if (!string.IsNullOrWhiteSpace(HeaderStruk3)) lines.Add(Center(HeaderStruk3, width));
            lines.Add(sep);
            lines.Add($"No : {NumberingPreviewJual}");
            lines.Add($"Tgl: {DateTime.Now:dd/MM/yyyy HH:mm}");
            lines.Add(sep);
            var itemName = FieldNamaStrukIndex == 1 ? "Minyak Grg 1L" : "Minyak Goreng Kemasan 1 Liter";
            lines.Add(itemName.Length > width ? itemName[..width] : itemName);
            lines.Add("  1 x 18.000".PadRight(width - 6) + "18.000");
            lines.Add(sep);
            lines.Add("TOTAL".PadRight(width - 9) + "Rp 18.000");
            lines.Add(sep);
            if (!string.IsNullOrWhiteSpace(FakturFooter1)) lines.Add(Center(FakturFooter1, width));
            if (!string.IsNullOrWhiteSpace(FakturFooter2)) lines.Add(Center(FakturFooter2, width));
            if (!string.IsNullOrWhiteSpace(FakturFooter3)) lines.Add(Center(FakturFooter3, width));
            return string.Join("\n", lines);
        }
    }

    private static double SafeNum(double v, double fallback = 0) => double.IsNaN(v) || double.IsInfinity(v) ? fallback : v;

    private bool _isLoadingSettings;
    private DataRowItem? _loadedSettingsRow;
    private Dictionary<string, string?> _loadedSettingsPayload = new(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> SettingsPropertyNames = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(NamaPerusahaan), nameof(BidangUsaha), nameof(AlamatPerusahaan), nameof(KotaPerusahaan),
        nameof(KodePosPerusahaan), nameof(ProvinsiPerusahaan), nameof(TelpPerusahaan), nameof(FaxPerusahaan),
        nameof(EmailPerusahaan), nameof(WebsitePerusahaan), nameof(NpwpPerusahaan), nameof(PemilikPerusahaan),
        nameof(FakturHeader1), nameof(FakturHeader2), nameof(HeaderStruk3),
        nameof(FakturFooter1), nameof(FakturFooter2), nameof(FakturFooter3),
        nameof(FieldNamaStrukIndex), nameof(UkuranKertasStruk), nameof(CetakLogoStruk), nameof(AutoCetakStruk),
        nameof(GudangPembelian), nameof(GudangPenjualan), nameof(PelangganDefault), nameof(PemasokDefault),
        nameof(CabangDefault), nameof(PrinterDefault), nameof(SatuanDefault), nameof(IdPencarian),
        nameof(PromoNote), nameof(PoNote),
        nameof(UpdateHrgBeli), nameof(UpdateHrgJual), nameof(IjinUserUpdateJual), nameof(IjinUserUpdateDiskon),
        nameof(IjinStokMin), nameof(AktifSetoranKasir), nameof(AktifKas), nameof(KonfirmasiCetak),
        nameof(BarcodeSmKode), nameof(BlockBelowCost), nameof(AktifMultiSatuan), nameof(TampilHrgGrosir),
        nameof(PpnPersen), nameof(PosisiCabang), nameof(ProteksiDeleteKasir), nameof(SimpanHrgJualBarang),
        nameof(UpdateJmlBarangSama), nameof(AktifPromo), nameof(TampilBhpTransaksi), nameof(AktifHargaBertingkat),
        nameof(AktifDualDisplay), nameof(HadiahMember), nameof(AktifLevel), nameof(HrgLevelDgnPersen),
        nameof(AktifAndroidOnline), nameof(MaxCari), nameof(UsrLogin), nameof(AktifUserLog), nameof(LogMaks),
        nameof(BackupLogSblmHapus),
        nameof(PoinDariTotalJual), nameof(OperatorPoin), nameof(NominalPoin), nameof(PoinBonus), nameof(NilaiPoin),
        nameof(MinBeliVoucher), nameof(PromoVcrAktif), nameof(PromoVcrMinTrans), nameof(PromoVcrNominal),
        nameof(PromoVcrMasa), nameof(PromoVcrKet1), nameof(PromoVcrKet2), nameof(PromoVcrKet3),
        nameof(PrefikBeli), nameof(PrefikReturBeli), nameof(PrefikPetty), nameof(PrefikJual),
        nameof(PrefikReturJual), nameof(PrefikPenyesuaian), nameof(PrefikService),
        nameof(Pembulatan), nameof(ModePembulatan), nameof(MasaAktifMemberBulan)
    };

    partial void OnSelectedSettingsCategoryChanged(int value)
    {
        OnPropertyChanged(nameof(IsCat0Selected));
        OnPropertyChanged(nameof(IsCat1Selected));
        OnPropertyChanged(nameof(IsCat2Selected));
        OnPropertyChanged(nameof(IsCat3Selected));
        OnPropertyChanged(nameof(IsCat4Selected));
        OnPropertyChanged(nameof(IsCat5Selected));
        OnPropertyChanged(nameof(IsCat6Selected));
        RaiseSettingsCategoryVisibility();
    }

    partial void OnSettingsSearchQueryChanged(string value) => RaiseSettingsCategoryVisibility();

    private void RaiseSettingsCategoryVisibility()
    {
        OnPropertyChanged(nameof(ShowCat0));
        OnPropertyChanged(nameof(ShowCat1));
        OnPropertyChanged(nameof(ShowCat2));
        OnPropertyChanged(nameof(ShowCat3));
        OnPropertyChanged(nameof(ShowCat4));
        OnPropertyChanged(nameof(ShowCat5));
        OnPropertyChanged(nameof(ShowCat6));
        OnPropertyChanged(nameof(HasNoSettingsSearchMatches));
    }

    [RelayCommand]
    private void SelectSettingsCategory(string? indexStr)
    {
        if (int.TryParse(indexStr, out var idx) && idx is >= 0 and <= 6)
        {
            if (!string.IsNullOrWhiteSpace(SettingsSearchQuery))
                SettingsSearchQuery = string.Empty;
            SelectedSettingsCategory = idx;
        }
    }

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName is null) return;

        if (e.PropertyName is nameof(PrefikBeli) or nameof(PrefikReturBeli) or nameof(PrefikPetty)
            or nameof(PrefikJual) or nameof(PrefikReturJual) or nameof(PrefikPenyesuaian) or nameof(PrefikService))
        {
            OnPropertyChanged(nameof(NumberingPreviewBeli));
            OnPropertyChanged(nameof(NumberingPreviewReturBeli));
            OnPropertyChanged(nameof(NumberingPreviewPetty));
            OnPropertyChanged(nameof(NumberingPreviewJual));
            OnPropertyChanged(nameof(NumberingPreviewReturJual));
            OnPropertyChanged(nameof(NumberingPreviewPenyesuaian));
            OnPropertyChanged(nameof(NumberingPreviewService));
            OnPropertyChanged(nameof(ReceiptPreviewText));
        }

        if (e.PropertyName is nameof(NamaPerusahaan) or nameof(AlamatPerusahaan) or nameof(TelpPerusahaan)
            or nameof(FakturHeader1) or nameof(FakturHeader2) or nameof(HeaderStruk3)
            or nameof(FakturFooter1) or nameof(FakturFooter2) or nameof(FakturFooter3)
            or nameof(FieldNamaStrukIndex) or nameof(UkuranKertasStruk) or nameof(CetakLogoStruk))
        {
            OnPropertyChanged(nameof(ReceiptPreviewText));
        }

        if (e.PropertyName is nameof(Pembulatan) or nameof(ModePembulatan))
            OnPropertyChanged(nameof(RoundingSimulationText));

        if (e.PropertyName is nameof(PoinDariTotalJual) or nameof(OperatorPoin) or nameof(NominalPoin)
            or nameof(PoinBonus) or nameof(NilaiPoin) or nameof(PromoVcrAktif) or nameof(PromoVcrMinTrans)
            or nameof(PromoVcrNominal) or nameof(PromoVcrMasa))
        {
            OnPropertyChanged(nameof(LoyaltySummaryText));
        }

        if (!_isLoadingSettings && _loadedSettingsPayload.Count > 0 && SettingsPropertyNames.Contains(e.PropertyName))
            RecalculateChangedSettingsCount();
    }

    private void RecalculateChangedSettingsCount()
    {
        var current = BuildSettingsPayload();
        int diff = 0;
        foreach (var (k, v) in current)
        {
            _loadedSettingsPayload.TryGetValue(k, out var orig);
            if (!string.Equals(v ?? string.Empty, orig ?? string.Empty, StringComparison.Ordinal))
                diff++;
        }
        ChangedSettingsCount = diff;
        OnPropertyChanged(nameof(HasUnsavedSettingsChanges));
        OnPropertyChanged(nameof(UnsavedChangesText));
    }

    [ObservableProperty] private string _prefikBeli = "PO";
    [ObservableProperty] private string _prefikReturBeli = "PR";
    [ObservableProperty] private string _prefikPetty = "PC";
    [ObservableProperty] private string _prefikJual = "TS";
    [ObservableProperty] private string _prefikReturJual = "TR";
    [ObservableProperty] private string _prefikPenyesuaian = "PS";
    [ObservableProperty] private string _prefikService = "SV";

    // Utility Inventori checkboxes
    [ObservableProperty] private bool _utilClearInitialStock;
    [ObservableProperty] private bool _utilDeactivateZeroStock;
    [ObservableProperty] private bool _utilActivateAllItems;
    [ObservableProperty] private bool _utilRecalcMemberLevels;
    [ObservableProperty] private bool _utilPurgeInactiveItems;
    [ObservableProperty] private bool _utilSyncFinalStock;

    [ObservableProperty] private byte[]? _companyLogoBytes;

    [ObservableProperty] private double _pembulatan;
    [ObservableProperty] private string _modePembulatan = "KEATAS";
    [ObservableProperty] private double _masaAktifMemberBulan = 12;

    private Dictionary<string, string?> _rawSettingsSnapshot = new(StringComparer.OrdinalIgnoreCase);

    [ObservableProperty]
    private string _kodePeriode = DateTime.Now.ToString("yyyyMM");

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private ApiErrorKind _errorKind = ApiErrorKind.None;

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private IncrementalLoadingCollection<AdminRowModel>? _rows;

    [ObservableProperty] private string _sortColumn = "col1";
    [ObservableProperty] private bool _sortDescending;
    [ObservableProperty] private string _col1Header = "ID User";
    [ObservableProperty] private string _col2Header = "Nama Karyawan";
    [ObservableProperty] private string _col3Header = "Level";
    [ObservableProperty] private string _col4Header = "Status";
    [ObservableProperty] private bool _showActionsHeader = true;

    public bool CanUsers => _sessionService.HasMenuAccess("MN0146");
    public bool CanSettings => _sessionService.HasMenuAccess("MN0147");
    public bool CanLogs => _sessionService.HasMenuAccess("MN0150");
    public bool CanMaintenance => _sessionService.HasAnyMenuAccess("MN0149", "MN0148", "MN0009");
    public bool CanReferences => _sessionService.HasAnyMenuAccess("MN0071", "MN0072", "MN0073", "MN0074", "MN0075", "MN0076", "MN0077");

    public bool IsUsersTab => SelectedTabIndex == 0;
    public bool IsSettingsTab => SelectedTabIndex == 1;
    public bool IsLogsTab => SelectedTabIndex == 2;
    public bool IsMaintenanceTab => SelectedTabIndex == 3;
    public bool IsExcelTab => SelectedTabIndex == 4;
    public bool IsReferencesTab => SelectedTabIndex == 5;
    public bool IsListTab => SelectedTabIndex is 0 or 5;

    // ==================== USER & AKSES STATE ====================
    private List<AdminRowModel> _allUsers = [];
    public ObservableCollection<AdminRowModel> UserRows { get; } = [];
    public ObservableCollection<FilterOption> EmployeeOptions { get; } = [];
    [ObservableProperty] private string _userSearchQuery = string.Empty;
    [ObservableProperty] private int _userStatusFilter; // 0 = Semua, 1 = Aktif, 2 = Nonaktif
    [ObservableProperty] private int _userTotalCount;
    [ObservableProperty] private int _userActiveCount;
    [ObservableProperty] private int _userAdminCount;
    public bool HasNoUsers => UserRows.Count == 0;

    // ==================== AUDIT LOG STATE ====================
    [ObservableProperty] private string _logSearchQuery = string.Empty;

    // ==================== PERIODE & BACKUP STATE ====================
    [ObservableProperty] private string _activePeriodLabel = "Belum ada periode aktif";
    [ObservableProperty] private string _backupFolderText = string.Empty;
    public ObservableCollection<BackupFileVm> BackupFiles { get; } = [];
    public ObservableCollection<PeriodHistoryVm> PeriodHistory { get; } = [];
    public bool HasNoBackups => BackupFiles.Count == 0;

    // ==================== REFERENSI STATE ====================
    [ObservableProperty] private string _selectedRefEntity = "divisions";
    [ObservableProperty] private string _refSearchQuery = string.Empty;
    [ObservableProperty] private string _refCountText = "0 item";
    private List<AdminRowModel> _allRefs = [];
    public ObservableCollection<AdminRowModel> RefRows { get; } = [];
    public bool HasNoRefs => RefRows.Count == 0;

    // ==================== EXCEL EXPORT / IMPORT STATE ====================
    [ObservableProperty] private int _excelFormatIndex; // 0 = xlsx, 1 = xls
    [ObservableProperty] private bool _excelIncludeInactive;
    [ObservableProperty] private bool _sheetBarang = true;
    [ObservableProperty] private bool _sheetKonversi = true;
    [ObservableProperty] private bool _sheetDivisi = true;
    [ObservableProperty] private bool _sheetSatuan = true;
    [ObservableProperty] private bool _sheetKelompok = true;
    [ObservableProperty] private bool _sheetPemasok = true;
    [ObservableProperty] private bool _sheetKaryawan = true;
    [ObservableProperty] private bool _sheetPelanggan = true;

    [ObservableProperty] private string _countBarang = "—";
    [ObservableProperty] private string _countKonversi = "—";
    [ObservableProperty] private string _countDivisi = "—";
    [ObservableProperty] private string _countSatuan = "—";
    [ObservableProperty] private string _countKelompok = "—";
    [ObservableProperty] private string _countPemasok = "—";
    [ObservableProperty] private string _countKaryawan = "—";
    [ObservableProperty] private string _countPelanggan = "—";

    [ObservableProperty] private string _selectedExcelFilePath = string.Empty;
    [ObservableProperty] private string _selectedExcelFileName = "Belum ada file dipilih";
    [ObservableProperty] private string _selectedExcelFileSizeText = string.Empty;
    [ObservableProperty] private bool _hasSelectedExcelFile;
    [ObservableProperty] private bool _importUpdateExisting = true;
    [ObservableProperty] private bool _importUpdateStock;
    [ObservableProperty] private bool _hasImportPreview;
    [ObservableProperty] private string _importSummaryText = string.Empty;
    [ObservableProperty] private ExcelImportResultDto? _lastImportResult;

    public string ToggleAllExcelSheetsLabel =>
        (SheetBarang && SheetKonversi && SheetDivisi && SheetSatuan && SheetKelompok && SheetPemasok && SheetKaryawan && SheetPelanggan)
            ? "Kosongkan Semua"
            : "Pilih Semua";

    public ObservableCollection<ExcelSheetImportSummaryDto> ImportSheetSummaries { get; } = [];
    public ObservableCollection<string> ImportIssueLines { get; } = [];
    public bool HasImportIssues => ImportIssueLines.Count > 0;
    public string SelectedExcelFormat => ExcelFormatIndex == 1 ? "xls" : "xlsx";

    public AdminPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        ApplyTabHeaders(0);
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsUsersTab));
        OnPropertyChanged(nameof(IsSettingsTab));
        OnPropertyChanged(nameof(IsLogsTab));
        OnPropertyChanged(nameof(IsMaintenanceTab));
        OnPropertyChanged(nameof(IsExcelTab));
        OnPropertyChanged(nameof(IsReferencesTab));
        OnPropertyChanged(nameof(IsListTab));
        SortColumn = value == 3 ? "col3" : "col1";
        SortDescending = value is 2 or 3;
        ApplyTabHeaders(value);
        _ = LoadAsync();
    }

    partial void OnUserSearchQueryChanged(string value) => ApplyUserFilters();
    partial void OnUserStatusFilterChanged(int value) => ApplyUserFilters();
    partial void OnRefSearchQueryChanged(string value) => ApplyRefFilters();

    partial void OnSheetBarangChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetKonversiChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetDivisiChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetSatuanChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetKelompokChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetPemasokChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetKaryawanChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));
    partial void OnSheetPelangganChanged(bool value) => OnPropertyChanged(nameof(ToggleAllExcelSheetsLabel));

    partial void OnSelectedRefEntityChanged(string value)
    {
        if (IsReferencesTab) _ = LoadAsync();
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        ShowActionsHeader = tabIndex is 0 or 5;
        (Col1Header, Col2Header, Col3Header, Col4Header) = tabIndex switch
        {
            0 => ("ID User", "Nama Karyawan", "Level", "Status"),
            2 => ("Tanggal", "User", "No. Ref", "Aktivitas"),
            3 => ("Nama File", "Ukuran", "Waktu Dibuat", "Tipe"),
            5 => ("Kode", "Nama Referensi", "Info / Biaya", "Status"),
            _ => ("Kolom 1", "Kolom 2", "Kolom 3", "Kolom 4")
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
            SortDescending = SelectedTabIndex == 2 && columnKey == "col1";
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
                case 0: await LoadUsersAsync(); break;
                case 1: await LoadSettingsAsync(); break;
                case 2: await LoadLogsAsync(); break;
                case 3: await LoadBackupsAsync(); break;
                case 4: await LoadExcelCountsAsync(); break;
                case 5: await LoadReferencesAsync(); break;
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadUsersAsync()
    {
        var uTask = _apiClient.GetRowsAsync("/api/admin/users");
        var eTask = _apiClient.GetRowsAsync("/api/master/employees");
        await Task.WhenAll(uTask, eTask);

        if (eTask.Result.Success && eTask.Result.Data is { } emps)
        {
            EmployeeOptions.Clear();
            foreach (var er in emps)
            {
                var kd = er.GetString("KODE_KARYAWAN", "");
                var nm = er.GetString("NAMA_KARYAWAN", "");
                if (!string.IsNullOrWhiteSpace(kd))
                    EmployeeOptions.Add(new FilterOption(kd, string.IsNullOrWhiteSpace(nm) ? kd : $"{kd} — {nm}", er.GetString("JABATAN", "")));
            }
        }

        var res = uTask.Result;
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat daftar user."; return; }

        _allUsers = res.Data.Select(r =>
        {
            var isAktif = r.GetInt("AKTIF") == 1;
            var lvl = r.GetString("USR_LEVEL", "Kasir");
            return new AdminRowModel(
                r.GetString("USR_ID"),
                r.GetString("NAMA_KARYAWAN"),
                lvl,
                isAktif ? "Aktif" : "Nonaktif",
                ShowUserActions: true,
                Raw: r,
                ShowRefActions: false,
                ExtraMeta: r.GetString("KODE_KARYAWAN", ""),
                IsStatusActive: isAktif,
                IsAdminLevel: lvl.Equals("Administrator", StringComparison.OrdinalIgnoreCase));
        }).ToList();

        UserTotalCount = _allUsers.Count;
        UserActiveCount = _allUsers.Count(u => u.IsStatusActive);
        UserAdminCount = _allUsers.Count(u => u.IsAdminLevel);
        ApplyUserFilters();
    }

    private void ApplyUserFilters()
    {
        IEnumerable<AdminRowModel> q = _allUsers;
        if (UserStatusFilter == 1) q = q.Where(u => u.IsStatusActive);
        else if (UserStatusFilter == 2) q = q.Where(u => !u.IsStatusActive);
        if (!string.IsNullOrWhiteSpace(UserSearchQuery))
        {
            var s = UserSearchQuery.Trim();
            q = q.Where(u =>
                u.Col1.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                u.Col2.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                u.ExtraMeta.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                u.Col3.Contains(s, StringComparison.OrdinalIgnoreCase));
        }

        var sorted = SortAdminRows(q.ToList());
        UserRows.Clear();
        foreach (var item in sorted) UserRows.Add(item);
        OnPropertyChanged(nameof(HasNoUsers));
    }

    private async Task LoadSettingsAsync()
    {
        var settingsTask = _apiClient.GetRawAppSettingsAsync();
        var lookupTask = LoadSettingsLookupsAsync();
        await Task.WhenAll(settingsTask, lookupTask);

        var res = settingsTask.Result;
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat pengaturan toko."; return; }

        ApplySettingsSnapshot(res.Data);
        _ = LoadCompanyLogoAsync();
    }

    private async Task LoadSettingsLookupsAsync()
    {
        try
        {
            var gTask = _apiClient.GetRowsAsync("/api/inventory/gudang-list");
            var uTask = _apiClient.GetRowsAsync("/api/master/units");
            var cTask = _apiClient.GetRowsAsync("/api/master/branches");
            var pTask = _apiClient.GetRowsAsync("/api/master/customers?limit=50");
            await Task.WhenAll(gTask, uTask, cTask, pTask);

            if (gTask.Result.Success && gTask.Result.Data is { Count: > 0 } gudangs)
            {
                foreach (var r in gudangs)
                    EnsureOption(GudangOptions, r.GetString("KODE_GUDANG", ""));
            }
            if (uTask.Result.Success && uTask.Result.Data is { Count: > 0 } units)
            {
                foreach (var r in units)
                    EnsureOption(SatuanOptions, r.GetString("KODE_SATUAN", ""));
            }
            if (cTask.Result.Success && cTask.Result.Data is { Count: > 0 } branches)
            {
                foreach (var r in branches)
                {
                    var kd = r.GetString("KODE_CABANG", "");
                    var nm = r.GetString("NAMA_CABANG", "");
                    EnsureOption(CabangOptions, string.IsNullOrWhiteSpace(nm) ? kd : $"{kd}-{nm}");
                }
            }
            if (pTask.Result.Success && pTask.Result.Data is { Count: > 0 } custs)
            {
                foreach (var r in custs)
                    EnsureOption(PelangganOptions, r.GetString("KODE_PELANGGAN", ""));
            }
        }
        catch
        {
            // Lookup bersifat opsional; jangan blok load pengaturan utama
        }
    }

    private static void EnsureOption(ObservableCollection<string> target, string? value)
    {
        var t = value?.Trim();
        if (string.IsNullOrWhiteSpace(t)) return;
        if (!target.Any(x => string.Equals(x, t, StringComparison.OrdinalIgnoreCase)))
            target.Add(t);
    }

    private void ApplySettingsSnapshot(DataRowItem d)
    {
        _isLoadingSettings = true;
        try
        {
            _loadedSettingsRow = d;
            _rawSettingsSnapshot = d.Fields.ToDictionary(kv => kv.Key, kv => (string?)(kv.Value.ValueKind == System.Text.Json.JsonValueKind.Null ? "" : kv.Value.ToString()), StringComparer.OrdinalIgnoreCase);

            static bool Flag(DataRowItem r, string key, bool fallback = false)
            {
                var s = r.GetString(key, "");
                if (string.IsNullOrWhiteSpace(s)) return fallback;
                if (int.TryParse(s, out var i)) return i != 0;
                return bool.TryParse(s, out var b) && b;
            }
            static double Num(DataRowItem r, string key, double fallback = 0) =>
                double.TryParse(r.GetString(key, ""), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
            static string Str(DataRowItem r, string key, string fallback = "") => r.GetString(key, fallback).Trim();

            NamaPerusahaan = Str(d, "NAMA_PERUSAHAAN");
            BidangUsaha = Str(d, "BIDANG_USAHA");
            AlamatPerusahaan = Str(d, "ALAMAT");
            KotaPerusahaan = Str(d, "KOTA");
            KodePosPerusahaan = Str(d, "KODEPOS");
            ProvinsiPerusahaan = Str(d, "PROVINSI");
            TelpPerusahaan = Str(d, "TELP");
            FaxPerusahaan = Str(d, "FAX");
            EmailPerusahaan = Str(d, "EMAIL");
            WebsitePerusahaan = Str(d, "WEBSITE");
            NpwpPerusahaan = Str(d, "npwp");
            PemilikPerusahaan = Str(d, "pemilik");

            FakturHeader1 = Str(d, "FAKTUR_HEADER1");
            FakturHeader2 = Str(d, "FAKTUR_HEADER2");
            HeaderStruk3 = Str(d, "headerStruk3");
            FakturFooter1 = Str(d, "FAKTUR_FOOTER1");
            FakturFooter2 = Str(d, "FAKTUR_FOOTER2");
            FakturFooter3 = Str(d, "FAKTUR_FOOTER3");
            PromoNote = Str(d, "PROMO_NOTE");
            PoNote = Str(d, "PO_NOTE");
            var fns = Str(d, "FIELDNAMASTRUK", "0");
            FieldNamaStrukIndex = (fns == "1" || fns.Equals("ALIAS", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
            UkuranKertasStruk = string.IsNullOrWhiteSpace(Str(d, "ukuranKertasStruk")) ? "58" : Str(d, "ukuranKertasStruk");
            CetakLogoStruk = Flag(d, "cetakLogoStruk");
            AutoCetakStruk = Flag(d, "autoCetakStruk");

            var gdBeli = Str(d, "GUDANG_PEMBELIAN");
            var gdJual = Str(d, "GUDANG_PENJUALAN");
            GudangPembelian = string.IsNullOrWhiteSpace(gdBeli) ? "GD01" : gdBeli;
            GudangPenjualan = string.IsNullOrWhiteSpace(gdJual) ? "GD01" : gdJual;
            PelangganDefault = string.IsNullOrWhiteSpace(Str(d, "pelangganDefault")) ? "Tunai" : Str(d, "pelangganDefault");
            PemasokDefault = Str(d, "pemasokDefault");
            CabangDefault = Str(d, "cabangDefault");
            PrinterDefault = Str(d, "printerDefault");
            SatuanDefault = string.IsNullOrWhiteSpace(Str(d, "satuanDefault")) ? "PCS" : Str(d, "satuanDefault");
            IdPencarian = string.IsNullOrWhiteSpace(Str(d, "ID_PENCARIAN")) ? "Barcode" : Str(d, "ID_PENCARIAN");

            EnsureOption(GudangOptions, GudangPembelian);
            EnsureOption(GudangOptions, GudangPenjualan);
            EnsureOption(SatuanOptions, SatuanDefault);
            EnsureOption(PelangganOptions, PelangganDefault);

            UpdateHrgBeli = Flag(d, "UPDATE_HRGBELI");
            UpdateHrgJual = Flag(d, "UPDATE_HRGJUAL");
            IjinUserUpdateJual = Flag(d, "IJIN_USER_UPDATE_JUAL");
            IjinUserUpdateDiskon = Flag(d, "IJIN_USER_UPDATE_DISKON");
            IjinStokMin = Flag(d, "IJIN_STOKMIN");
            AktifSetoranKasir = Flag(d, "AKTIFSETORANKASIR", true);
            AktifKas = Flag(d, "AKTIFKAS");
            KonfirmasiCetak = Flag(d, "KONFIRMASI_CETAK", true);
            BarcodeSmKode = Flag(d, "BARCODE_SM_KODE", true);
            BlockBelowCost = Flag(d, "blockBelowCost");
            AktifMultiSatuan = Flag(d, "aktifMultiSatuan", true);
            TampilHrgGrosir = Flag(d, "tampilHrgGrosir");
            PpnPersen = Num(d, "ppnPersen", 0);

            PosisiCabang = string.IsNullOrWhiteSpace(Str(d, "posisiCabang")) ? "001-Pusat" : Str(d, "posisiCabang");
            EnsureOption(CabangOptions, PosisiCabang);
            ProteksiDeleteKasir = Flag(d, "proteksiDeleteKasir");
            SimpanHrgJualBarang = Flag(d, "simpanHrgJualBarang");
            UpdateJmlBarangSama = Flag(d, "updateJmlBarangSama", true);
            AktifPromo = Flag(d, "AKTIF_PROMO", true);
            TampilBhpTransaksi = Flag(d, "tampilBhpTransaksi");
            AktifHargaBertingkat = Flag(d, "aktifHargaBertingkat");
            AktifDualDisplay = Flag(d, "aktifDualDisplay");
            HadiahMember = Flag(d, "HADIAH_MEMBER");
            AktifLevel = Flag(d, "AKTIF_LEVEL", true);
            HrgLevelDgnPersen = Flag(d, "HRGLEVELDGNPERSEN");
            AktifAndroidOnline = Flag(d, "aktifAndroidOnline");
            MaxCari = Num(d, "maxCari", 100);

            UsrLogin = Flag(d, "USR_LOGIN");
            AktifUserLog = Flag(d, "AKTIF_USER_LOG");
            LogMaks = Math.Max(100, Num(d, "LOG_MAKS", 1000));
            BackupLogSblmHapus = Flag(d, "BACKUP_LOG_SBLMHAPUS", true);

            PoinDariTotalJual = Flag(d, "POIN_DARI_TOTALJUAL", true);
            OperatorPoin = string.IsNullOrWhiteSpace(Str(d, "OPERATOR")) ? ">=" : Str(d, "OPERATOR");
            NominalPoin = Num(d, "NOMINAL", 20000);
            PoinBonus = Num(d, "POIN_BONUS", 1);
            NilaiPoin = Num(d, "NILAI_POIN", 750);
            MinBeliVoucher = Num(d, "MIN_BELI_VOUCHER", 100000);
            PromoVcrAktif = Flag(d, "PROMOVCR_AKTIF");
            PromoVcrMinTrans = Num(d, "PROMOVCR_MINTRANS", 100000);
            PromoVcrNominal = Num(d, "PROMOVCR_NOMINAL", 5000);
            PromoVcrMasa = Math.Max(1, Num(d, "PROMOVCR_MASA", 30));
            PromoVcrKet1 = Str(d, "PROMOVCR_KET1");
            PromoVcrKet2 = Str(d, "PROMOVCR_KET2");
            PromoVcrKet3 = Str(d, "PROMOVCR_KET3");

            PrefikBeli = NormalizePrefix(Str(d, "PREFIK_BELI"), "PO");
            PrefikReturBeli = NormalizePrefix(Str(d, "PREFIK_RETUR_BELI"), "PR");
            PrefikPetty = NormalizePrefix(Str(d, "PREFIK_PETTY"), "PC");
            PrefikJual = NormalizePrefix(Str(d, "PREFIK_JUAL"), "TS");
            PrefikReturJual = NormalizePrefix(Str(d, "PREFIK_RETUR_JUAL"), "TR");
            PrefikPenyesuaian = NormalizePrefix(Str(d, "PREFIK_PENYESUAIAN"), "PS");
            PrefikService = NormalizePrefix(Str(d, "PREFIK_SERVICE"), "SV");

            Pembulatan = Num(d, "PEMBULATAN", 0);
            ModePembulatan = string.IsNullOrWhiteSpace(Str(d, "modePembulatan")) ? "KEATAS" : Str(d, "modePembulatan").ToUpperInvariant();
            MasaAktifMemberBulan = Math.Max(1, Num(d, "masaAktifMemberBulan", 12));

            SettingIniSynced = Flag(d, "_settingIniSynced");
            var iniPath = Str(d, "_settingIniPath");
            SettingIniStatusText = SettingIniSynced
                ? $"Tersinkron ke Setting.ini KASIR.exe ({iniPath})"
                : "Mode API / Extended Store (Setting.ini lokal tidak ditemukan)";

            _loadedSettingsPayload = BuildSettingsPayload();
            ChangedSettingsCount = 0;
            OnPropertyChanged(nameof(HasUnsavedSettingsChanges));
            OnPropertyChanged(nameof(UnsavedChangesText));
            OnPropertyChanged(nameof(ReceiptPreviewText));
            OnPropertyChanged(nameof(RoundingSimulationText));
            OnPropertyChanged(nameof(LoyaltySummaryText));
        }
        finally
        {
            _isLoadingSettings = false;
        }
    }

    [RelayCommand]
    private void RevertSettingsChanges()
    {
        if (_loadedSettingsRow is null) return;
        ApplySettingsSnapshot(_loadedSettingsRow);
        StatusMessage = "Perubahan pengaturan dibatalkan.";
    }

    public async Task LoadCompanyLogoAsync()
    {
        var res = await _apiClient.DownloadCompanyLogoAsync();
        CompanyLogoBytes = res.Success && res.Data is { Length: > 0 } ? res.Data : null;
    }

    public async Task<bool> UploadCompanyLogoAsync(byte[] bytes, string fileName)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.UploadCompanyLogoAsync(bytes, fileName);
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mengunggah logo."; return false; }
            CompanyLogoBytes = bytes;
            StatusMessage = "Logo perusahaan berhasil diperbarui.";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> DeleteCompanyLogoAsync()
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.DeleteCompanyLogoAsync();
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus logo."; return false; }
            CompanyLogoBytes = null;
            StatusMessage = "Logo perusahaan dihapus (PDF menggunakan monogram inisial).";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SearchLogsAsync() => await LoadAsync();

    [RelayCommand]
    private async Task ClearLogSearchAsync()
    {
        LogSearchQuery = string.Empty;
        await LoadAsync();
    }

    private async Task LoadLogsAsync()
    {
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";
        var qParam = string.IsNullOrWhiteSpace(LogSearchQuery) ? "" : $"&q={Uri.EscapeDataString(LogSearchQuery.Trim())}";
        var collection = new IncrementalLoadingCollection<AdminRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/admin/logs?page={page}&limit={limit}{sortParam}{qParam}");
            if (!res.Success || res.Data is null)
            {
                if (page == 1)
                {
                    ErrorKind = res.ErrorKind;
                    ErrorMessage = res.Error ?? "Gagal memuat riwayat aktivitas.";
                }
                return ([], false);
            }

            var batch = res.Data.Select(r =>
            {
                var datePart = r.GetString("DATELOG", r.GetString("TGL", r.GetString("WAKTU", "-"))).Split('T')[0];
                var timePart = r.GetString("TIMELOG", r.GetString("JAM", ""));
                var stamp = string.IsNullOrWhiteSpace(timePart) ? datePart : $"{datePart} {timePart}";
                return new AdminRowModel(
                    stamp,
                    r.GetString("IDUSER", r.GetString("USR_ID", "-")),
                    r.GetString("NOREF", r.GetString("MODUL", "-")),
                    r.GetString("ACTIVITY", r.GetString("KETERANGAN", "-")));
            }).ToList();

            return (batch, res.Meta?.HasMore == true && batch.Count > 0);
        }, pageSize: 50);

        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
    }

    private async Task LoadBackupsAsync()
    {
        var bTask = _apiClient.GetRowsAsync("/api/admin/backups");
        var pTask = _apiClient.GetRowAsync("/api/admin/periods");
        await Task.WhenAll(bTask, pTask);

        if (pTask.Result.Success && pTask.Result.Data is { } pData)
        {
            var active = pData.GetString("activePeriod", "");
            ActivePeriodLabel = string.IsNullOrWhiteSpace(active) ? "Belum ada periode aktif" : active;
            PeriodHistory.Clear();
            if (pData.Fields.TryGetValue("periods", out var pArr) && pArr.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var el in pArr.EnumerateArray())
                {
                    var kp = el.TryGetProperty("KODE_PERIODE", out var kEl) ? (kEl.GetString() ?? "").Trim() : "";
                    var isAct = el.TryGetProperty("AKTIF", out var aEl) && aEl.TryGetInt32(out var ai) && ai == 1;
                    if (!string.IsNullOrWhiteSpace(kp))
                        PeriodHistory.Add(new PeriodHistoryVm(kp, isAct ? $"{kp} (Aktif)" : kp, isAct));
                }
            }
        }

        var res = bTask.Result;
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat daftar backup."; return; }

        BackupFiles.Clear();
        BackupFolderText = string.Empty;
        foreach (var r in res.Data)
        {
            var fn = r.GetString("fileName", r.GetString("NAME", "-"));
            var sizeStr = r.GetString("sizeFormatted", r.GetString("LENGTH", "-"));
            var created = r.GetString("createdAt", r.GetString("CREATIONTIME", "-"));
            var folder = r.GetString("folder", "");
            if (string.IsNullOrWhiteSpace(BackupFolderText) && !string.IsNullOrWhiteSpace(folder))
                BackupFolderText = folder;
            BackupFiles.Add(new BackupFileVm(fn, sizeStr, created, r.GetInt("length"), folder));
        }
        OnPropertyChanged(nameof(HasNoBackups));
    }

    public async Task<byte[]?> DownloadBackupBytesAsync(string fileName)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.DownloadBackupAsync(fileName);
            if (!res.Success || res.Data is null)
            {
                ErrorMessage = res.Error ?? "Gagal mengunduh file backup.";
                return null;
            }
            return res.Data;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public async Task<bool> DeleteBackupAsync(string fileName)
    {
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.DeleteBackupAsync(fileName);
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus file backup."; return false; }
            StatusMessage = $"File backup {fileName} berhasil dihapus.";
            await LoadBackupsAsync();
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadExcelCountsAsync()
    {
        try
        {
            var res = await _apiClient.GetRowAsync("/api/admin/excel/counts");
            if (!res.Success || res.Data is null) return;
            var id = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
            string Fmt(string key) => res.Data.GetInt(key).ToString("N0", id);
            CountBarang = Fmt("barang");
            CountKonversi = Fmt("konversi");
            CountDivisi = Fmt("divisi");
            CountSatuan = Fmt("satuan");
            CountKelompok = Fmt("kelompok");
            CountPemasok = Fmt("pemasok");
            CountKaryawan = Fmt("karyawan");
            CountPelanggan = Fmt("pelanggan");
        }
        catch { /* badge opsional */ }
    }

    private List<AdminRowModel> SortAdminRows(List<AdminRowModel> list)
    {
        Func<AdminRowModel, string?> selector = SortColumn switch
        {
            "col1" => r => r.Col1,
            "col2" => r => r.Col2,
            "col3" => r => r.Col3,
            "col4" => r => r.Col4,
            _ => r => r.Col1
        };
        return NaturalSortHelper.Sort(list, selector, SortDescending);
    }

    private Dictionary<string, string?> BuildSettingsPayload()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["namaPerusahaan"] = NamaPerusahaan.Trim(),
            ["bidangUsaha"] = BidangUsaha.Trim(),
            ["alamat"] = AlamatPerusahaan.Trim(),
            ["kota"] = KotaPerusahaan.Trim(),
            ["kodePos"] = KodePosPerusahaan.Trim(),
            ["provinsi"] = ProvinsiPerusahaan.Trim(),
            ["telp"] = TelpPerusahaan.Trim(),
            ["fax"] = FaxPerusahaan.Trim(),
            ["email"] = EmailPerusahaan.Trim(),
            ["website"] = WebsitePerusahaan.Trim(),
            ["npwp"] = NpwpPerusahaan.Trim(),
            ["pemilik"] = PemilikPerusahaan.Trim(),
            ["fakturHeader1"] = FakturHeader1.Trim(),
            ["fakturHeader2"] = FakturHeader2.Trim(),
            ["headerStruk3"] = HeaderStruk3.Trim(),
            ["fakturFooter1"] = FakturFooter1.Trim(),
            ["fakturFooter2"] = FakturFooter2.Trim(),
            ["fakturFooter3"] = FakturFooter3.Trim(),
            ["promoNote"] = PromoNote.Trim(),
            ["poNote"] = PoNote.Trim(),
            ["fieldNamaStruk"] = FieldNamaStrukIndex == 1 ? "1" : "0",
            ["ukuranKertasStruk"] = string.IsNullOrWhiteSpace(UkuranKertasStruk) ? "58" : UkuranKertasStruk.Trim(),
            ["cetakLogoStruk"] = CetakLogoStruk ? "1" : "0",
            ["autoCetakStruk"] = AutoCetakStruk ? "1" : "0",
            ["gudangPembelian"] = string.IsNullOrWhiteSpace(GudangPembelian) ? "GD01" : GudangPembelian.Trim(),
            ["gudangPenjualan"] = string.IsNullOrWhiteSpace(GudangPenjualan) ? "GD01" : GudangPenjualan.Trim(),
            ["pelangganDefault"] = string.IsNullOrWhiteSpace(PelangganDefault) ? "Tunai" : PelangganDefault.Trim(),
            ["pemasokDefault"] = PemasokDefault.Trim(),
            ["cabangDefault"] = CabangDefault.Trim(),
            ["printerDefault"] = PrinterDefault.Trim(),
            ["satuanDefault"] = string.IsNullOrWhiteSpace(SatuanDefault) ? "PCS" : SatuanDefault.Trim(),
            ["idPencarian"] = string.IsNullOrWhiteSpace(IdPencarian) ? "Barcode" : IdPencarian.Trim(),
            ["updateHrgBeli"] = UpdateHrgBeli ? "1" : "0",
            ["updateHrgJual"] = UpdateHrgJual ? "1" : "0",
            ["ijinUserUpdateJual"] = IjinUserUpdateJual ? "1" : "0",
            ["ijinUserUpdateDiskon"] = IjinUserUpdateDiskon ? "1" : "0",
            ["ijinStokMin"] = IjinStokMin ? "1" : "0",
            ["aktifSetoranKasir"] = AktifSetoranKasir ? "1" : "0",
            ["aktifKas"] = AktifKas ? "1" : "0",
            ["konfirmasiCetak"] = KonfirmasiCetak ? "1" : "0",
            ["barcodeSmKode"] = BarcodeSmKode ? "1" : "0",
            ["blockBelowCost"] = BlockBelowCost ? "1" : "0",
            ["aktifMultiSatuan"] = AktifMultiSatuan ? "1" : "0",
            ["tampilHrgGrosir"] = TampilHrgGrosir ? "1" : "0",
            ["ppnPersen"] = SafeNum(PpnPersen).ToString(inv),
            ["posisiCabang"] = PosisiCabang.Trim(),
            ["proteksiDeleteKasir"] = ProteksiDeleteKasir ? "1" : "0",
            ["simpanHrgJualBarang"] = SimpanHrgJualBarang ? "1" : "0",
            ["updateJmlBarangSama"] = UpdateJmlBarangSama ? "1" : "0",
            ["aktifPromo"] = AktifPromo ? "1" : "0",
            ["tampilBhpTransaksi"] = TampilBhpTransaksi ? "1" : "0",
            ["aktifHargaBertingkat"] = AktifHargaBertingkat ? "1" : "0",
            ["aktifDualDisplay"] = AktifDualDisplay ? "1" : "0",
            ["hadiahMember"] = HadiahMember ? "1" : "0",
            ["aktifLevel"] = AktifLevel ? "1" : "0",
            ["hrgLevelDgnPersen"] = HrgLevelDgnPersen ? "1" : "0",
            ["aktifAndroidOnline"] = AktifAndroidOnline ? "1" : "0",
            ["maxCari"] = ((int)SafeNum(MaxCari, 100)).ToString(inv),
            ["usrLogin"] = UsrLogin ? "1" : "0",
            ["aktifUserLog"] = AktifUserLog ? "1" : "0",
            ["logMaks"] = ((int)Math.Max(100, SafeNum(LogMaks, 1000))).ToString(inv),
            ["backupLogSblmHapus"] = BackupLogSblmHapus ? "1" : "0",
            ["poinDariTotalJual"] = PoinDariTotalJual ? "1" : "0",
            ["operatorPoin"] = string.IsNullOrWhiteSpace(OperatorPoin) ? ">=" : OperatorPoin.Trim(),
            ["nominalPoin"] = SafeNum(NominalPoin).ToString(inv),
            ["poinBonus"] = ((int)Math.Max(0, SafeNum(PoinBonus))).ToString(inv),
            ["nilaiPoin"] = SafeNum(NilaiPoin).ToString(inv),
            ["minBeliVoucher"] = SafeNum(MinBeliVoucher).ToString(inv),
            ["promoVcrAktif"] = PromoVcrAktif ? "1" : "0",
            ["promoVcrMinTrans"] = SafeNum(PromoVcrMinTrans).ToString(inv),
            ["promoVcrNominal"] = SafeNum(PromoVcrNominal).ToString(inv),
            ["promoVcrMasa"] = ((int)Math.Max(1, SafeNum(PromoVcrMasa, 30))).ToString(inv),
            ["promoVcrKet1"] = PromoVcrKet1.Trim(),
            ["promoVcrKet2"] = PromoVcrKet2.Trim(),
            ["promoVcrKet3"] = PromoVcrKet3.Trim(),
            ["prefikBeli"] = NormalizePrefix(PrefikBeli, "PO"),
            ["prefikReturBeli"] = NormalizePrefix(PrefikReturBeli, "PR"),
            ["prefikPetty"] = NormalizePrefix(PrefikPetty, "PC"),
            ["prefikJual"] = NormalizePrefix(PrefikJual, "TS"),
            ["prefikReturJual"] = NormalizePrefix(PrefikReturJual, "TR"),
            ["prefikPenyesuaian"] = NormalizePrefix(PrefikPenyesuaian, "PS"),
            ["prefikService"] = NormalizePrefix(PrefikService, "SV"),
            ["pembulatan"] = SafeNum(Pembulatan).ToString(inv),
            ["modePembulatan"] = string.IsNullOrWhiteSpace(ModePembulatan) ? "KEATAS" : ModePembulatan.Trim().ToUpperInvariant(),
            ["masaAktifMemberBulan"] = ((int)Math.Max(1, SafeNum(MasaAktifMemberBulan, 12))).ToString(inv)
        };
    }

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var payload = BuildSettingsPayload();
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.UpdateAppSettingsMapAsync(payload);
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan pengaturan."; return; }
            _loadedSettingsPayload = new Dictionary<string, string?>(payload, StringComparer.OrdinalIgnoreCase);
            ChangedSettingsCount = 0;
            OnPropertyChanged(nameof(HasUnsavedSettingsChanges));
            OnPropertyChanged(nameof(UnsavedChangesText));
            var fresh = await _apiClient.GetRawAppSettingsAsync();
            if (fresh.Success && fresh.Data is not null)
                _loadedSettingsRow = fresh.Data;
            StatusMessage = SettingIniSynced
                ? "Pengaturan berhasil disimpan ke DB SETING, Setting.ini (KASIR.exe), & tercatat di USR_LOG."
                : "Pengaturan berhasil disimpan ke DB SETING & tercatat di USR_LOG.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClosePeriodAsync()
    {
        if (string.IsNullOrWhiteSpace(KodePeriode)) return;
        var res = await _apiClient.PostAsync($"/api/admin/close-period?kodePeriode={Uri.EscapeDataString(KodePeriode.Trim())}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal tutup periode."; return; }
        StatusMessage = $"Tutup periode {KodePeriode} selesai.";
    }

    [RelayCommand]
    private async Task RecalcKartuStokAsync()
    {
        var res = await _apiClient.PostAsync("/api/admin/recalc-kartu-stok");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal rekalkulasi kartu stok."; return; }
        StatusMessage = "Rekalkulasi kartu stok selesai.";
    }

    public async Task<bool> RunInventoryUtilityAsync()
    {
        var actions = new List<string>();
        if (UtilClearInitialStock) actions.Add("clear-initial-stock");
        if (UtilDeactivateZeroStock) actions.Add("deactivate-zero-stock");
        if (UtilActivateAllItems) actions.Add("activate-all-items");
        if (UtilRecalcMemberLevels) actions.Add("recalc-member-levels");
        if (UtilPurgeInactiveItems) actions.Add("purge-inactive-items");
        if (UtilSyncFinalStock) actions.Add("sync-final-stock");

        if (actions.Count == 0)
        {
            ErrorMessage = "Pilih minimal 1 aksi Utility Inventori.";
            return false;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var res = await _apiClient.PostAsync("/api/admin/utility/inventory", new { actions });
            if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menjalankan Utility Inventori."; return false; }
            UtilClearInitialStock = UtilDeactivateZeroStock = UtilActivateAllItems =
                UtilRecalcMemberLevels = UtilPurgeInactiveItems = UtilSyncFinalStock = false;
            StatusMessage = $"Utility Inventori selesai ({actions.Count} aksi diproses & tercatat di USR_LOG).";
            return true;
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task RunBackupAsync()
    {
        var res = await _apiClient.PostAsync("/api/admin/backup");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal membuat backup database."; return; }
        StatusMessage = "Backup database selesai.";
        await LoadBackupsAsync();
    }

    public async Task<bool> SaveUserAsync(UserCreateUpdateRequest req)
    {
        var res = await _apiClient.PostAsync("/api/admin/users", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan user."; return false; }
        StatusMessage = $"User {req.UsrId} disimpan.";
        await LoadUsersAsync();
        return true;
    }

    public async Task<bool> ToggleUserActiveAsync(AdminRowModel row)
    {
        var newStatus = row.IsStatusActive ? 0 : 1;
        var req = new UserCreateUpdateRequest
        {
            UsrId = row.Col1,
            KodeKaryawan = string.IsNullOrWhiteSpace(row.ExtraMeta) ? row.Col1 : row.ExtraMeta,
            NamaKaryawan = row.Col2,
            UsrLevel = row.Col3,
            Aktif = newStatus,
            ApiPassword = null
        };
        var res = await _apiClient.PostAsync("/api/admin/users", req);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal mengubah status user."; return false; }
        StatusMessage = newStatus == 1 ? $"User {row.Col1} diaktifkan kembali." : $"User {row.Col1} dinonaktifkan.";
        await LoadUsersAsync();
        return true;
    }

    public async Task<bool> DeactivateUserAsync(string usrId)
    {
        var res = await _apiClient.DeleteAsync($"/api/admin/users/{Uri.EscapeDataString(usrId)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menonaktifkan user."; return false; }
        StatusMessage = $"User {usrId} dinonaktifkan.";
        await LoadUsersAsync();
        return true;
    }

    public Task<Infrastructure.Api.Models.ApiResponse<List<DataRowItem>>> GetUserMenusAsync(string usrId) =>
        _apiClient.GetRowsAsync($"/api/admin/users/{Uri.EscapeDataString(usrId)}/menus");

    public async Task<bool> SaveUserMenusAsync(string usrId, List<UserMenuPermissionItem> items)
    {
        var res = await _apiClient.PutAsync($"/api/admin/users/{Uri.EscapeDataString(usrId)}/menus", items);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan hak akses."; return false; }
        StatusMessage = $"Hak akses {usrId} diperbarui.";
        return true;
    }

    // ==================== EXCEL EXPORT / IMPORT METHODS ====================

    public string BuildSelectedSheetsParam()
    {
        var list = new List<string>();
        if (SheetBarang) list.Add("Barang");
        if (SheetKonversi) list.Add("Konversi");
        if (SheetDivisi) list.Add("Divisi");
        if (SheetSatuan) list.Add("Satuan");
        if (SheetKelompok) list.Add("Kelompok");
        if (SheetPemasok) list.Add("Pemasok");
        if (SheetKaryawan) list.Add("Karyawan");
        if (SheetPelanggan) list.Add("Pelanggan");
        return list.Count == 8 ? "all" : string.Join(",", list);
    }

    [RelayCommand]
    private void SelectAllExcelSheets()
    {
        bool allSelected = SheetBarang && SheetKonversi && SheetDivisi && SheetSatuan &&
                           SheetKelompok && SheetPemasok && SheetKaryawan && SheetPelanggan;
        bool next = !allSelected;
        SheetBarang = SheetKonversi = SheetDivisi = SheetSatuan =
            SheetKelompok = SheetPemasok = SheetKaryawan = SheetPelanggan = next;
    }

    public async Task<byte[]?> DownloadExcelAsync(bool templateOnly)
    {
        var sheets = BuildSelectedSheetsParam();
        if (string.IsNullOrWhiteSpace(sheets))
        {
            ErrorMessage = "Pilih minimal satu sheet untuk diekspor.";
            return null;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        try
        {
            var res = templateOnly
                ? await _apiClient.DownloadExcelTemplateAsync(sheets, SelectedExcelFormat)
                : await _apiClient.DownloadExcelExportAsync(sheets, SelectedExcelFormat, ExcelIncludeInactive);

            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal mengunduh file Excel.";
                return null;
            }
            return res.Data;
        }
        finally
        {
            IsBusy = false;
        }
    }

    public void SetSelectedImportFile(string path)
    {
        SelectedExcelFilePath = path;
        SelectedExcelFileName = Path.GetFileName(path);
        HasSelectedExcelFile = File.Exists(path);
        if (HasSelectedExcelFile)
        {
            var len = new FileInfo(path).Length;
            var id = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
            SelectedExcelFileSizeText = len >= 1024 * 1024
                ? $"{(len / (1024d * 1024d)).ToString("N2", id)} MB"
                : $"{(len / 1024d).ToString("N1", id)} KB";
        }
        else
        {
            SelectedExcelFileSizeText = string.Empty;
        }
        HasImportPreview = false;
        LastImportResult = null;
        ImportSummaryText = string.Empty;
        ImportSheetSummaries.Clear();
        ImportIssueLines.Clear();
        OnPropertyChanged(nameof(HasImportIssues));
    }

    public string BuildImportIssuesExportText() =>
        string.Join(Environment.NewLine, ImportIssueLines);

    public async Task<ExcelImportResultDto?> RunExcelImportAsync(bool dryRun)
    {
        if (string.IsNullOrWhiteSpace(SelectedExcelFilePath) || !File.Exists(SelectedExcelFilePath))
        {
            ErrorMessage = "Pilih file Excel (.xlsx atau .xls) terlebih dahulu.";
            return null;
        }

        var sheets = BuildSelectedSheetsParam();
        if (string.IsNullOrWhiteSpace(sheets))
        {
            ErrorMessage = "Pilih minimal satu sheet untuk diimpor.";
            return null;
        }

        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = null;
        try
        {
            var res = await _apiClient.ImportExcelAsync(
                filePath: SelectedExcelFilePath,
                dryRun: dryRun,
                sheets: sheets,
                updateExisting: ImportUpdateExisting,
                updateStock: ImportUpdateStock);

            if (!res.Success || res.Data is null)
            {
                ErrorKind = res.ErrorKind;
                ErrorMessage = res.Error ?? "Gagal memproses impor Excel.";
                return null;
            }

            var data = res.Data;
            LastImportResult = data;
            ImportSheetSummaries.Clear();
            ImportIssueLines.Clear();

            foreach (var s in data.Sheets)
            {
                ImportSheetSummaries.Add(s);
                foreach (var issue in s.Issues)
                    ImportIssueLines.Add($"[{s.SheetName} Baris {issue.RowNumber}] {(string.IsNullOrWhiteSpace(issue.Code) ? "" : $"({issue.Code}) ")}{issue.Message}");
            }
            OnPropertyChanged(nameof(HasImportIssues));

            if (dryRun)
            {
                HasImportPreview = true;
                ImportSummaryText = $"Pratinjau selesai ({data.Format.ToUpperInvariant()}): {data.TotalRows} baris dibaca — +{data.TotalInserted} baru, ~{data.TotalUpdated} diubah, {data.TotalSkipped} dilewati, {data.TotalErrors} error.";
                StatusMessage = ImportSummaryText;
            }
            else
            {
                HasImportPreview = false;
                ImportSummaryText = $"Impor berhasil disimpan ke database: +{data.TotalInserted} baru, ~{data.TotalUpdated} diubah, {data.TotalSkipped} dilewati, {data.TotalErrors} error.";
                StatusMessage = ImportSummaryText;
            }

            return data;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadReferencesAsync()
    {
        var res = await _apiClient.GetRowsAsync($"/api/master/{SelectedRefEntity}");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat data referensi."; return; }

        var idCulture = System.Globalization.CultureInfo.GetCultureInfo("id-ID");
        _allRefs = res.Data.Select(r =>
        {
            var kode = SelectedRefEntity switch
            {
                "divisions" => r.GetString("KODE_DIVISI"),
                "groups" => r.GetString("KODE_KELOMPOK"),
                "units" => r.GetString("KODE_SATUAN"),
                "warehouses" => r.GetString("KODE_GUDANG"),
                "racks" => r.GetString("KODE_RAK"),
                "banks" => r.GetString("KODE_BANK"),
                "branches" => r.GetString("KODE_CABANG"),
                "services" => r.GetString("KODE_SERVICE"),
                _ => "-"
            };
            var nama = SelectedRefEntity switch
            {
                "divisions" => r.GetString("NAMA_DIVISI"),
                "groups" => r.GetString("NAMA_KELOMPOK"),
                "units" => r.GetString("NAMA_SATUAN"),
                "warehouses" => r.GetString("NAMA_GUDANG"),
                "racks" => r.GetString("NAMA_RAK"),
                "banks" => r.GetString("NAMA_BANK"),
                "branches" => r.GetString("NAMA_CABANG"),
                "services" => r.GetString("NAMA_SERVICE"),
                _ => "-"
            };
            var extra = SelectedRefEntity switch
            {
                "groups" => r.GetString("KODE_DIVISI"),
                "services" => $"Rp {r.GetDecimal("BIAYA").ToString("N0", idCulture)}",
                _ => "-"
            };
            return new AdminRowModel(kode, nama, extra, "Aktif", ShowUserActions: false, Raw: r, ShowRefActions: true);
        }).ToList();

        ApplyRefFilters();
    }

    private void ApplyRefFilters()
    {
        IEnumerable<AdminRowModel> q = _allRefs;
        if (!string.IsNullOrWhiteSpace(RefSearchQuery))
        {
            var s = RefSearchQuery.Trim();
            q = q.Where(r =>
                r.Col1.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                r.Col2.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                r.Col3.Contains(s, StringComparison.OrdinalIgnoreCase));
        }
        var sorted = SortAdminRows(q.ToList());
        RefRows.Clear();
        foreach (var item in sorted) RefRows.Add(item);
        RefCountText = $"{RefRows.Count} item";
        OnPropertyChanged(nameof(HasNoRefs));
    }

    public async Task<bool> SaveReferenceAsync(string endpoint, object payload, string label)
    {
        var res = await _apiClient.PostAsync(endpoint, payload);
        if (!res.Success) { ErrorMessage = res.Error ?? $"Gagal menyimpan {label}."; return false; }
        StatusMessage = $"{label} berhasil disimpan.";
        await LoadAsync();
        return true;
    }

    public async Task<bool> DeleteReferenceAsync(string kode)
    {
        var res = await _apiClient.DeleteAsync($"/api/master/{SelectedRefEntity}/{Uri.EscapeDataString(kode)}");
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menghapus referensi."; return false; }
        StatusMessage = $"Referensi {kode} berhasil dihapus.";
        await LoadAsync();
        return true;
    }
}
