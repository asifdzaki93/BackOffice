using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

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

    public bool CanUsers => _sessionService.HasMenuAccess("MN0146");
    public bool CanSettings => _sessionService.HasMenuAccess("MN0147");
    public bool CanLogs => _sessionService.HasMenuAccess("MN0150");
    public bool CanMaintenance => _sessionService.HasAnyMenuAccess("MN0149", "MN0148", "MN0009");

    public bool IsUsersTab => SelectedTabIndex == 0;
    public bool IsSettingsTab => SelectedTabIndex == 1;
    public bool IsLogsTab => SelectedTabIndex == 2;
    public bool IsMaintenanceTab => SelectedTabIndex == 3;
    public bool IsListTab => SelectedTabIndex is 0 or 2 or 3;

    public AdminPageViewModel(IKasirApiClient apiClient, ISessionService sessionService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
    }

    partial void OnSelectedTabIndexChanged(int value)
    {
        OnPropertyChanged(nameof(IsUsersTab));
        OnPropertyChanged(nameof(IsSettingsTab));
        OnPropertyChanged(nameof(IsLogsTab));
        OnPropertyChanged(nameof(IsMaintenanceTab));
        OnPropertyChanged(nameof(IsListTab));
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

        var list = res.Data.Select(r => new AdminRowModel(
            r.GetString("USR_ID"),
            r.GetString("NAMA_KARYAWAN"),
            r.GetString("USR_LEVEL"),
            r.GetInt("AKTIF") == 1 ? "Aktif" : "Nonaktif",
            true,
            r)).ToList();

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
        var collection = new IncrementalLoadingCollection<AdminRowModel>(async (page, limit) =>
        {
            var res = await _apiClient.GetRowsAsync($"/api/admin/logs?page={page}&limit={limit}");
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
                r.GetString("TGL", r.GetString("WAKTU", "-")).Split('T')[0],
                r.GetString("USR_ID", r.GetString("IDUSER", "-")),
                r.GetString("MODUL", r.GetString("NOREF", "-")),
                r.GetString("KETERANGAN", r.GetString("ACTIVITY", "-")))).ToList();

            return (batch, res.Meta?.HasMore == true && batch.Count > 0);
        }, pageSize: 50);

        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
    }

    private async Task LoadBackupsAsync()
    {
        var res = await _apiClient.GetRowsAsync("/api/admin/backups");
        if (!res.Success || res.Data is null) { ErrorMessage = res.Error ?? "Gagal memuat daftar backup."; return; }

        var list = res.Data.Select(r => new AdminRowModel(
            r.GetString("fileName", r.GetString("NAME")),
            r.GetString("sizeFormatted", r.GetString("SIZE")),
            r.GetString("createdAt", "-"),
            "Backup",
            false,
            r)).ToList();

        var collection = new IncrementalLoadingCollection<AdminRowModel>((page, limit) =>
        {
            var slice = list.Skip((page - 1) * limit).Take(limit).ToList();
            return Task.FromResult<(IReadOnlyList<AdminRowModel>, bool)>((slice, page * limit < list.Count));
        }, pageSize: 50);
        await collection.LoadMoreItemsAsync(50);
        Rows = collection;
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
}
