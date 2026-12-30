using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using BackOffice.Contracts.Services;
using BackOffice.Core.Contracts.Services;
using BackOffice.Helpers;
using global::Windows.Data.Pdf;
using global::Windows.Foundation;
using global::Windows.Storage.Streams;
using global::Windows.System;

namespace BackOffice.Controls;

internal sealed class PdfVisualPageSlot
{
    public int PageNumber { get; }
    public PdfPage Page { get; }
    public double BasePtWidth { get; }
    public double BasePtHeight { get; }

    public Border PaperBorder { get; }
    public Canvas PageCanvas { get; }
    public Image PageImage { get; }
    public RotateTransform PageRotate { get; }

    public Border ThumbFrame { get; }
    public Image ThumbImage { get; }

    public int RenderedZoomPercent { get; set; }
    public bool HasThumbnail { get; set; }

    public double OuterDisplayHeight { get; private set; }

    public PdfVisualPageSlot(
        int pageNumber,
        PdfPage page,
        Border paperBorder,
        Canvas pageCanvas,
        Image pageImage,
        RotateTransform pageRotate,
        Border thumbFrame,
        Image thumbImage)
    {
        PageNumber = pageNumber;
        Page = page;
        BasePtWidth = page.Size.Width;
        BasePtHeight = page.Size.Height;
        PaperBorder = paperBorder;
        PageCanvas = pageCanvas;
        PageImage = pageImage;
        PageRotate = pageRotate;
        ThumbFrame = thumbFrame;
        ThumbImage = thumbImage;
    }

    public void UpdateLayout(int zoomPercent, int rotationDegrees)
    {
        bool isSideways = (rotationDegrees % 180) != 0;
        double unrotatedW = Math.Max(40, Math.Round(BasePtWidth * 1.3333 * (zoomPercent / 100.0)));
        double unrotatedH = Math.Max(40, Math.Round(BasePtHeight * 1.3333 * (zoomPercent / 100.0)));
        double outerW = isSideways ? unrotatedH : unrotatedW;
        double outerH = isSideways ? unrotatedW : unrotatedH;

        OuterDisplayHeight = outerH;

        PageCanvas.Width = outerW;
        PageCanvas.Height = outerH;
        PageImage.Width = unrotatedW;
        PageImage.Height = unrotatedH;
        Canvas.SetLeft(PageImage, (outerW - unrotatedW) / 2.0);
        Canvas.SetTop(PageImage, (outerH - unrotatedH) / 2.0);
        PageRotate.Angle = rotationDegrees;
    }

    public void UpdateCurrentHighlight(bool isCurrent, Brush accentBrush, Brush normalBorderBrush)
    {
        ThumbFrame.BorderBrush = isCurrent ? accentBrush : normalBorderBrush;
        ThumbFrame.BorderThickness = isCurrent ? new Thickness(2.5) : new Thickness(1);
        ThumbFrame.Opacity = isCurrent ? 1.0 : 0.8;
    }
}

public sealed partial class PdfDocumentCanvasControl : UserControl
{
    private PdfDocument? _pdfDoc;
    private InMemoryRandomAccessStream? _pdfStream;
    private readonly List<PdfVisualPageSlot> _slots = [];
    private byte[]? _currentBytes;
    private string _currentFileName = "dokumen.pdf";
    private PdfPrintProfile _currentProfile = PdfPrintProfile.DocumentA4;
    private CancellationTokenSource? _renderCts;
    private CancellationTokenSource? _thumbCts;
    private readonly SemaphoreSlim _pdfRenderLock = new(1, 1);
    private int _loadVersion;

    private int _currentPageNumber = 1;
    private int _zoomPercent = 100;
    private int _rotationDegrees;
    private bool _suppressScrollTracking;
    private bool _printersLoaded;
    private bool _showPrintControls = true;

    public int PageCount => _slots.Count;

    public bool HasRenderedPages =>
        _pdfDoc is not null &&
        _slots.Count > 0 &&
        _slots.Any(s => s.RenderedZoomPercent > 0 && s.PageImage.Source is not null);

