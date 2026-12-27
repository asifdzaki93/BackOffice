using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.ViewModels.Dialogs;

public partial class SupplierEditorDialogViewModel : ObservableObject
{
    private readonly IKasirApiClient _apiClient;

    [ObservableProperty] private string _titleText = "Tambah Pemasok Baru";
    [ObservableProperty] private bool _isCodeReadOnly;
    [ObservableProperty] private bool _canAutoGenerateCode = true;
    [ObservableProperty] private string _kode = string.Empty;
    [ObservableProperty] private string _nama = string.Empty;
    [ObservableProperty] private string _alamat = string.Empty;
    [ObservableProperty] private string _kota = string.Empty;
    [ObservableProperty] private string _telp = string.Empty;
    [ObservableProperty] private string _hp = string.Empty;
    [ObservableProperty] private string _email = string.Empty;
    [ObservableProperty] private DateTimeOffset? _tglLahir;
    [ObservableProperty] private double _batasKredit;
    [ObservableProperty] private bool _aktif = true;
    [ObservableProperty] private string _errorMessage = string.Empty;

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public UpsertSupplierRequest? ResultRequest { get; private set; }

    public SupplierEditorDialogViewModel(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    partial void OnErrorMessageChanged(string value) => OnPropertyChanged(nameof(HasError));

    public async Task InitializeAsync(SupplierListItemDto? existing = null)
    {
        ErrorMessage = string.Empty;
        if (existing is not null)
        {
            TitleText = $"Edit Pemasok — {existing.KodePemasok}";
            IsCodeReadOnly = true;
            CanAutoGenerateCode = false;
            Kode = existing.KodePemasok;
            Nama = existing.NamaPemasok;
            Alamat = existing.Alamat ?? string.Empty;
            Kota = existing.Kota ?? string.Empty;
            Telp = existing.NoTlp ?? string.Empty;
            Hp = existing.NoHp ?? string.Empty;
            Email = existing.Email ?? string.Empty;
            TglLahir = existing.TglLahir.HasValue ? new DateTimeOffset(existing.TglLahir.Value.Date) : null;
            BatasKredit = (double)existing.BatasKredit;
            Aktif = existing.Aktif == 1;
        }
        else
        {
            TitleText = "Tambah Pemasok Baru";
            IsCodeReadOnly = false;
            CanAutoGenerateCode = true;
            await GenerateNextCodeAsync();
        }
    }

    [RelayCommand]
    public async Task GenerateNextCodeAsync()
    {
        try
        {
            var res = await _apiClient.GetNextSupplierCodeAsync();
            if (res.Success && !string.IsNullOrWhiteSpace(res.Data?.NextCode))
                Kode = res.Data.NextCode;
        }
        catch (Exception ex)
        {
            Serilog.Log.Warning(ex, "SupplierEditorDialogViewModel.GenerateNextCodeAsync failed");
        }
    }

    public bool TryBuildRequest(out UpsertSupplierRequest req)
    {
        req = new UpsertSupplierRequest();
        var kode = Kode?.Trim() ?? string.Empty;
        var nama = Nama?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kode) || string.IsNullOrEmpty(nama))
        {
            ErrorMessage = "Kode Pemasok dan Nama Pemasok wajib diisi.";
            return false;
        }

        ErrorMessage = string.Empty;
        req = new UpsertSupplierRequest
        {
            KodePemasok = kode,
            NamaPemasok = nama,
            Alamat = Alamat?.Trim(),
            Kota = Kota?.Trim(),
            NoTlp = Telp?.Trim(),
            NoHp = Hp?.Trim(),
            Email = Email?.Trim(),
            TglLahir = TglLahir?.Date,
            BatasKredit = double.IsNaN(BatasKredit) ? 0m : (decimal)BatasKredit,
            Aktif = Aktif ? 1 : 0
        };
        ResultRequest = req;
        return true;
    }
}

