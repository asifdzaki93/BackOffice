using System.Diagnostics;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Data.Pdf;
using Windows.Storage.Pickers;
using Windows.Storage.Streams;
using Windows.System;
using BackOffice.Helpers;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Pages;

public sealed partial class PdfReportsPage : Page
{
    private PdfDocument? _pdfDoc;
    private InMemoryRandomAccessStream? _pdfStream;
    private CancellationTokenSource? _renderCts;

    public PdfReportsPageViewModel ViewModel { get; }

    public PdfReportsPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PdfReportsPageViewModel>();
        InitializeComponent();

        ViewModel.PdfBytesChanged += OnPdfBytesChanged;
        ViewModel.ViewerStateChanged += OnViewerStateChanged;
        ViewModel.FitWidthRequested += OnFitWidthRequested;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var printers = PrinterPrintHelper.GetInstalledPrinters();
            TargetPrinterCombo.ItemsSource = printers;
            var cfg = new Simpos.Printing.SimposPrintService().Config;
            if (!string.IsNullOrWhiteSpace(cfg.Document.Name))
                TargetPrinterCombo.SelectedItem = printers.FirstOrDefault(p => p.Equals(cfg.Document.Name, StringComparison.OrdinalIgnoreCase));

            await ViewModel.EnsureFiltersLoadedAsync();
            var hasIncomingRequest = ViewModel.ConsumeAndApplyPendingNavigationRequest();
            if (hasIncomingRequest || !ViewModel.HasPdf)
                await ViewModel.GeneratePdfCommand.ExecuteAsync(null);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PdfBytesChanged -= OnPdfBytesChanged;
        ViewModel.ViewerStateChanged -= OnViewerStateChanged;
        ViewModel.FitWidthRequested -= OnFitWidthRequested;
        ViewModel.CancelPendingOperations();
        _renderCts?.Cancel();
        _renderCts?.Dispose();
        _renderCts = null;
        DisposePdfResources();
    }

    private void DisposePdfResources()
    {
        _pdfDoc = null;
        _pdfStream?.Dispose();
        _pdfStream = null;
        PdfPageImage.Source = null;
    }

    private async void OnPdfBytesChanged(object? sender, byte[]? bytes)
    {
        try
        {
            DisposePdfResources();
            if (bytes is null || bytes.Length == 0)
            {
                ViewModel.SetPageCount(0);
                return;
            }

            try
            {
                var stream = new InMemoryRandomAccessStream();
                using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
                {
                    writer.WriteBytes(bytes);
                    await writer.StoreAsync();
                    await writer.FlushAsync();
                    writer.DetachStream();
                }
                stream.Seek(0);

                _pdfStream = stream;
                _pdfDoc = await PdfDocument.LoadFromStreamAsync(stream);
                ViewModel.SetPageCount((int)_pdfDoc.PageCount);

                await RenderCurrentPageAsync();
                PdfScrollViewer.ChangeView(0, 0, null, disableAnimation: true);
            }
            catch (Exception ex)
            {
                ViewModel.ErrorMessage = $"Gagal merender pratinjau PDF: {ex.Message}";
                DisposePdfResources();
                ViewModel.SetPageCount(0);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.OnPdfBytesChanged failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void OnViewerStateChanged(object? sender, EventArgs e)
    {
        try
        {
            await RenderCurrentPageAsync();
            PdfScrollViewer.ChangeView(null, 0, null, disableAnimation: true);
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.OnViewerStateChanged failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void OnFitWidthRequested(object? sender, EventArgs e)
    {
        try
        {
            if (_pdfDoc is null || _pdfDoc.PageCount == 0) return;
            double available = Math.Max(320, PdfScrollViewer.ViewportWidth - 48);
            using var page = _pdfDoc.GetPage((uint)Math.Clamp(ViewModel.CurrentPageNumber - 1, 0, (int)_pdfDoc.PageCount - 1));
            if (page.Size.Width > 0)
            {
                int pct = (int)Math.Clamp(Math.Round(available / (page.Size.Width * 1.3333) * 100.0), 50, 250);
                ViewModel.ZoomPercent = pct;
                await RenderCurrentPageAsync();
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.OnFitWidthRequested failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async Task RenderCurrentPageAsync()
    {
        if (_pdfDoc is null || _pdfDoc.PageCount == 0) return;

        _renderCts?.Cancel();
        _renderCts?.Dispose();
        var cts = new CancellationTokenSource();
        _renderCts = cts;
        var ct = cts.Token;

        try
        {
            uint idx = (uint)Math.Clamp(ViewModel.CurrentPageNumber - 1, 0, (int)_pdfDoc.PageCount - 1);
            using var page = _pdfDoc.GetPage(idx);

            double scale = ViewModel.ZoomPercent / 100.0;
            // Base A4 display width at 100% (~96 DPI vs 72 pt PDF unit = 1.333x)
            double displayWidth = Math.Round(page.Size.Width * 1.3333 * scale);
            double displayHeight = Math.Round(page.Size.Height * 1.3333 * scale);

            // Rasterize at sharper resolution (1.5x supersampling capped for RAM safety)
            uint renderWidth = (uint)Math.Clamp(Math.Round(displayWidth * 1.5), 400, 2600);
            var options = new PdfPageRenderOptions { DestinationWidth = renderWidth };

            using var pageStream = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(pageStream, options);
            if (ct.IsCancellationRequested) return;

            pageStream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(pageStream);
            if (ct.IsCancellationRequested) return;

            PdfPageImage.Width = displayWidth;
            PdfPageImage.Height = displayHeight;
            PdfPageImage.Source = bitmap;
        }
        catch (OperationCanceledException)
        {
            // Render halaman lama dibatalkan karena navigasi/zoom berubah.
        }
        catch (Exception ex)
        {
            if (!ct.IsCancellationRequested)
                ViewModel.ErrorMessage = $"Gagal merender halaman PDF: {ex.Message}";
        }
    }

    private async void Retry_Click(object sender, RoutedEventArgs e) 
    {
        try { await ViewModel.GeneratePdfCommand.ExecuteAsync(null); }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.Retry_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private async void Search_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        try
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                await ViewModel.GeneratePdfCommand.ExecuteAsync(null);
            }
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.Search_KeyDown failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void PageBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            if (int.TryParse(PageBox.Text?.Trim(), out var target))
                ViewModel.JumpToPage(target);
            else
                PageBox.Text = ViewModel.PageInputText;
        }
    }

    private async void SavePdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var bytes = ViewModel.CurrentPdfBytes;
            if (bytes is null || bytes.Length == 0) return;

            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickSaveFileAsync(Path.GetFileNameWithoutExtension(ViewModel.CurrentFileName), "Dokumen PDF", ".pdf");
            if (!string.IsNullOrEmpty(path))
            {
                await File.WriteAllBytesAsync(path, bytes);
                ViewModel.StatusMessage = $"Berhasil menyimpan {Path.GetFileName(path)}.";
            }
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = $"Gagal menyimpan PDF: {ex.Message}";
        }
    }

    private async void PrintPdf_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var bytes = ViewModel.CurrentPdfBytes;
            if (bytes is null || bytes.Length == 0) return;

            var selectedPrinter = TargetPrinterCombo.SelectedItem as string;
            ViewModel.StatusMessage = "Mengirim dokumen ke printer...";
            var (sent, err) = await PrinterPrintHelper.PrintPdfBytesSilentAsync(
                bytes,
                Path.GetFileNameWithoutExtension(ViewModel.CurrentFileName),
                selectedPrinter);

            if (sent)
                ViewModel.StatusMessage = $"Dokumen berhasil dikirim ke printer {(string.IsNullOrWhiteSpace(selectedPrinter) ? "default" : selectedPrinter)}.";
            else
                ViewModel.ErrorMessage = err ?? "Gagal mencetak dokumen PDF.";
    
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.PrintPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}