    public bool ShowPrintControls
    {
        get => _showPrintControls;
        set
        {
            _showPrintControls = value;
            if (PrintControlsPanel is not null)
                PrintControlsPanel.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    public string EmptyTitle
    {
        get => EmptyTitleText?.Text ?? string.Empty;
        set { if (EmptyTitleText is not null) EmptyTitleText.Text = value; }
    }

    public string EmptySubtitle
    {
        get => EmptySubtitleText?.Text ?? string.Empty;
        set { if (EmptySubtitleText is not null) EmptySubtitleText.Text = value; }
    }

    public PdfDocumentCanvasControl()
    {
        InitializeComponent();
    }

    public (int Page, int Zoom, int Rotation) GetViewState() =>
        (_currentPageNumber, _zoomPercent, _rotationDegrees);

    public void ShowLoading(string? detail = null)
    {
        EmptyStatePanel.Visibility = Visibility.Collapsed;
        LoadingDetailText.Text = detail ?? string.Empty;
        LoadingPanel.Visibility = Visibility.Visible;
    }

    public void DisposeResources()
    {
        _loadVersion++;
        LoadingPanel.Visibility = Visibility.Collapsed;
        CancelPendingRenders();
        ClearVisualPages();
        _pdfDoc = null;
        _pdfStream?.Dispose();
        _pdfStream = null;
        _currentBytes = null;
        ToolbarBorder.Visibility = Visibility.Collapsed;
        ViewerBodyGrid.Visibility = Visibility.Collapsed;
        EmptyStatePanel.Visibility = Visibility.Visible;
        FeedbackBar.IsOpen = false;
    }

    private void ClearVisualPages()
    {
        PagesStackPanel.Children.Clear();
        ThumbnailStackPanel.Children.Clear();
        foreach (var slot in _slots)
        {
            slot.PageImage.Source = null;
            slot.ThumbImage.Source = null;
            try { slot.Page.Dispose(); } catch { }
        }
        _slots.Clear();
    }

    private void CancelPendingRenders()
    {
        try { _renderCts?.Cancel(); _renderCts?.Dispose(); } catch { }
        _renderCts = null;
        try { _thumbCts?.Cancel(); _thumbCts?.Dispose(); } catch { }
        _thumbCts = null;
    }

    public async Task LoadPdfAsync(
        byte[]? bytes,
        string fileName,
        PdfPrintProfile profile = PdfPrintProfile.DocumentA4,
        int initialPage = 1,
        int initialZoom = 100,
        int initialRotation = 0)
    {
        int version = ++_loadVersion;
        CancelPendingRenders();
        await _pdfRenderLock.WaitAsync();
        try
        {
            ClearVisualPages();
            _pdfDoc = null;
            _pdfStream?.Dispose();
            _pdfStream = null;
        }
        finally
        {
            _pdfRenderLock.Release();
        }

        if (version != _loadVersion) return;

        _currentBytes = bytes;
        _currentFileName = string.IsNullOrWhiteSpace(fileName) ? "dokumen.pdf" : fileName.Trim();
        _currentProfile = profile;
        FeedbackBar.IsOpen = false;

        PrintControlsPanel.Visibility = _showPrintControls ? Visibility.Visible : Visibility.Collapsed;

        if (bytes is null || bytes.Length == 0)
        {
            ToolbarBorder.Visibility = Visibility.Collapsed;
            ViewerBodyGrid.Visibility = Visibility.Collapsed;
            EmptyStatePanel.Visibility = Visibility.Visible;
            return;
        }

        EnsurePrintersPopulated(profile);

        EmptyStatePanel.Visibility = Visibility.Collapsed;
        LoadingDetailText.Text = $"{_currentFileName} · {FormatFileSize(bytes.Length)}";
        LoadingPanel.Visibility = Visibility.Visible;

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

            if (version != _loadVersion)
            {
                stream.Dispose();
                return;
            }

            var doc = await PdfDocument.LoadFromStreamAsync(stream);
            if (version != _loadVersion)
            {
                stream.Dispose();
                return;
            }

            _pdfStream = stream;
            _pdfDoc = doc;
            int total = (int)_pdfDoc.PageCount;
            if (total <= 0)
            {
                LoadingPanel.Visibility = Visibility.Collapsed;
                ShowFeedback(InfoBarSeverity.Warning, "Dokumen PDF tidak memiliki halaman.");
                return;
            }

            _zoomPercent = Math.Clamp(initialZoom, 25, 300);
            _rotationDegrees = ((initialRotation % 360) + 360) % 360;
            _currentPageNumber = Math.Clamp(initialPage, 1, total);

            var theme = ThemeBrushHelper.GetEffectiveTheme(this);
            var paperBrush = new SolidColorBrush(Colors.White);
            var borderBrush = ThemeBrushHelper.ResolveBrush("CardBorderBrush", theme);

            EmptyStatePanel.Visibility = Visibility.Collapsed;
            ToolbarBorder.Visibility = Visibility.Visible;
            ViewerBodyGrid.Visibility = Visibility.Visible;

            for (uint i = 0; i < _pdfDoc.PageCount; i++)
            {
                int pageNum = (int)i + 1;
                var pdfPage = _pdfDoc.GetPage(i);

                var rotate = new RotateTransform();
                var pageImage = new Image
                {
                    Stretch = Stretch.Fill,
                    RenderTransformOrigin = new Point(0.5, 0.5),
                    RenderTransform = rotate
                };

                var pageCanvas = new Canvas();
                pageCanvas.Children.Add(pageImage);

                var paperBorder = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Background = paperBrush,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(2),
                    Child = pageCanvas
                };

                var thumbImage = new Image
                {
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var thumbFrame = new Border
                {
                    Width = 98,
                    Height = 132,
                    Padding = new Thickness(2),
                    CornerRadius = new CornerRadius(4),
                    Background = paperBrush,
                    BorderBrush = borderBrush,
                    BorderThickness = new Thickness(1),
                    Child = thumbImage
                };

                var thumbStack = new StackPanel { Spacing = 3, HorizontalAlignment = HorizontalAlignment.Center };
                thumbStack.Children.Add(thumbFrame);
                thumbStack.Children.Add(new TextBlock
                {
                    HorizontalAlignment = HorizontalAlignment.Center,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Text = pageNum.ToString()
                });

                var thumbBtn = new Button
                {
                    Padding = new Thickness(4),
                    Background = new SolidColorBrush(Colors.Transparent),
                    BorderThickness = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Content = thumbStack
                };
                int capturedPage = pageNum;
                thumbBtn.Click += (_, _) => ScrollToPage(capturedPage);

                var slot = new PdfVisualPageSlot(
                    pageNum,
                    pdfPage,
                    paperBorder,
                    pageCanvas,
                    pageImage,
                    rotate,
                    thumbFrame,
                    thumbImage);
                slot.UpdateLayout(_zoomPercent, _rotationDegrees);

                _slots.Add(slot);
                PagesStackPanel.Children.Add(paperBorder);
                ThumbnailStackPanel.Children.Add(thumbBtn);
            }

            bool showThumb = total > 1 && (ThumbToggleBtn.IsChecked ?? true);
            ThumbnailPane.Visibility = showThumb ? Visibility.Visible : Visibility.Collapsed;

            UpdateToolbarTexts();

            await RenderAroundCurrentPageAsync();
            if (version == _loadVersion)
                LoadingPanel.Visibility = Visibility.Collapsed;

            if (_currentPageNumber > 1)
                ScrollToPage(_currentPageNumber);
            else
                PagesScrollViewer.ChangeView(0, 0, null, disableAnimation: true);

            if (ThumbnailPane.Visibility == Visibility.Visible)
                _ = RenderThumbnailsInBackgroundAsync();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfDocumentCanvasControl.LoadPdfAsync failed");
            LoadingPanel.Visibility = Visibility.Collapsed;
            DisposeResources();
            ToolbarBorder.Visibility = Visibility.Visible;
            ShowFeedback(InfoBarSeverity.Error, $"Gagal memuat pratinjau PDF: {ex.Message}");
        }
    }

    private void EnsurePrintersPopulated(PdfPrintProfile profile)
    {
        var printers = PrinterPrintHelper.GetInstalledPrinters();
        if (!_printersLoaded || PrinterCombo.ItemsSource is null)
        {
            PrinterCombo.ItemsSource = printers;
            _printersLoaded = true;
        }

        try
        {
            var cfg = new Simpos.Printing.SimposPrintService().Config;
            string? preferred = profile switch
            {
                PdfPrintProfile.ThermalReceipt => cfg.Receipt.Name,
                PdfPrintProfile.BarcodeLabel => !string.IsNullOrWhiteSpace(cfg.Label.Name) ? cfg.Label.Name : cfg.Receipt.Name,
                _ => cfg.Document.Name
            };
            if (!string.IsNullOrWhiteSpace(preferred))
            {
                var match = printers.FirstOrDefault(p => p.Equals(preferred, StringComparison.OrdinalIgnoreCase));
                if (match is not null)
                {
                    PrinterCombo.SelectedItem = match;
                    return;
                }
            }
            if (PrinterCombo.SelectedItem is null && printers.Count > 0)
                PrinterCombo.SelectedIndex = 0;
        }
        catch
        {
            if (PrinterCombo.SelectedItem is null && printers.Count > 0)
                PrinterCombo.SelectedIndex = 0;
        }
    }

    private void UpdateToolbarTexts()
    {
        int total = _slots.Count;
        PageInputBox.Text = _currentPageNumber.ToString();
        PageTotalText.Text = $"/ {Math.Max(1, total)}";
        PrevBtn.IsEnabled = _currentPageNumber > 1;
        NextBtn.IsEnabled = _currentPageNumber < total;
        ZoomLabel.Text = $"{_zoomPercent}%";

        string sizeStr = _currentBytes is null ? "" : FormatFileSize(_currentBytes.Length);
        string profileLabel = _currentProfile switch
        {
            PdfPrintProfile.ThermalReceipt => "Thermal 80mm",
            PdfPrintProfile.BarcodeLabel => "Label / Barcode",
            _ => "Dokumen A4"
        };
        DocMetaText.Text = $"{profileLabel} · {sizeStr} · {_currentFileName}";

        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        var accentBrush = ThemeBrushHelper.ResolveBrush("BrandAccentBrush", theme);
        var normalBrush = ThemeBrushHelper.ResolveBrush("CardBorderBrush", theme);
        for (int i = 0; i < _slots.Count; i++)
            _slots[i].UpdateCurrentHighlight((i + 1) == _currentPageNumber, accentBrush, normalBrush);
    }

    private async Task RenderAroundCurrentPageAsync()
    {
        if (_pdfDoc is null || _slots.Count == 0) return;

        _renderCts?.Cancel();
        _renderCts?.Dispose();
        var cts = new CancellationTokenSource();
        _renderCts = cts;
        var ct = cts.Token;

        int centerIdx = Math.Clamp(_currentPageNumber - 1, 0, _slots.Count - 1);
        int start = Math.Max(0, centerIdx - 2);
        int end = Math.Min(_slots.Count - 1, centerIdx + 2);

        var order = new List<int> { centerIdx };
        for (int d = 1; d <= 2; d++)
        {
            if (centerIdx + d <= end) order.Add(centerIdx + d);
            if (centerIdx - d >= start) order.Add(centerIdx - d);
        }

        foreach (int idx in order)
        {
            if (ct.IsCancellationRequested) return;
            if (idx < 0 || idx >= _slots.Count) continue;
            var slot = _slots[idx];
            if (slot.PageImage.Source is not null && slot.RenderedZoomPercent == _zoomPercent)
                continue;

            await RenderSlotAsync(slot, _zoomPercent, ct);
        }

        if (_slots.Count > 16)
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (Math.Abs(i - centerIdx) > 8 && _slots[i].PageImage.Source is not null)
                {
                    _slots[i].PageImage.Source = null;
                    _slots[i].RenderedZoomPercent = 0;
                }
            }
        }
    }

    private async Task RenderSlotAsync(PdfVisualPageSlot slot, int targetZoom, CancellationToken ct)
    {
        if (_pdfDoc is null) return;

        await _pdfRenderLock.WaitAsync(ct);
        try
        {
            if (ct.IsCancellationRequested || _pdfDoc is null) return;

            double displayW = Math.Max(40, Math.Round(slot.BasePtWidth * 1.3333 * (targetZoom / 100.0)));
            uint renderWidth = (uint)Math.Clamp(Math.Round(displayW * 1.5), 320, 2600);
            var options = new PdfPageRenderOptions { DestinationWidth = renderWidth };

            using var pageStream = new InMemoryRandomAccessStream();
            await slot.Page.RenderToStreamAsync(pageStream, options);
            if (ct.IsCancellationRequested) return;

            pageStream.Seek(0);
            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(pageStream);
            if (ct.IsCancellationRequested) return;

            slot.PageImage.Source = bitmap;
            slot.RenderedZoomPercent = targetZoom;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "PdfDocumentCanvasControl.RenderSlotAsync failed on page {Page}", slot.PageNumber);
            if (!ct.IsCancellationRequested)
                ShowFeedback(InfoBarSeverity.Error, $"Gagal merender halaman {slot.PageNumber}: {ex.Message}");
        }
        finally
        {
            _pdfRenderLock.Release();
        }
    }

    private async Task RenderThumbnailsInBackgroundAsync()
    {
        if (_pdfDoc is null || _slots.Count == 0) return;

        _thumbCts?.Cancel();
        _thumbCts?.Dispose();
        var cts = new CancellationTokenSource();
        _thumbCts = cts;
        var ct = cts.Token;

        for (int i = 0; i < _slots.Count; i++)
        {
            if (ct.IsCancellationRequested || _pdfDoc is null) return;
            var slot = _slots[i];
            if (slot.HasThumbnail) continue;

            try
            {
                await _pdfRenderLock.WaitAsync(ct);
                try
                {
                    if (ct.IsCancellationRequested || _pdfDoc is null) return;
                    using var stream = new InMemoryRandomAccessStream();
                    await slot.Page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = 160 });
                    if (ct.IsCancellationRequested) return;
                    stream.Seek(0);
                    var bmp = new BitmapImage();
                    await bmp.SetSourceAsync(stream);
                    slot.ThumbImage.Source = bmp;
                    slot.HasThumbnail = true;
                }
                finally
                {
                    _pdfRenderLock.Release();
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Serilog.Log.Warning(ex, "PdfDocumentCanvasControl.RenderThumbnailsInBackgroundAsync failed");
            }
        }
    }

    private void ScrollToPage(int pageNumber)
    {
        if (_slots.Count == 0) return;
        int target = Math.Clamp(pageNumber, 1, _slots.Count);
        double offset = 0;
        for (int i = 0; i < target - 1; i++)
            offset += _slots[i].OuterDisplayHeight + 18.0;

        _suppressScrollTracking = true;
        _currentPageNumber = target;
        UpdateToolbarTexts();
        PagesScrollViewer.ChangeView(null, offset, null, disableAnimation: true);
        _suppressScrollTracking = false;
        _ = RenderAroundCurrentPageAsync();
    }

    private void PagesScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
    {
        if (_suppressScrollTracking || _slots.Count == 0) return;

        double focusY = PagesScrollViewer.VerticalOffset + (PagesScrollViewer.ViewportHeight * 0.35);
        double cumulative = 0;
        int detectedPage = 1;
        for (int i = 0; i < _slots.Count; i++)
        {
            double h = _slots[i].OuterDisplayHeight + 18.0;
            if (focusY < cumulative + h)
            {
                detectedPage = i + 1;
                break;
            }
            cumulative += h;
            detectedPage = i + 1;
        }

        if (detectedPage != _currentPageNumber)
        {
            _currentPageNumber = detectedPage;
            UpdateToolbarTexts();
            _ = RenderAroundCurrentPageAsync();
        }
    }

    private void PagesScrollViewer_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(VirtualKeyModifiers.Control) || _slots.Count == 0)
            return;

        e.Handled = true;
        var delta = e.GetCurrentPoint(PagesScrollViewer).Properties.MouseWheelDelta;
        ApplyZoom(_zoomPercent + (delta > 0 ? 15 : -15));
    }

    private void ApplyZoom(int newZoom)
    {
        if (_slots.Count == 0) return;
        int clamped = Math.Clamp(newZoom, 25, 300);
        if (clamped == _zoomPercent) return;

        _zoomPercent = clamped;
        foreach (var slot in _slots)
            slot.UpdateLayout(_zoomPercent, _rotationDegrees);

        UpdateToolbarTexts();
        _ = RenderAroundCurrentPageAsync();
    }

    private void ThumbToggle_Click(object sender, RoutedEventArgs e)
    {
        bool show = ThumbToggleBtn.IsChecked ?? false;
        ThumbnailPane.Visibility = show && _slots.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (show)
            _ = RenderThumbnailsInBackgroundAsync();
    }

    private void PrevPage_Click(object sender, RoutedEventArgs e) => ScrollToPage(_currentPageNumber - 1);
    private void NextPage_Click(object sender, RoutedEventArgs e) => ScrollToPage(_currentPageNumber + 1);

    private void PageInputBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != VirtualKey.Enter) return;
        e.Handled = true;
        if (int.TryParse(PageInputBox.Text?.Trim(), out int target))
            ScrollToPage(target);
        else
            PageInputBox.Text = _currentPageNumber.ToString();
    }

    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ApplyZoom(_zoomPercent - 15);
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ApplyZoom(_zoomPercent + 15);
    private void Zoom100_Click(object sender, RoutedEventArgs e) => ApplyZoom(100);

    private void FitWidth_Click(object sender, RoutedEventArgs e)
    {
        if (_slots.Count == 0) return;
        var slot = _slots[Math.Clamp(_currentPageNumber - 1, 0, _slots.Count - 1)];
        bool isSideways = (_rotationDegrees % 180) != 0;
        double basePt = isSideways ? slot.BasePtHeight : slot.BasePtWidth;
        if (basePt <= 0) return;
        double avail = Math.Max(280, PagesScrollViewer.ViewportWidth - 48);
        int pct = (int)Math.Clamp(Math.Round(avail / (basePt * 1.3333) * 100.0), 25, 300);
        ApplyZoom(pct);
    }

    private void FitPage_Click(object sender, RoutedEventArgs e)
    {
        if (_slots.Count == 0) return;
        var slot = _slots[Math.Clamp(_currentPageNumber - 1, 0, _slots.Count - 1)];
        bool isSideways = (_rotationDegrees % 180) != 0;
        double ptW = isSideways ? slot.BasePtHeight : slot.BasePtWidth;
        double ptH = isSideways ? slot.BasePtWidth : slot.BasePtHeight;
        if (ptW <= 0 || ptH <= 0) return;
        double availW = Math.Max(280, PagesScrollViewer.ViewportWidth - 48);
        double availH = Math.Max(240, PagesScrollViewer.ViewportHeight - 44);
        int pctW = (int)Math.Round(availW / (ptW * 1.3333) * 100.0);
        int pctH = (int)Math.Round(availH / (ptH * 1.3333) * 100.0);
        ApplyZoom(Math.Clamp(Math.Min(pctW, pctH), 25, 300));
    }

    private void RotateRight_Click(object sender, RoutedEventArgs e)
    {
        if (_slots.Count == 0) return;
        _rotationDegrees = (_rotationDegrees + 90) % 360;
        foreach (var slot in _slots)
            slot.UpdateLayout(_zoomPercent, _rotationDegrees);
    }

    public async Task SaveCurrentAsync()
    {
        if (_currentBytes is null || _currentBytes.Length == 0) return;
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickSaveFileAsync(Path.GetFileNameWithoutExtension(_currentFileName), "Dokumen PDF", ".pdf");
            if (!string.IsNullOrEmpty(path))
            {
                await File.WriteAllBytesAsync(path, _currentBytes);
                ShowFeedback(InfoBarSeverity.Success, $"Berhasil menyimpan {Path.GetFileName(path)}.");
            }
        }
        catch (Exception ex)
        {
            ShowFeedback(InfoBarSeverity.Error, $"Gagal menyimpan PDF: {ex.Message}");
        }
    }

    public async Task PrintCurrentAsync(string? printerOverride = null, int? copiesOverride = null)
    {
        if (_currentBytes is null || _currentBytes.Length == 0) return;
        string? printer = printerOverride ?? (PrinterCombo.SelectedItem as string);
        int copies = copiesOverride ?? (int)Math.Clamp(double.IsNaN(CopiesBox.Value) ? 1 : Math.Round(CopiesBox.Value), 1, 20);

        PrintBtn.IsEnabled = false;
        try
        {
            string docTitle = Path.GetFileNameWithoutExtension(_currentFileName);
            for (int c = 0; c < copies; c++)
            {
                var (sent, err) = await PrinterPrintHelper.PrintPdfBytesSilentAsync(_currentBytes, docTitle, printer);
                if (!sent)
                {
                    ShowFeedback(InfoBarSeverity.Error, err ?? "Gagal mengirim dokumen ke printer.");
                    return;
                }
            }
            string targetLabel = string.IsNullOrWhiteSpace(printer) ? "default" : printer;
            ShowFeedback(InfoBarSeverity.Success,
                copies > 1
                    ? $"Berhasil mencetak {copies} rangkap ke printer {targetLabel}."
                    : $"Dokumen berhasil dikirim ke printer {targetLabel}.");
        }
        catch (Exception ex)
        {
            ShowFeedback(InfoBarSeverity.Error, $"Gagal mencetak PDF: {ex.Message}");
        }
        finally
        {
            PrintBtn.IsEnabled = true;
        }
    }

    private async void SavePdf_Click(object sender, RoutedEventArgs e) => await SaveCurrentAsync();
    private async void PrintPdf_Click(object sender, RoutedEventArgs e) => await PrintCurrentAsync();

    private void ShowFeedback(InfoBarSeverity severity, string message)
    {
        FeedbackBar.Severity = severity;
        FeedbackBar.Message = message;
        FeedbackBar.IsOpen = true;
    }

    private static string FormatFileSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double kb = bytes / 1024.0;
        if (kb < 1024.0) return $"{kb:0.#} KB";
        return $"{kb / 1024.0:0.##} MB";
    }
}
