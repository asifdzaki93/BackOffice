using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace BackOffice.Contracts.Services;

public enum PdfPrintProfile
{
    DocumentA4,
    ThermalReceipt,
    BarcodeLabel
}

public sealed partial class PdfViewerTabItem : ObservableObject
{
    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string? DedupeKey { get; }

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _fileName = "dokumen.pdf";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileSizeText))]
    private byte[] _pdfBytes = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(BadgeText))]
    private PdfPrintProfile _printProfile;

    public int SavedPageNumber { get; set; } = 1;
    public int SavedZoomPercent { get; set; } = 100;
    public int SavedRotationDegrees { get; set; }

    public string BadgeText => PrintProfile switch
    {
        PdfPrintProfile.ThermalReceipt => "80mm",
        PdfPrintProfile.BarcodeLabel => "Label",
        _ => "A4"
    };

    public string FileSizeText => FormatFileSize(PdfBytes.Length);

    public PdfViewerTabItem(
        byte[] pdfBytes,
        string title,
        string fileName,
        PdfPrintProfile printProfile = PdfPrintProfile.DocumentA4,
        string? dedupeKey = null)
    {
        _pdfBytes = pdfBytes;
        _title = string.IsNullOrWhiteSpace(title) ? "Dokumen PDF" : title.Trim();
        _fileName = string.IsNullOrWhiteSpace(fileName) ? "dokumen.pdf" : fileName.Trim();
        _printProfile = printProfile;
        DedupeKey = string.IsNullOrWhiteSpace(dedupeKey) ? null : dedupeKey.Trim();
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024.0) return $"{kb:0.#} KB";
        return $"{kb / 1024.0:0.##} MB";
    }
}

public interface IPdfViewerService : INotifyPropertyChanged
{
    ObservableCollection<PdfViewerTabItem> Tabs { get; }
    PdfViewerTabItem? ActiveTab { get; set; }
    bool IsMinimized { get; }
    bool IsOverlayOpen { get; }
    bool IsPillVisible { get; }
    string MinimizedPillText { get; }

    event EventHandler? StateChanged;

    PdfViewerTabItem? OpenPdfBytes(
        byte[] pdfBytes,
        string title,
        string fileName,
        PdfPrintProfile profile = PdfPrintProfile.DocumentA4,
        string? dedupeKey = null);

    Task<PdfViewerTabItem?> OpenPdfFileAsync(
        string filePath,
        string? title = null,
        PdfPrintProfile profile = PdfPrintProfile.DocumentA4,
        string? dedupeKey = null);

    void Minimize();
    void Restore();
    void CloseTab(PdfViewerTabItem? tab);
    void CloseAll();
    void SelectNextTab();
}
