using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Helpers;

namespace BackOffice.ViewModels.Pages;

public sealed record AdminRowModel(string Col1, string Col2, string Col3, string Col4, bool ShowUserActions = false, DataRowItem? Raw = null, bool ShowRefActions = false);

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
    public bool IsListTab => SelectedTabIndex is 0 or 2 or 3 or 5;

    [ObservableProperty] private string _selectedRefEntity = "divisions";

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

    [ObservableProperty] private string _selectedExcelFilePath = string.Empty;
    [ObservableProperty] private string _selectedExcelFileName = "Belum ada file dipilih";
    [ObservableProperty] private bool _importUpdateExisting = true;
    [ObservableProperty] private bool _importUpdateStock;
    [ObservableProperty] private bool _hasImportPreview;
    [ObservableProperty] private string _importSummaryText = string.Empty;
    [ObservableProperty] private ExcelImportResultDto? _lastImportResult;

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
        var res = await _apiClient.GetRowsAsync("/api/admin/users");
        if (!res.Success || res.Data is null) { ErrorKind = res.ErrorKind; ErrorMessage = res.Error ?? "Gagal memuat daftar user."; return; }

        var list = SortAdminRows(res.Data.Select(r => new AdminRowModel(
            r.GetString("USR_ID"),
            r.GetString("NAMA_KARYAWAN"),
            r.GetString("USR_LEVEL"),
            r.GetInt("AKTIF") == 1 ? "Aktif" : "Nonaktif",
            true,
            r)).ToList());

        var collection = new IncrementalLoadingCollection<AdminRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<AdminRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
    }

    private async Task LoadSettingsAsync()
    {
        var res = await _apiClient.GetRawAppSettingsAsync();
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat pengaturan toko."; return; }

        var d = res.Data;
        _rawSettingsSnapshot = d.Fields.ToDictionary(kv => kv.Key, kv => (string?)(kv.Value.ValueKind == System.Text.Json.JsonValueKind.Null ? "" : kv.Value.ToString()), StringComparer.OrdinalIgnoreCase);
        static bool Flag(DataRowItem r, string key, bool fallback = false)
        {
            var s = r.GetString(key, "");
            if (string.IsNullOrWhiteSpace(s)) return fallback;
            if (int.TryParse(s, out var i)) return i == 1;
            return bool.TryParse(s, out var b) && b;
        }
        static double Num(DataRowItem r, string key, double fallback = 0) =>
            double.TryParse(r.GetString(key, ""), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;

        NamaPerusahaan = d.GetString("NAMA_PERUSAHAAN", "");
        BidangUsaha = d.GetString("BIDANG_USAHA", "");
        AlamatPerusahaan = d.GetString("ALAMAT", "");
        KotaPerusahaan = d.GetString("KOTA", "");
        KodePosPerusahaan = d.GetString("KODEPOS", "");
        ProvinsiPerusahaan = d.GetString("PROVINSI", "");
        TelpPerusahaan = d.GetString("TELP", "");
        FaxPerusahaan = d.GetString("FAX", "");
        EmailPerusahaan = d.GetString("EMAIL", "");
        WebsitePerusahaan = d.GetString("WEBSITE", "");
        NpwpPerusahaan = d.GetString("npwp", "");
        PemilikPerusahaan = d.GetString("pemilik", "");

        FakturHeader1 = d.GetString("FAKTUR_HEADER1", "");
        FakturHeader2 = d.GetString("FAKTUR_HEADER2", "");
        HeaderStruk3 = d.GetString("headerStruk3", "");
        FakturFooter1 = d.GetString("FAKTUR_FOOTER1", "");
        FakturFooter2 = d.GetString("FAKTUR_FOOTER2", "");
        FakturFooter3 = d.GetString("FAKTUR_FOOTER3", "");
        var fns = d.GetString("FIELDNAMASTRUK", "0");
        FieldNamaStrukIndex = (fns == "1" || fns.Equals("ALIAS", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
        UkuranKertasStruk = d.GetString("ukuranKertasStruk", "58");
        CetakLogoStruk = Flag(d, "cetakLogoStruk");
        AutoCetakStruk = Flag(d, "autoCetakStruk");

        GudangPembelian = d.GetString("GUDANG_PEMBELIAN", "GD01");
        GudangPenjualan = d.GetString("GUDANG_PENJUALAN", "GD01");
        PelangganDefault = d.GetString("pelangganDefault", "Tunai");
        PemasokDefault = d.GetString("pemasokDefault", "");
        CabangDefault = d.GetString("cabangDefault", "");
        PrinterDefault = d.GetString("printerDefault", "");
        SatuanDefault = d.GetString("satuanDefault", "PCS");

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

        PosisiCabang = d.GetString("posisiCabang", "001-Pusat");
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

        PrefikBeli = d.GetString("PREFIK_BELI", "PO");
        PrefikReturBeli = d.GetString("PREFIK_RETUR_BELI", "PR");
        PrefikPetty = d.GetString("PREFIK_PETTY", "PC");
        PrefikJual = d.GetString("PREFIK_JUAL", "TS");
        PrefikReturJual = d.GetString("PREFIK_RETUR_JUAL", "TR");
        PrefikPenyesuaian = d.GetString("PREFIK_PENYESUAIAN", "PS");
        PrefikService = d.GetString("PREFIK_SERVICE", "SV");

        Pembulatan = Num(d, "PEMBULATAN", 0);
        ModePembulatan = d.GetString("modePembulatan", "KEATAS");
        MasaAktifMemberBulan = Num(d, "masaAktifMemberBulan", 12);
        _ = LoadCompanyLogoAsync();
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

    private async Task LoadLogsAsync()
    {
        var sortParam = string.IsNullOrWhiteSpace(SortColumn) ? "" : $"&sortBy={Uri.EscapeDataString(SortColumn)}&sortDir={(SortDescending ? "desc" : "asc")}";
        var collection = new IncrementalLoadingCollection<AdminRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/admin/logs?page={page}&limit={limit}{sortParam}");
            if (!res.Success || res.Data is null)
            {
                if (page == 1)
                {
                    ErrorKind = res.ErrorKind;
                    ErrorMessage = res.Error ?? "Gagal memuat riwayat aktivitas.";
                }
                return ([], false);
            }

            var batch = res.Data.Select(r => new AdminRowModel(
                r.GetString("DATELOG", r.GetString("TGL", r.GetString("WAKTU", "-"))).Split('T')[0],
                r.GetString("IDUSER", r.GetString("USR_ID", "-")),
                r.GetString("NOREF", r.GetString("MODUL", "-")),
                r.GetString("ACTIVITY", r.GetString("KETERANGAN", "-")))).ToList();

            return (batch, res.Meta?.HasMore == true && batch.Count > 0);
        }, pageSize: 50);

        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
    }

    private async Task LoadBackupsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/admin/backups");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat daftar backup."; return; }

        var list = SortAdminRows(res.Data.Select(r => new AdminRowModel(
            r.GetString("fileName", r.GetString("NAME")),
            r.GetString("sizeFormatted", r.GetString("SIZE", r.GetString("LENGTH", "-"))),
            r.GetString("createdAt", r.GetString("CREATIONTIME", "-")),
            "Backup",
            false,
            r)).ToList());

        var collection = new IncrementalLoadingCollection<AdminRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<AdminRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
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

    [RelayCommand]
    private async Task SaveSettingsAsync()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var payload = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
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
            ["fieldNamaStruk"] = FieldNamaStrukIndex == 1 ? "1" : "0",
            ["ukuranKertasStruk"] = string.IsNullOrWhiteSpace(UkuranKertasStruk) ? "58" : UkuranKertasStruk.Trim(),
            ["cetakLogoStruk"] = CetakLogoStruk ? "1" : "0",
            ["autoCetakStruk"] = AutoCetakStruk ? "1" : "0",
            ["gudangPembelian"] = GudangPembelian.Trim(),
            ["gudangPenjualan"] = GudangPenjualan.Trim(),
            ["pelangganDefault"] = PelangganDefault.Trim(),
            ["pemasokDefault"] = PemasokDefault.Trim(),
            ["cabangDefault"] = CabangDefault.Trim(),
            ["printerDefault"] = PrinterDefault.Trim(),
            ["satuanDefault"] = SatuanDefault.Trim(),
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
            ["ppnPersen"] = (double.IsNaN(PpnPersen) ? 0 : PpnPersen).ToString(inv),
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
            ["maxCari"] = ((int)(double.IsNaN(MaxCari) ? 100 : MaxCari)).ToString(inv),
            ["prefikBeli"] = PrefikBeli.Trim(),
            ["prefikReturBeli"] = PrefikReturBeli.Trim(),
            ["prefikPetty"] = PrefikPetty.Trim(),
            ["prefikJual"] = PrefikJual.Trim(),
            ["prefikReturJual"] = PrefikReturJual.Trim(),
            ["prefikPenyesuaian"] = PrefikPenyesuaian.Trim(),
            ["prefikService"] = PrefikService.Trim(),
            ["pembulatan"] = (double.IsNaN(Pembulatan) ? 0 : Pembulatan).ToString(inv),
            ["modePembulatan"] = string.IsNullOrWhiteSpace(ModePembulatan) ? "KEATAS" : ModePembulatan.Trim(),
            ["masaAktifMemberBulan"] = ((int)(double.IsNaN(MasaAktifMemberBulan) ? 12 : MasaAktifMemberBulan)).ToString(inv)
        };
        var res = await _apiClient.UpdateAppSettingsMapAsync(payload);
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan pengaturan."; return; }
        StatusMessage = "Seluruh pengaturan toko berhasil disimpan & disinkronkan ke server.";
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
        SheetBarang = SheetKonversi = SheetDivisi = SheetSatuan =
            SheetKelompok = SheetPemasok = SheetKaryawan = SheetPelanggan = true;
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
        HasImportPreview = false;
        LastImportResult = null;
        ImportSummaryText = string.Empty;
        ImportSheetSummaries.Clear();
        ImportIssueLines.Clear();
        OnPropertyChanged(nameof(HasImportIssues));
    }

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
        var list = SortAdminRows(res.Data.Select(r =>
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
        }).ToList());

        var collection = new IncrementalLoadingCollection<AdminRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<AdminRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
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
