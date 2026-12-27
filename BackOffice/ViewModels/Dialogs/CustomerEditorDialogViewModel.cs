using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Dialogs;

public partial class CustomerEditorDialogViewModel : ObservableObject
{
    private readonly IKasirApiClient _apiClient;
    private int? _initialPoin;
    private bool _isEditing;

    [ObservableProperty] private string _titleText = "Tambah Pelanggan Baru";
    [ObservableProperty] private bool _isCodeReadOnly;
    [ObservableProperty] private bool _canAutoGenerateCode = true;
    [ObservableProperty] private string _kode = string.Empty;
    [ObservableProperty] private string _barcode = string.Empty;
    [ObservableProperty] private string _nama = string.Empty;
    [ObservableProperty] private string _alamat = string.Empty;
    [ObservableProperty] private string _kota = string.Empty;
    [ObservableProperty] private string _telp = string.Empty;
    [ObservableProperty] private string _hp = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private string _plevel = "Level 1";
    [ObservableProperty] private double _poin;
    [ObservableProperty] private double _batasKredit;
    [ObservableProperty] private DateTimeOffset? _tglDaftar = DateTimeOffset.Now;
    [ObservableProperty] private DateTimeOffset? _expired = DateTimeOffset.Now.AddYears(1);
    [ObservableProperty] private DateTimeOffset? _tglLahir;
    [ObservableProperty] private bool _aktif = true;
    [ObservableProperty] private bool _aktifDiskon = true;
    [ObservableProperty] private bool _aktifPoin;
    [ObservableProperty] private string? _photoSourceUrl;
    [ObservableProperty] private string? _pendingPhotoPath;
    [ObservableProperty] private bool _removePhotoRequested;
    [ObservableProperty] private string _errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoSourceUrl);
    public UpsertCustomerRequest? ResultRequest { get; private set; }

    public IReadOnlyList<string> LevelOptions { get; } = ["Level 1", "Level 2", "Level 3", "Level 4", "Level 5"];

    public CustomerEditorDialogViewModel(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));
    partial void OnPhotoSourceUrlChanged(string? value) => OnPropertyChanged(nameof(HasPhoto));

    public async Task InitializeAsync(CustomerListItemDto? existing = null)
    {
        ErrorMessage = string.Empty;
        PendingPhotoPath = null;
        RemovePhotoRequested = false;

        if (existing is not null)
        {
            _isEditing = true;
            _initialPoin = existing.Poin;
            TitleText = $"Edit Pelanggan — {existing.KodePelanggan}";
            IsCodeReadOnly = true;
            CanAutoGenerateCode = false;
            Kode = existing.KodePelanggan;
            Barcode = existing.KodePelanggan2 ?? string.Empty;
            Nama = existing.NamaPelanggan;
            Alamat = existing.Alamat ?? string.Empty;
            Kota = existing.Kota ?? string.Empty;
            Telp = existing.NoTlp ?? string.Empty;
            Hp = existing.NoHp ?? string.Empty;
            Email = existing.Email ?? string.Empty;
            Plevel = LevelOptions.FirstOrDefault(x => string.Equals(x, existing.Plevel, StringComparison.OrdinalIgnoreCase)) ?? "Level 1";
            Poin = existing.Poin;
            BatasKredit = (double)existing.BatasKredit;
            Aktif = existing.Aktif == 1;
            AktifDiskon = existing.StDiskon == 1;
            AktifPoin = existing.StPoin == 1;
            TglDaftar = existing.TglDaftar.HasValue ? new DateTimeOffset(existing.TglDaftar.Value.Date) : null;
            Expired = existing.Expired.HasValue ? new DateTimeOffset(existing.Expired.Value.Date) : null;
            TglLahir = existing.TglLahir.HasValue ? new DateTimeOffset(existing.TglLahir.Value.Date) : null;
            PhotoSourceUrl = existing.HasGambar
                ? $"{_apiClient.GetCustomerImageUrl(existing.KodePelanggan)}?t={DateTime.Now.Ticks}"
                : null;
        }
        else
        {
            _isEditing = false;
            _initialPoin = null;
            TitleText = "Tambah Pelanggan Baru";
            IsCodeReadOnly = false;
            CanAutoGenerateCode = true;
            PhotoSourceUrl = null;
            await GenerateNextCodeAsync();
        }
    }

    [RelayCommand]
    public async Task GenerateNextCodeAsync()
    {
        try
        {
            var res = await _apiClient.GetNextCustomerCodeAsync();
            if (res.Success && !string.IsNullOrWhiteSpace(res.Data?.NextCode))
                Kode = res.Data.NextCode;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "CustomerEditorDialogViewModel.GenerateNextCodeAsync failed");
        }
    }

    public void SetPickedPhoto(string path)
    {
        PendingPhotoPath = path;
        RemovePhotoRequested = false;
        PhotoSourceUrl = path;
    }

    [RelayCommand]
    public void ClearPhoto()
    {
        PendingPhotoPath = null;
        RemovePhotoRequested = true;
        PhotoSourceUrl = null;
    }

    public bool TryBuildRequest(out UpsertCustomerRequest req)
    {
        req = new UpsertCustomerRequest();
        var kode = Kode?.Trim() ?? string.Empty;
        var nama = Nama?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kode) || string.IsNullOrEmpty(nama))
        {
            ErrorMessage = "Kode Pelanggan dan Nama Pelanggan wajib diisi.";
            return false;
        }

        ErrorMessage = string.Empty;
        req = new UpsertCustomerRequest
        {
            KodePelanggan = kode,
            KodePelanggan2 = Barcode?.Trim(),
            NamaPelanggan = nama,
            Alamat = Alamat?.Trim(),
            Kota = Kota?.Trim(),
            NoTlp = Telp?.Trim(),
            NoHp = Hp?.Trim(),
            Email = Email?.Trim(),
            Plevel = string.IsNullOrWhiteSpace(Plevel) ? "Level 1" : Plevel,
            Poin = _isEditing && (double.IsNaN(Poin) || (int)Poin == _initialPoin)
                ? null
                : (double.IsNaN(Poin) ? 0 : (int)Poin),
            BatasKredit = double.IsNaN(BatasKredit) ? 0m : (decimal)BatasKredit,
            TglDaftar = TglDaftar?.Date ?? DateTime.Today,
            Expired = Expired?.Date ?? DateTime.Today.AddYears(1),
            TglLahir = TglLahir?.Date,
            StDiskon = AktifDiskon ? 1 : 0,
            StPoin = AktifPoin ? 1 : 0,
            Aktif = Aktif ? 1 : 0
        };
        ResultRequest = req;
        return true;
    }
}

