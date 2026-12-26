using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class CustomerEditorDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    private int? _initialPoin;
    private bool _isEditing;
    public UpsertCustomerRequest? ResultRequest { get; private set; }
    public string? PendingPhotoPath { get; private set; }
    public bool RemovePhotoRequested { get; private set; }

    public CustomerEditorDialog(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        InitializeComponent();
        TglDaftarPicker.Date = DateTimeOffset.Now;
        ExpiredPicker.Date = DateTimeOffset.Now.AddYears(1);
    }

    public async Task InitializeAsync(CustomerListItemDto? existing = null)
    {
        if (existing is not null)
        {
            _isEditing = true;
            _initialPoin = existing.Poin;
            TitleText.Text = $"Edit Pelanggan — {existing.KodePelanggan}";
            KodeBox.Text = existing.KodePelanggan;
            KodeBox.IsReadOnly = true;
            AutoCodeBtn.Visibility = Visibility.Collapsed;
            BarcodeBox.Text = existing.KodePelanggan2;
            NamaBox.Text = existing.NamaPelanggan;
            AlamatBox.Text = existing.Alamat;
            KotaBox.Text = existing.Kota;
            TelpBox.Text = existing.NoTlp;
            HpBox.Text = existing.NoHp;
            EmailBox.Text = existing.Email;
            PoinBox.Value = existing.Poin;
            BatasKreditBox.Value = (double)existing.BatasKredit;
            AktifSwitch.IsOn = existing.Aktif == 1;
            AktifDiskonChk.IsChecked = existing.StDiskon == 1;
            AktifPoinChk.IsChecked = existing.StPoin == 1;

            if (existing.TglDaftar.HasValue) TglDaftarPicker.Date = new DateTimeOffset(existing.TglDaftar.Value.Date);
            if (existing.Expired.HasValue) ExpiredPicker.Date = new DateTimeOffset(existing.Expired.Value.Date);
            if (existing.TglLahir.HasValue) TglLahirPicker.Date = new DateTimeOffset(existing.TglLahir.Value.Date);

            for (int i = 0; i < LevelCombo.Items.Count; i++)
            {
                if (LevelCombo.Items[i] is ComboBoxItem ci && string.Equals(ci.Content?.ToString(), existing.Plevel, StringComparison.OrdinalIgnoreCase))
                { LevelCombo.SelectedIndex = i; break; }
            }

            if (existing.HasGambar)
            {
                MemberPhotoImage.Source = SafeImageHelper.FromUrlOrPath($"{_apiClient.GetCustomerImageUrl(existing.KodePelanggan)}?t={DateTime.Now.Ticks}");
                NoImageHint.Visibility = MemberPhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        else
        {
            TitleText.Text = "Tambah Pelanggan Baru";
            KodeBox.IsReadOnly = false;
            AutoCodeBtn.Visibility = Visibility.Visible;
            await GenerateNextCodeAsync();
        }
    }

    private async Task GenerateNextCodeAsync()
    {
        var res = await _apiClient.GetNextCustomerCodeAsync();
        if (res.Success && !string.IsNullOrWhiteSpace(res.Data?.NextCode))
            KodeBox.Text = res.Data.NextCode;
    }

    private async void AutoCode_Click(object sender, RoutedEventArgs e) => await GenerateNextCodeAsync();

    private async void PickPhoto_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");
        var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);
        var file = await picker.PickSingleFileAsync();
        if (file is null) return;

        PendingPhotoPath = file.Path;
        RemovePhotoRequested = false;
        MemberPhotoImage.Source = SafeImageHelper.FromUrlOrPath(file.Path);
        NoImageHint.Visibility = Visibility.Collapsed;
    }

    private void ClearPhoto_Click(object sender, RoutedEventArgs e)
    {
        PendingPhotoPath = null;
        RemovePhotoRequested = true;
        MemberPhotoImage.Source = null;
        NoImageHint.Visibility = Visibility.Visible;
    }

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

    private bool TryBuildRequest(out UpsertCustomerRequest req)
    {
        req = new UpsertCustomerRequest();
        var kode = KodeBox.Text?.Trim() ?? string.Empty;
        var nama = NamaBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kode) || string.IsNullOrEmpty(nama))
        {
            ErrorText.Text = "Kode Pelanggan dan Nama Pelanggan wajib diisi.";
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }
        ErrorText.Visibility = Visibility.Collapsed;
        req = new UpsertCustomerRequest
        {
            KodePelanggan = kode,
            KodePelanggan2 = BarcodeBox.Text?.Trim(),
            NamaPelanggan = nama,
            Alamat = AlamatBox.Text?.Trim(),
            Kota = KotaBox.Text?.Trim(),
            NoTlp = TelpBox.Text?.Trim(),
            NoHp = HpBox.Text?.Trim(),
            Email = EmailBox.Text?.Trim(),
            Plevel = (LevelCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Level 1",
            Poin = _isEditing && (double.IsNaN(PoinBox.Value) || (int)PoinBox.Value == _initialPoin)
                ? null
                : (double.IsNaN(PoinBox.Value) ? 0 : (int)PoinBox.Value),
            BatasKredit = double.IsNaN(BatasKreditBox.Value) ? 0m : (decimal)BatasKreditBox.Value,
            TglDaftar = TglDaftarPicker.Date?.Date ?? DateTime.Today,
            Expired = ExpiredPicker.Date?.Date ?? DateTime.Today.AddYears(1),
            TglLahir = TglLahirPicker.Date?.Date,
            StDiskon = AktifDiskonChk.IsChecked == true ? 1 : 0,
            StPoin = AktifPoinChk.IsChecked == true ? 1 : 0,
            Aktif = AktifSwitch.IsOn ? 1 : 0
        };
        return true;
    }
}

