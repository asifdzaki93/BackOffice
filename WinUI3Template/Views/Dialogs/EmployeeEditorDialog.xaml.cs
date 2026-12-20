using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Storage.Pickers;
using WinUI3Template.Helpers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class EmployeeEditorDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    public UpsertEmployeeRequest? ResultRequest { get; private set; }
    public string? PendingPhotoPath { get; private set; }
    public bool RemovePhotoRequested { get; private set; }

    public EmployeeEditorDialog(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        InitializeComponent();
    }

    public async Task InitializeAsync(EmployeeListItemDto? existing = null)
    {
        if (existing is not null)
        {
            TitleText.Text = $"Edit Karyawan — {existing.KodeKaryawan}";
            KodeBox.Text = existing.KodeKaryawan;
            KodeBox.IsReadOnly = true;
            AutoCodeBtn.Visibility = Visibility.Collapsed;
            NamaBox.Text = existing.NamaKaryawan;
            AlamatBox.Text = existing.Alamat;
            KotaBox.Text = existing.Kota;
            JabatanBox.Text = string.IsNullOrWhiteSpace(existing.Jabatan) ? "Kasir" : existing.Jabatan;
            TelpBox.Text = existing.NoTlp;
            HpBox.Text = existing.NoHp;
            EmailBox.Text = existing.Email;
            if (existing.TglLahir.HasValue) TglLahirPicker.Date = new DateTimeOffset(existing.TglLahir.Value.Date);
            KomisiAktifChk.IsChecked = existing.Komisi > 0m || !string.IsNullOrWhiteSpace(existing.JnsKomisi);
            JnsKomisiCombo.SelectedIndex = string.Equals(existing.JnsKomisi, "Per Item Barang", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            KomisiBox.Value = (double)existing.Komisi;
            AktifSwitch.IsOn = existing.Aktif == 1;
            if (existing.HasGambar)
            {
                PhotoImage.Source = SafeImageHelper.FromUrlOrPath($"{_apiClient.GetEmployeeImageUrl(existing.KodeKaryawan)}?t={DateTime.Now.Ticks}");
                NoImageHint.Visibility = PhotoImage.Source is null ? Visibility.Visible : Visibility.Collapsed;
            }
        }
        else
        {
            TitleText.Text = "Tambah Karyawan Baru";
            KodeBox.IsReadOnly = false;
            AutoCodeBtn.Visibility = Visibility.Visible;
            await GenerateNextCodeAsync();
        }
    }

    private async Task GenerateNextCodeAsync()
    {
        var res = await _apiClient.GetNextEmployeeCodeAsync();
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
        PhotoImage.Source = SafeImageHelper.FromUrlOrPath(file.Path);
        NoImageHint.Visibility = Visibility.Collapsed;
    }

    private void ClearPhoto_Click(object sender, RoutedEventArgs e)
    {
        PendingPhotoPath = null;
        RemovePhotoRequested = true;
        PhotoImage.Source = null;
        NoImageHint.Visibility = Visibility.Visible;
    }

    private void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (TryBuildRequest(out var req)) { ResultRequest = req; Hide(); }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (!TryBuildRequest(out var req)) { args.Cancel = true; return; }
        ResultRequest = req;
    }

    private bool TryBuildRequest(out UpsertEmployeeRequest req)
    {
        req = new UpsertEmployeeRequest();
        var kode = KodeBox.Text?.Trim() ?? string.Empty;
        var nama = NamaBox.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(kode) || string.IsNullOrEmpty(nama))
        {
            ErrorText.Text = "Kode dan Nama Karyawan wajib diisi.";
            ErrorText.Visibility = Visibility.Visible;
            return false;
        }
        ErrorText.Visibility = Visibility.Collapsed;
        req = new UpsertEmployeeRequest
        {
            KodeKaryawan = kode,
            NamaKaryawan = nama,
            Alamat = AlamatBox.Text?.Trim(),
            Kota = KotaBox.Text?.Trim(),
            Jabatan = JabatanBox.Text?.Trim(),
            NoTlp = TelpBox.Text?.Trim(),
            NoHp = HpBox.Text?.Trim(),
            Email = EmailBox.Text?.Trim(),
            TglLahir = TglLahirPicker.Date?.Date,
            JnsKomisi = KomisiAktifChk.IsChecked == true ? (JnsKomisiCombo.SelectedItem as ComboBoxItem)?.Content?.ToString() : null,
            Komisi = KomisiAktifChk.IsChecked == true && !double.IsNaN(KomisiBox.Value) ? (decimal)KomisiBox.Value : 0m,
            Aktif = AktifSwitch.IsOn ? 1 : 0
        };
        return true;
    }
}
