using Simpos.Printing;
using Simpos.Printing.Discovery;
using Simpos.Printing.Models;
using Simpos.Printing.Pdf;

namespace WinUI3Template.Helpers;

/// <summary>
/// Helper cetak BackOffice yang didelegasikan ke shared library Simpos.Printing:
/// daftar printer via PRINTER_INFO_2, cetak PDF senyap native Windows.Data.Pdf + GDI32 (tanpa Verb="printto").
/// </summary>
public static class PrinterPrintHelper
{
    public static List<string> GetInstalledPrinters() =>
        WindowsPrinterCatalog.GetInstalledPrinterNames().ToList();

    public static void OpenPdf(string pdfPath) =>
        NativePdfPrintEngine.OpenPdfFile(pdfPath);

    public static (bool Sent, string? Error) PrintPdfToPrinter(string pdfPath, string? printerName)
    {
        try
        {
            if (!File.Exists(pdfPath))
                return (false, "File PDF tidak ditemukan.");
            var bytes = File.ReadAllBytes(pdfPath);
            return PrintPdfBytesSilentAsync(bytes, Path.GetFileNameWithoutExtension(pdfPath), printerName)
                .GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            try { OpenPdf(pdfPath); } catch { }
            return (false, $"Tidak dapat mencetak PDF ({ex.Message}). PDF dibuka agar Anda bisa mencetak via Ctrl+P.");
        }
    }

    public static async Task<(bool Sent, string? Error)> PrintPdfBytesSilentAsync(
        byte[] pdfBytes,
        string docTitle,
        string? printerName = null,
        DocumentPaperSize? paperSize = null,
        bool? landscape = null)
    {
        try
        {
            var svc = new SimposPrintService();
            var target = !string.IsNullOrWhiteSpace(printerName) ? printerName.Trim() : svc.Config.Document.Name;
            var res = await svc.PrintDocumentPdfAsync(pdfBytes, docTitle, paperSize, landscape, target, enqueueOnFailure: false);
            if (res.Success)
                return (true, null);
            return (false, res.Error ?? "Gagal mengirim PDF ke printer.");
        }
        catch (Exception ex)
        {
            return (false, $"Gagal mencetak PDF: {ex.Message}");
        }
    }
}
