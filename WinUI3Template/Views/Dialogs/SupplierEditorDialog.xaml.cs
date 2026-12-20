using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class SupplierEditorDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    public UpsertSupplierRequest? ResultRequest { get; private set; }

    public SupplierEditorDialog(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        InitializeComponent();
    }

    public async Task InitializeAsync(SupplierListItemDto? existing = null)
    {
        if (existing is not null)
        {
            TitleText.Text = $"Edit Pemasok — {existing.KodePemasok}";
            KodeBox.Text = existing.KodePemasok;
            KodeBox.IsReadOnly = true;
            AutoCodeBtn.Visibility = Visibility.Collapsed;
            NamaBox.Text = existing.NamaPemasok;
            AlamatBox.Text = existing.Alamat;
            KotaBox.Text = existing.Kota;
            TelpBox.Text = existing.NoTlp;
            HpBox.Text = existing.NoHp;
            EmailBox.Text = existing.Email;
            if (existing.TglLahir.HasValue)
                TglLahirPicker.Date = new DateTimeOffset(existing.TglLahir.Value.Date);
            BatasKreditBox.Value = (double)existing.BatasKredit;
            AktifSwitch.IsOn = existing.Aktif == 1;
        }
        else
        {
            TitleText.Text = "Tambah Pemasok Baru";
            KodeBox.IsReadOnly = false;
            AutoCodeBtn.Visibility = Visibility.Visible;
            await GenerateNextCodeAsync();
        }
    }

    private async Task GenerateNextCodeAsync()
    {
        var res = await _apiClient.GetNextSupplierCodeAsync();
        if (res.Success && !string.IsNullOrWhiteSpace(res.Data?.NextCode))
            KodeBox.Text = res.Data.NextCode;
    }

    private async void AutoCode_Click(object sender, RoutedEventArgs e) => await GenerateNextCodeAsync();

    private void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (TryBuildRequest(out var req))
        {
            ResultRequest = req;
            Hide();
        }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!TryBuildRequest(out var req))
        {
            args.Cancel = true;
            return;
        }
        ResultRequest = req;
    }

    private bool TryBuildRequest(out UpsertSupplierRequest req)
    {
        req = new UpsertSupplierRequest();
        var kode = KodeBox.Text?.Trim() ?? string.Empty;
        var nama = NamaBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kode) || string.IsNullOrEmpty(nama))
        {
            ErrorText.Text = "Kode Pemasok dan Nama Pemasok wajib diisi.";
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }
        ErrorText.Visibility = Visibility.Collapsed;
        req = new UpsertSupplierRequest
        {
            KodePemasok = kode,
            NamaPemasok = nama,
            Alamat = AlamatBox.Text?.Trim(),
            Kota = KotaBox.Text?.Trim(),
            NoTlp = TelpBox.Text?.Trim(),
            NoHp = HpBox.Text?.Trim(),
            Email = EmailBox.Text?.Trim(),
            TglLahir = TglLahirPicker.Date?.Date,
            BatasKredit = double.IsNaN(BatasKreditBox.Value) ? 0m : (decimal)BatasKreditBox.Value,
            Aktif = AktifSwitch.IsOn ? 1 : 0
        };
        return true;
    }
}

