using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using BackOffice.Contracts.Services;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using BackOffice.ViewModels.Pages;
using global::Windows.System;

namespace BackOffice.Views.Pages;

public sealed partial class PdfReportsPage : Page
{
    public PdfReportsPageViewModel ViewModel { get; }

    public PdfReportsPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<PdfReportsPageViewModel>();
        DataContext = ViewModel;
        InitializeComponent();

        ViewModel.PdfBytesChanged += OnPdfBytesChanged;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ViewModel.PdfBytesChanged -= OnPdfBytesChanged;
            ViewModel.PdfBytesChanged += OnPdfBytesChanged;

            var printers = PrinterPrintHelper.GetInstalledPrinters();
            TargetPrinterCombo.ItemsSource = printers;
            var cfg = new Simpos.Printing.SimposPrintService().Config;
            if (!string.IsNullOrWhiteSpace(cfg.Document.Name))
                TargetPrinterCombo.SelectedItem = printers.FirstOrDefault(p => p.Equals(cfg.Document.Name, StringComparison.OrdinalIgnoreCase));

            await ViewModel.EnsureFiltersLoadedAsync();
            var hasIncomingRequest = ViewModel.ConsumeAndApplyPendingNavigationRequest();
            if (hasIncomingRequest || !ViewModel.HasPdf)
                await ViewModel.GeneratePdfCommand.ExecuteAsync(null);
            else if (ViewModel.CurrentPdfBytes is { Length: > 0 })
                await PdfCanvas.LoadPdfAsync(ViewModel.CurrentPdfBytes, ViewModel.CurrentFileName, PdfPrintProfile.DocumentA4);
        }
        catch (Exception ex)
        {
            ViewModel.ErrorMessage = ex.Message;
        }
    }

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PdfBytesChanged -= OnPdfBytesChanged;
        ViewModel.CancelPendingOperations();
        PdfCanvas.DisposeResources();
    }

    private async void OnPdfBytesChanged(object? sender, byte[]? bytes)
    {
        try
        {
            await PdfCanvas.LoadPdfAsync(bytes, ViewModel.CurrentFileName, PdfPrintProfile.DocumentA4);
            ViewModel.SetPageCount(PdfCanvas.PageCount);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.OnPdfBytesChanged failed");
            ViewModel.ErrorMessage = ex.Message;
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
            int copies = (int)Math.Clamp(double.IsNaN(CopiesBox.Value) ? 1 : Math.Round(CopiesBox.Value), 1, 20);
            ViewModel.StatusMessage = copies > 1
                ? $"Mengirim {copies} rangkap laporan ke printer..."
                : "Mengirim laporan ke printer...";

            string docTitle = Path.GetFileNameWithoutExtension(ViewModel.CurrentFileName);
            for (int c = 0; c < copies; c++)
            {
                var (sent, err) = await PrinterPrintHelper.PrintPdfBytesSilentAsync(bytes, docTitle, selectedPrinter);
                if (!sent)
                {
                    ViewModel.StatusMessage = null;
                    ViewModel.ErrorMessage = err ?? "Gagal mencetak laporan PDF.";
                    return;
                }
            }

            string targetLabel = string.IsNullOrWhiteSpace(selectedPrinter) ? "default" : selectedPrinter;
            ViewModel.StatusMessage = copies > 1
                ? $"Berhasil mencetak {copies} rangkap ke printer {targetLabel}."
                : $"Laporan berhasil dikirim ke printer {targetLabel}.";
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfReportsPage.PrintPdf_Click failed");
            ViewModel.ErrorMessage = ex.Message;
        }
    }
}
