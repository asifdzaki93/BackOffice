using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinUI3Template.Helpers;

/// <summary>
/// Helper native Windows untuk membaca daftar printer terinstal (winspool.drv)
/// dan membuka/mencetak file PDF tanpa dependency System.Drawing.Common.
/// </summary>
public static class PrinterPrintHelper
{
    private const uint PRINTER_ENUM_LOCAL = 0x00000002;
    private const uint PRINTER_ENUM_CONNECTIONS = 0x00000004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct PRINTER_INFO_4
    {
        public string pPrinterName;
        public string pServerName;
        public uint Attributes;
    }

    [DllImport("winspool.drv", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool EnumPrinters(
        uint flags,
        string? name,
        uint level,
        IntPtr pPrinterEnum,
        uint cbBuf,
        out uint pcbNeeded,
        out uint pcReturned);

    public static List<string> GetInstalledPrinters()
    {
        var list = new List<string>();
        try
        {
            uint flags = PRINTER_ENUM_LOCAL | PRINTER_ENUM_CONNECTIONS;
            EnumPrinters(flags, null, 4, IntPtr.Zero, 0, out uint needed, out _);
            if (needed == 0) return list;

            IntPtr buffer = Marshal.AllocHGlobal((int)needed);
            try
            {
                if (EnumPrinters(flags, null, 4, buffer, needed, out _, out uint returned))
                {
                    int structSize = Marshal.SizeOf<PRINTER_INFO_4>();
                    for (int i = 0; i < returned; i++)
                    {
                        var info = Marshal.PtrToStructure<PRINTER_INFO_4>(IntPtr.Add(buffer, i * structSize));
                        if (!string.IsNullOrWhiteSpace(info.pPrinterName))
                            list.Add(info.pPrinterName);
                    }
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        catch
        {
            // Aman fallback jika environment tidak memiliki spooler
        }

        return list.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p).ToList();
    }

    public static void OpenPdf(string pdfPath)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = pdfPath,
            UseShellExecute = true
        });
    }

    public static (bool Sent, string? Error) PrintPdfToPrinter(string pdfPath, string? printerName)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(printerName))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = pdfPath,
                    Verb = "printto",
                    Arguments = $"\"{printerName}\"",
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    UseShellExecute = true
                });
                return (true, null);
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = pdfPath,
                Verb = "print",
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = true
            });
            return (true, null);
        }
        catch (Exception ex)
        {
            // Fallback rapi: buka PDF agar user tetap bisa Ctrl+P dari viewer Windows
            try { OpenPdf(pdfPath); } catch { }
            return (false, $"Tidak dapat mengirim langsung ke printer ({ex.Message}). PDF dibuka agar Anda bisa mencetak via Ctrl+P.");
        }
    }
}

