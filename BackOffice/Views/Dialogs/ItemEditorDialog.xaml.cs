using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Globalization.NumberFormatting;
using Windows.Storage.Pickers;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.ViewModels.Dialogs;

namespace BackOffice.Views.Dialogs;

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
        ConfigureNumberFormatters();
    }

    private void ConfigureNumberFormatters()
    {
        var rupiahFormatter = new DecimalFormatter
        {
            IntegerDigits = 1,
            FractionDigits = 0,
            IsGrouped = true,
            NumberRounder = new IncrementNumberRounder { Increment = 1, RoundingAlgorithm = RoundingAlgorithm.RoundHalfUp }
        };

        HrgBeliBox.NumberFormatter = rupiahFormatter;
        LabaRpBox.NumberFormatter = rupiahFormatter;
        HrgJualBox.NumberFormatter = rupiahFormatter;
        HppBox.NumberFormatter = rupiahFormatter;
        KomisiBox.NumberFormatter = rupiahFormatter;
        NewUnitHargaBox.NumberFormatter = rupiahFormatter;
    }

    public Task InitializeAsync(string? editKode = null) => ViewModel.InitializeAsync(editKode);

    private void Dialog_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateResponsiveSize();
        if (XamlRoot is not null)
        {
            XamlRoot.Changed -= XamlRoot_Changed;
            XamlRoot.Changed += XamlRoot_Changed;
        }
    }

    private void Dialog_Opened(ContentDialog sender, ContentDialogOpenedEventArgs args)
    {
        UpdateResponsiveSize();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (ViewModel.IsNew) Barcode2Box.Focus(FocusState.Programmatic);
            else NamaBarangBox.Focus(FocusState.Programmatic);
        });
    }

    private void XamlRoot_Changed(XamlRoot sender, XamlRootChangedEventArgs args) => UpdateResponsiveSize();

    private void UpdateResponsiveSize()
    {
        if (XamlRoot is null) return;
        double w = Math.Clamp(XamlRoot.Size.Width - 48, 800, 1140);
        double bodyMaxH = Math.Max(320, XamlRoot.Size.Height - 165);
        RootGrid.Width = w;
        BodyGrid.MaxHeight = bodyMaxH;
        BodyGrid.Height = bodyMaxH;
    }

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            args.Handled = true;
            if (await ViewModel.SaveAsync())
                Hide();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.SaveAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void SaveAndNewAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        try
        {
            args.Handled = true;
            if (await ViewModel.SaveAsync())
            {
                await ViewModel.ResetAndGenerateNextAsync();
                Barcode2Box.Focus(FocusState.Programmatic);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.SaveAndNewAccelerator_Invoked failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (await ViewModel.SaveAsync())
                Hide();
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.Save_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void SaveAndNew_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (await ViewModel.SaveAsync())
            {
                await ViewModel.ResetAndGenerateNextAsync();
                Barcode2Box.Focus(FocusState.Programmatic);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.SaveAndNew_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Hide();

    private void PromoButton_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ViewModel.KodeBarang))
            OpenPromoRequested?.Invoke(ViewModel.KodeBarang.Trim());
    }

    private async void GeneratePlu_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.GenerateNextPluAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.GeneratePlu_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void PickImage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickOpenFileAsync(".jpg", ".jpeg", ".png", ".webp", ".bmp");
            if (!string.IsNullOrEmpty(path))
                ViewModel.SetPendingImage(path);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.PickImage_Click failed");
        }
    }

    private void RemoveImage_Click(object sender, RoutedEventArgs e) =>
        ViewModel.ClearImage();

    private async void AddUnit_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.AddUnitAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.AddUnit_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void RemoveUnit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if ((sender as FrameworkElement)?.Tag is UnitConversionRow row)
                await ViewModel.RemoveUnitAsync(row);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.RemoveUnit_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void SearchBundle_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.SearchBundleCandidatesAsync(); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.SearchBundle_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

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
        try
        {
            var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Divisi Baru", "Kode Divisi", "Nama Divisi",
                (k, n) => _apiClient.PostAsync("/api/master/divisions", new { kodeDivisi = k, namaDivisi = n }));
            if (created is not null)
                await ViewModel.LoadReferencesAsync(selectDivisi: created, forceRefresh: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.QuickAddDivisi_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickAddKelompok_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var divKode = ViewModel.SelectedDivisi?.Kode ?? "";
            var created = await PromptQuickRefAsync(sender as FrameworkElement, $"Tambah Kelompok (Divisi {divKode})", "Kode Kelompok", "Nama Kelompok",
                (k, n) => _apiClient.PostAsync("/api/master/groups", new { kodeKelompok = k, namaKelompok = n, kodeDivisi = divKode }));
            if (created is not null)
                await ViewModel.LoadReferencesAsync(selectKelompok: created, forceRefresh: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.QuickAddKelompok_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickAddSatuan_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Satuan Baru", "Kode Satuan (mis. DUS)", "Nama Satuan",
                (k, n) => _apiClient.PostAsync("/api/master/units", new { kodeSatuan = k, namaSatuan = n }));
            if (created is not null)
                await ViewModel.LoadReferencesAsync(selectSatuan: created, forceRefresh: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.QuickAddSatuan_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickAddRak_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Rak Baru", "Kode Rak (mis. 004)", "Nama Rak",
                (k, n) => _apiClient.PostAsync("/api/master/racks", new { kodeRak = k, namaRak = n }));
            if (created is not null)
                await ViewModel.LoadReferencesAsync(selectRak: created, forceRefresh: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.QuickAddRak_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void QuickAddPemasok_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var created = await PromptQuickRefAsync(sender as FrameworkElement, "Tambah Pemasok Baru", "Kode Pemasok", "Nama Pemasok",
                (k, n) => _apiClient.PostAsync("/api/master/suppliers", new { kodePemasok = k, namaPemasok = n }));
            if (created is not null)
                await ViewModel.LoadReferencesAsync(selectPemasok: created, forceRefresh: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ItemEditorDialog.QuickAddPemasok_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task<string?> PromptQuickRefAsync(FrameworkElement? anchor, string title, string codeLabel, string nameLabel, Func<string, string, Task<ApiResponse<object>>> saveFunc)
    {
        var kodeBox = new TextBox { Header = codeLabel, PlaceholderText = "Wajib diisi" };
        var namaBox = new TextBox { Header = nameLabel, PlaceholderText = "Opsional" };
        var errText = new TextBlock
        {
            FontSize = 11,
            Foreground = ThemeBrushHelper.ResolveBrush("StatusDangerFgBrush", ThemeBrushHelper.GetEffectiveTheme(this)),
            Visibility = Visibility.Collapsed
        };
        var panel = new StackPanel { Spacing = 8, MinWidth = 280 };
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
            Width = 290,
            Children =
            {
                new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 14 },
                panel,
                saveBtn
            }
        };

        popup.Closed += (_, _) => tcs.TrySetResult(null);
        popup.ShowAt(anchor ?? this);
        return await tcs.Task;
    }
}
