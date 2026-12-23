using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.Infrastructure.Helpers;

namespace WinUI3Template.ViewModels.Pages;

public sealed record AdminRowModel(string Col1, string Col2, string Col3, string Col4, bool ShowUserActions = false, DataRowItem? Raw = null);

public partial class AdminPageViewModel : ObservableRecipient
{
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private string _namaPerusahaan = string.Empty;

    [ObservableProperty]
    private string _alamatPerusahaan = string.Empty;

    [ObservableProperty]
    private string _telpPerusahaan = string.Empty;

    [ObservableProperty]
    private bool _updateHrgJual;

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

    public bool IsUsersTab => SelectedTabIndex == 0;
    public bool IsSettingsTab => SelectedTabIndex == 1;
    public bool IsLogsTab => SelectedTabIndex == 2;
    public bool IsMaintenanceTab => SelectedTabIndex == 3;
    public bool IsExcelTab => SelectedTabIndex == 4;
    public bool IsListTab => SelectedTabIndex is 0 or 2 or 3;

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
        OnPropertyChanged(nameof(IsListTab));
        SortColumn = value == 3 ? "col3" : "col1";
        SortDescending = value is 2 or 3;
        ApplyTabHeaders(value);
        _ = LoadAsync();
    }

    private void ApplyTabHeaders(int tabIndex)
    {
        ShowActionsHeader = tabIndex == 0;
        (Col1Header, Col2Header, Col3Header, Col4Header) = tabIndex switch
        {
            0 => ("ID User", "Nama Karyawan", "Level", "Status"),
            2 => ("Tanggal", "User", "No. Ref", "Aktivitas"),
            3 => ("Nama File", "Ukuran", "Waktu Dibuat", "Tipe"),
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
        var res = await _apiClient.GetAppSettingsAsync();
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat pengaturan toko."; return; }

        NamaPerusahaan = res.Data.NamaPerusahaan ?? string.Empty;
        AlamatPerusahaan = res.Data.Alamat ?? string.Empty;
        TelpPerusahaan = res.Data.Telp ?? string.Empty;
        UpdateHrgJual = res.Data.UpdateHrgJual == 1;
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
        var res = await _apiClient.PutAsync("/api/admin/settings", new UpdateAppSettingsRequest
        {
            NamaPerusahaan = NamaPerusahaan.Trim(),
            Alamat = AlamatPerusahaan.Trim(),
            Telp = TelpPerusahaan.Trim(),
            UpdateHrgJual = UpdateHrgJual ? 1 : 0
        });
        if (!res.Success) { ErrorMessage = res.Error ?? "Gagal menyimpan pengaturan."; return; }
        StatusMessage = "Pengaturan toko berhasil disimpan.";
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
}
