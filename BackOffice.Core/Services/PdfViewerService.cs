using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using BackOffice.Contracts.Services;

namespace BackOffice.Services;

public sealed partial class PdfViewerService : ObservableObject, IPdfViewerService
{
    private bool _suppressCollectionNotify;

    public ObservableCollection<PdfViewerTabItem> Tabs { get; } = [];

    [ObservableProperty]
    private PdfViewerTabItem? _activeTab;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverlayOpen))]
    [NotifyPropertyChangedFor(nameof(IsPillVisible))]
    private bool _isMinimized;

    public bool IsOverlayOpen => Tabs.Count > 0 && !IsMinimized;
    public bool IsPillVisible => Tabs.Count > 0 && IsMinimized;
    public string MinimizedPillText => $"{Tabs.Count} Dokumen PDF";

    public event EventHandler? StateChanged;

    public PdfViewerService()
    {
        Tabs.CollectionChanged += (_, _) =>
        {
            if (!_suppressCollectionNotify)
                NotifyDerivedState();
        };
    }

    public PdfViewerTabItem? OpenPdfBytes(
        byte[] pdfBytes,
        string title,
        string fileName,
        PdfPrintProfile profile = PdfPrintProfile.DocumentA4,
        string? dedupeKey = null)
    {
        if (pdfBytes is null || pdfBytes.Length == 0)
            return null;

        var normalizedKey = string.IsNullOrWhiteSpace(dedupeKey) ? null : dedupeKey.Trim();
        var cleanTitle = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(fileName) : title.Trim();
        var cleanFile = string.IsNullOrWhiteSpace(fileName) ? "dokumen.pdf" : fileName.Trim();
        if (!cleanFile.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            cleanFile += ".pdf";

        if (normalizedKey is not null)
        {
            var existing = Tabs.FirstOrDefault(t =>
                t.DedupeKey is not null &&
                string.Equals(t.DedupeKey, normalizedKey, StringComparison.OrdinalIgnoreCase));

            if (existing is not null)
            {
                existing.Title = cleanTitle;
                existing.FileName = cleanFile;
                existing.PrintProfile = profile;
                // Ensure a distinct array reference when updated so viewer reloads bytes cleanly
                existing.PdfBytes = ReferenceEquals(existing.PdfBytes, pdfBytes) ? [.. pdfBytes] : pdfBytes;
                existing.SavedPageNumber = 1;
                IsMinimized = false;
                ActiveTab = existing;
                NotifyDerivedState();
                return existing;
            }
        }

        var tab = new PdfViewerTabItem(pdfBytes, cleanTitle, cleanFile, profile, normalizedKey);
        _suppressCollectionNotify = true;
        try
        {
            Tabs.Add(tab);
        }
        finally
        {
            _suppressCollectionNotify = false;
        }
        IsMinimized = false;
        ActiveTab = tab;
        NotifyDerivedState();
        return tab;
    }

    public async Task<PdfViewerTabItem?> OpenPdfFileAsync(
        string filePath,
        string? title = null,
        PdfPrintProfile profile = PdfPrintProfile.DocumentA4,
        string? dedupeKey = null)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            return null;

        var bytes = await File.ReadAllBytesAsync(filePath);
        var fileName = Path.GetFileName(filePath);
        var displayTitle = string.IsNullOrWhiteSpace(title)
            ? Path.GetFileNameWithoutExtension(fileName)
            : title.Trim();

        return OpenPdfBytes(bytes, displayTitle, fileName, profile, dedupeKey);
    }

    public void Minimize()
    {
        if (Tabs.Count == 0) return;
        IsMinimized = true;
        NotifyDerivedState();
    }

    public void Restore()
    {
        if (Tabs.Count == 0) return;
        IsMinimized = false;
        ActiveTab ??= Tabs.LastOrDefault();
        NotifyDerivedState();
    }

    public void CloseTab(PdfViewerTabItem? tab)
    {
        if (tab is null) return;
        int idx = Tabs.IndexOf(tab);
        if (idx < 0) return;

        bool wasActive = ReferenceEquals(ActiveTab, tab);
        _suppressCollectionNotify = true;
        try
        {
            Tabs.RemoveAt(idx);
        }
        finally
        {
            _suppressCollectionNotify = false;
        }

        if (Tabs.Count == 0)
        {
            ActiveTab = null;
            IsMinimized = false;
        }
        else if (wasActive)
        {
            int nextIdx = Math.Clamp(idx, 0, Tabs.Count - 1);
            ActiveTab = Tabs[nextIdx];
        }

        NotifyDerivedState();
    }

    public void CloseAll()
    {
        ActiveTab = null;
        _suppressCollectionNotify = true;
        try
        {
            Tabs.Clear();
        }
        finally
        {
            _suppressCollectionNotify = false;
        }
        IsMinimized = false;
        NotifyDerivedState();
    }

    public void SelectNextTab()
    {
        if (Tabs.Count <= 1) return;
        int cur = ActiveTab is null ? -1 : Tabs.IndexOf(ActiveTab);
        int next = (cur + 1) % Tabs.Count;
        ActiveTab = Tabs[next];
        NotifyDerivedState();
    }

    private void NotifyDerivedState()
    {
        OnPropertyChanged(nameof(IsOverlayOpen));
        OnPropertyChanged(nameof(IsPillVisible));
        OnPropertyChanged(nameof(MinimizedPillText));
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
