using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;
using WinUI3Template.ViewModels.Dialogs;

namespace WinUI3Template.Views.Dialogs;

public sealed partial class ItemEditorDialog : ContentDialog
{
    public ItemEditorViewModel ViewModel { get; }
    private readonly IKasirApiClient _apiClient;
    public Action<string>? OpenPromoRequested { get; set; }

    public ItemEditorDialog()
    {
        _apiClient = Ioc.Default.GetRequiredService<IKasirApiClient>();
        ViewModel = new ItemEditorViewModel(_apiClient);
        InitializeComponent();
    }

    public Task InitializeAsync(string? editKode = null) => ViewModel.InitializeAsync(editKode);

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (await ViewModel.SaveAsync())
            Hide();
    }

    private async void SaveAndNew_Click(object sender, RoutedEventArgs e)
    {
        if (await ViewModel.SaveAsync())
            await ViewModel.ResetAndGenerateNextAsync();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Hide();

    private void PromoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.KodeBarang))
            OpenPromoRequested?.Invoke(ViewModel.KodeBarang.Trim());
    }

    private async void GeneratePlu_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.GenerateNextPluAsync();

    private async void PickImage_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".jpg");
        picker.FileTypeFilter.Add(".jpeg");
        picker.FileTypeFilter.Add(".png");
        picker.FileTypeFilter.Add(".webp");
        picker.FileTypeFilter.Add(".bmp");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, App.MainWindow.WindowHandle);
        var file = await picker.PickSingleFileAsync();
        if (file is not null)
            ViewModel.SetPendingImage(file.Path);
    }

    private void RemoveImage_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ClearImage();

    private async void AddUnit_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.AddUnitAsync();

    private async void RemoveUnit_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is UnitConversionRow row)
            await ViewModel.RemoveUnitAsync(row);
    }

    private async void SearchBundle_Click(object sender, RoutedEventArgs e) =>
        await ViewModel.SearchBundleCandidatesAsync();

    private void AddBundleComponent_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedBundleCandidate is not null)
            ViewModel.AddBundleComponent(ViewModel.SelectedBundleCandidate);
        else if (ViewModel.BundleSearchResults.Count > 0)
            ViewModel.AddBundleComponent(ViewModel.BundleSearchResults[0]);
    }

    private void BundleCandidate_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ItemDto item)
            ViewModel.SelectedBundleCandidate = item;
    }

    private void RemoveBundle_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is BundleComponentRow row)
            ViewModel.RemoveBundleComponent(row);
    }

    private async void QuickAddDivisi_Click(object sender, RoutedEventArgs e)
    {
        var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Divisi Baru", "Kode Divisi", "Nama Divisi",
            (k, n) => _apiClient.PostAsync("/api/master/divisions", new { kodeDivisi = k, namaDivisi = n }));
        if (created is not null)
            await ViewModel.LoadReferencesAsync(selectDivisi: created);
    }

    private async void QuickAddKelompok_Click(object sender, RoutedEventArgs e)
    {
        var divKode = ViewModel.SelectedDivisi?.Kode ?? "";
        var created = await PromptQuickRefAsync(sender as FrameworkElement, $"Tambah Kelompok (Divisi {divKode})", "Kode Kelompok", "Nama Kelompok",
            (k, n) => _apiClient.PostAsync("/api/master/groups", new { kodeKelompok = k, namaKelompok = n, kodeDivisi = divKode }));
        if (created is not null)
            await ViewModel.LoadReferencesAsync(selectKelompok: created);
    }

    private async void QuickAddSatuan_Click(object sender, RoutedEventArgs e)
    {
        var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Satuan Baru", "Kode Satuan (mis. DUS)", "Nama Satuan",
            (k, n) => _apiClient.PostAsync("/api/master/units", new { kodeSatuan = k, namaSatuan = n }));
        if (created is not null)
            await ViewModel.LoadReferencesAsync(selectSatuan: created);
    }

    private async void QuickAddRak_Click(object sender, RoutedEventArgs e)
    {
        var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Rak Baru", "Kode Rak (mis. 004)", "Nama Rak",
            (k, n) => _apiClient.PostAsync("/api/master/racks", new { kodeRak = k, namaRak = n }));
        if (created is not null)
            await ViewModel.LoadReferencesAsync(selectRak: created);
    }

    private async void QuickAddPemasok_Click(object sender, RoutedEventArgs e)
    {
        var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Pemasok Baru", "Kode Pemasok", "Nama Pemasok",
            (k, n) => _apiClient.PostAsync("/api/master/suppliers", new { kodePemasok = k, namaPemasok = n }));
        if (created is not null)
            await ViewModel.LoadReferencesAsync(selectPemasok: created);
    }

    private async Task<string?> PromptQuickRefAsync(FrameworkElement? anchor, string title, string codeLabel, string nameLabel, Func<string, string, Task<ApiResponse<object>>> saveFunc)
    {
        var kodeBox = new TextBox { Header = codeLabel, PlaceholderText = "Wajib diisi" };
        var namaBox = new TextBox { Header = nameLabel, PlaceholderText = "Opsional" };
        var errText = new TextBlock
        {
            FontSize = 11,
            Foreground = WinUI3Template.Helpers.ThemeBrushHelper.ResolveBrush("StatusDangerFgBrush", WinUI3Template.Helpers.ThemeBrushHelper.GetEffectiveTheme(this)),
            Visibility = Visibility.Collapsed
        };
        var panel = new StackPanel { Spacing = 8, MinWidth = 290 };
        panel.Children.Add(kodeBox);
        panel.Children.Add(namaBox);
        panel.Children.Add(errText);

        var tcs = new TaskCompletionSource<string?>();
        var popup = new Flyout();
        var saveBtn = new Button
        {
            Content = "Simpan",
            HorizontalAlignment = HorizontalAlignment.Right,
            Style = (Style)Microsoft.UI.Xaml.Application.Current.Resources["AccentButtonStyle"]
        };
        saveBtn.Click += async (_, _) =>
        {
            var k = kodeBox.Text.Trim();
            var n = string.IsNullOrWhiteSpace(namaBox.Text) ? k : namaBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(k))
            {
                errText.Text = "Kode wajib diisi.";
                errText.Visibility = Visibility.Visible;
                return;
            }
            saveBtn.IsEnabled = false;
            var res = await saveFunc(k, n);
            saveBtn.IsEnabled = true;
            if (!res.Success)
            {
                errText.Text = res.Error ?? "Gagal menyimpan referensi.";
                errText.Visibility = Visibility.Visible;
                return;
            }
            tcs.TrySetResult(k);
            popup.Hide();
        };

        popup.Content = new StackPanel
        {
            Spacing = 10,
            Width = 300,
            Children =
            {
                new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 14 },
                panel,
                saveBtn
            }
        };

        // WinUI 3 hanya mengizinkan 1 ContentDialog terbuka per XamlRoot,
        // gunakan Flyout ringan agar form barang utama tidak tertutup.
        popup.Closed += (_, _) => tcs.TrySetResult(null);
        popup.ShowAt(anchor ?? this);
        return await tcs.Task;
    }
}
