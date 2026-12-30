using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.ViewModels.Pages;
using BackOffice.Views.Dialogs;
using global::Windows.Data.Pdf;
using global::Windows.Storage;
using global::Windows.Storage.Pickers;
using global::Windows.Storage.Streams;

namespace BackOffice.Views.Pages;

public sealed partial class ConsignmentEntryPage : Page
{
    public ConsignmentEntryPageViewModel ViewModel { get; }

    public ConsignmentEntryPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<ConsignmentEntryPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await ViewModel.EnsureLookupsLoadedAsync();
            await ViewModel.ApplyPendingNavigationIfAnyAsync();
            ModeCombo.SelectedIndex = ViewModel.IsReturnMode ? 1 : 0;
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ConsignmentEntryPage.Page_Loaded failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void ModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ViewModel is null || ModeCombo is null) return;
        ViewModel.IsReturnMode = ModeCombo.SelectedIndex == 1;
    }

    private async void ScanTextBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != global::Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await ViewModel.ScanAndAddAsync();
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private void DeleteRow_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is ConsignmentLineVm line)
            ViewModel.RemoveLine(line);
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private async void Back_Click(object sender, RoutedEventArgs e) => await NavigateBackAsync();
    private async void Clear_Click(object sender, RoutedEventArgs e) => await ConfirmClearAsync();
    private async void Save_Click(object sender, RoutedEventArgs e) => await SaveAndNotifyAsync();
    private async void SearchItem_Click(object sender, RoutedEventArgs e) => await ShowItemSearchDialogAsync();

    private async void SaveAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await SaveAndNotifyAsync();
    }

    private async void ClearAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ConfirmClearAsync();
    }

    private async void SearchItemAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await ShowItemSearchDialogAsync();
    }

    private async void BackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        await NavigateBackAsync();
    }

    private async Task ConfirmClearAsync()
    {
        if (!ViewModel.HasLines) { ViewModel.Clear(); return; }
        var dlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Kosongkan Form Konsinyasi?",
            Content = "Semua item di daftar saat ini akan dihapus.",
            PrimaryButtonText = "Kosongkan",
            CloseButtonText = "Batal"
        };
        if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) == ContentDialogResult.Primary)
        {
            ViewModel.Clear();
            ScanTextBox.Focus(FocusState.Programmatic);
        }
    }

    private async Task NavigateBackAsync()
    {
        if (ViewModel.HasLines)
        {
            var dlg = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = "Keluar dari Input Konsinyasi?",
                Content = "Ada barang yang belum disimpan. Keluar dan buang perubahan?",
                PrimaryButtonText = "Keluar",
                CloseButtonText = "Tetap di Sini"
            };
            if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg) != ContentDialogResult.Primary)
                return;
        }
        Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(PurchasingPageViewModel).FullName!);
    }

    private async Task ShowItemSearchDialogAsync()
    {
        var sup = ViewModel.SelectedSupplier;
        var dlg = new SearchItemDialog(
            ViewModel.ApiClient,
            prioritizePurchasePrice: true,
            consignmentOnly: true,
            supplierCode: sup?.Kode,
            supplierName: sup?.Nama);

        await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, dlg, 1040);
        if (dlg.SelectedItem is not null)
        {
            var picked = dlg.SelectedItem;
            var scan = await ViewModel.ApiClient.ScanItemAsync(picked.KodeBarang);
            ViewModel.AddOrMergeItem(scan.Success && scan.Data is not null ? scan.Data : picked, 1m);
        }
        ScanTextBox.Focus(FocusState.Programmatic);
    }

    private async Task SaveAndNotifyAsync()
    {
        if (ViewModel.IsReceiveMode)
        {
            var negCount = ViewModel.Lines.Count(l => l.IsMarginNegative);
            var zeroCost = ViewModel.Lines.Count(l => l.HrgBeli <= 0m);
            if (negCount > 0 || zeroCost > 0)
            {
                var warn = new List<string>();
                if (zeroCost > 0) warn.Add($"{zeroCost} barang memiliki Harga Titip Rp 0");
                if (negCount > 0) warn.Add($"{negCount} barang memiliki Harga Jual < Harga Titip (margin negatif)");
                var confirm = new ContentDialog
                {
                    XamlRoot = XamlRoot,
                    Title = "Konfirmasi Simpan Konsinyasi",
                    Content = $"Perhatian: {string.Join(" dan ", warn)}. Lanjutkan simpan?",
                    PrimaryButtonText = "Tetap Simpan",
                    CloseButtonText = "Periksa Lagi"
                };
                if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, confirm) != ContentDialogResult.Primary)
                    return;
            }
        }

        var (ok, notrans, _) = await ViewModel.SaveAsync();
        if (!ok) return;

        var title = ViewModel.IsReturnMode ? "Retur Konsinyasi Tersimpan" : "Penerimaan Konsinyasi Tersimpan";
        var labelTotal = ViewModel.IsReturnMode ? "Total Nilai Retur" : "Total Nilai Titipan";
        var doneDlg = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = title,
            Content = $"No. Dokumen: {notrans ?? "-"}\n{labelTotal}: {ViewModel.GrandTotalText}",
            PrimaryButtonText = "Cetak PDF",
            SecondaryButtonText = "Transaksi Baru",
            CloseButtonText = "Kembali ke Daftar"
        };
        var choice = await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, doneDlg);
        if (choice == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(notrans))
        {
            var pdfRes = await ViewModel.ApiClient.DownloadBytesAsync($"/api/purchasing/consignments/documents/{Uri.EscapeDataString(notrans)}/pdf");
            if (pdfRes.Success && pdfRes.Data is not null)
            {
                var prefix = ViewModel.IsReturnMode ? "retur_konsinyasi" : "terima_konsinyasi";
                var tabTitle = $"{(ViewModel.IsReturnMode ? "Retur Konsinyasi" : "Terima Konsinyasi")} · {notrans}";
                Ioc.Default.GetRequiredService<BackOffice.Contracts.Services.IPdfViewerService>()
                    .OpenPdfBytes(pdfRes.Data, tabTitle, $"{prefix}_{notrans}.pdf", BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4, $"konsi:{notrans}");
            }
            ViewModel.Clear();
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        else if (choice == ContentDialogResult.Secondary)
        {
            ViewModel.Clear();
            ScanTextBox.Focus(FocusState.Programmatic);
        }
        else
        {
            ViewModel.Clear();
            Ioc.Default.GetRequiredService<INavigationService>().NavigateTo(typeof(PurchasingPageViewModel).FullName!);
        }
    }

    private async void ScanInvoice_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ErrorMessage = null;
        try
        {
            var picker = new FileOpenPicker();
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".webp");
            picker.FileTypeFilter.Add(".pdf");
            var files = await picker.PickMultipleFilesAsync();
            if (files is null || files.Count == 0) return;

            ViewModel.IsBusy = true;
            ViewModel.StatusMessage = "Membaca nota titipan konsinyasi dengan AI...";
            var imagePaths = new List<string>();
            var tempFiles = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    if (file.FileType.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        var pdfDoc = await PdfDocument.LoadFromFileAsync(file);
                        uint pageCount = Math.Min(pdfDoc.PageCount, 5u);
                        for (uint i = 0; i < pageCount; i++)
                        {
                            using var page = pdfDoc.GetPage(i);
                            var outPath = Path.Combine(Path.GetTempPath(), $"konsinyasi_pdf_{Guid.NewGuid():N}_{i}.png");
                            var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(outPath)!);
                            var storageOut = await folder.CreateFileAsync(Path.GetFileName(outPath), CreationCollisionOption.ReplaceExisting);
                            using (IRandomAccessStream stream = await storageOut.OpenAsync(FileAccessMode.ReadWrite))
                            {
                                var opts = new PdfPageRenderOptions { DestinationWidth = 1800 };
                                await page.RenderToStreamAsync(stream, opts);
                                await stream.FlushAsync();
                            }
                            imagePaths.Add(outPath);
                            tempFiles.Add(outPath);
                        }
                    }
                    else
                    {
                        imagePaths.Add(file.Path);
                    }
                }

                if (imagePaths.Count == 0)
                {
                    ViewModel.ErrorMessage = "Tidak ada halaman nota yang dapat diproses.";
                    return;
                }

                var parseRes = await ViewModel.ApiClient.ParseReceiptImagesAsync(imagePaths);
                if (!parseRes.Success || parseRes.Data is null)
                {
                    ViewModel.ErrorMessage = parseRes.Error ?? "AI gagal membaca nota titipan.";
                    ViewModel.StatusMessage = null;
                    return;
                }

                ViewModel.StatusMessage = null;
                ViewModel.IsBusy = false;

                var reviewDlg = new ReceiptScanReviewDialog(parseRes.Data) { XamlRoot = XamlRoot };
                if (await Ioc.Default.GetRequiredService<IDialogService>().ShowDialogAsync(App.MainWindow, reviewDlg, 1080) != ContentDialogResult.Primary)
                    return;

                var review = reviewDlg.BuildResult();
                ViewModel.IsBusy = true;
                ViewModel.StatusMessage = "Membuat master produk konsinyasi & menerapkan nota titipan...";

                var outcome = await ReceiptApplyHelper.EnsureAndBuildLinesAsync(ViewModel.ApiClient, review, markAsConsignment: true);
                if (!outcome.Success)
                {
                    ViewModel.StatusMessage = null;
                    ViewModel.ErrorMessage = outcome.Error;
                    return;
                }

                ModeCombo.SelectedIndex = 0;
                ReceiptApplyHelper.ApplyToConsignmentViewModel(ViewModel, outcome);
            }
            finally
            {
                ViewModel.IsBusy = false;
                foreach (var tf in tempFiles)
                {
                    try { if (File.Exists(tf)) File.Delete(tf); } catch { }
                }
            }
        }
        catch (Exception ex)
        {
            ViewModel.IsBusy = false;
            ViewModel.ErrorMessage = $"Gagal memindai nota titipan: {ex.Message}";
        }
        ScanTextBox.Focus(FocusState.Programmatic);
    }
}

