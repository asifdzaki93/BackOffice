using System.Text;
using BackOffice.Contracts.Services;
using BackOffice.Services;
using global::Windows.Data.Pdf;
using global::Windows.Storage.Streams;
using Xunit;

namespace BackOffice.Tests;

public sealed class PdfViewerServiceTests
{
    private static readonly byte[] SamplePdf1 = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31];
    private static readonly byte[] SamplePdf2 = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x32, 0x30];
    private static readonly byte[] SamplePdf3 = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x33, 0x30, 0x30];

    [Fact]
    public void OpenPdfBytes_FiresSingleAtomicStateChanged_AfterActiveTabIsReady()
    {
        var svc = new PdfViewerService();
        int stateEvents = 0;
        PdfViewerTabItem? observedActiveOnStateChanged = null;
        svc.StateChanged += (_, _) =>
        {
            stateEvents++;
            observedActiveOnStateChanged = svc.ActiveTab;
        };

        var tab = svc.OpenPdfBytes(SamplePdf1, "Struk · TS001", "struk.pdf", PdfPrintProfile.ThermalReceipt, "struk:atomic");
        Assert.Equal(1, stateEvents);
        Assert.Same(tab, observedActiveOnStateChanged);
    }

    [Fact]
    public async Task WinRtPdfDocument_KeptAlivePage_RendersMainAndThumbnailStreamsNonEmpty()
    {
        // Minimal valid 1-page PDF 1.4 document
        const string minimalPdf =
            "%PDF-1.4\n" +
            "1 0 obj << /Type /Catalog /Pages 2 0 R >> endobj\n" +
            "2 0 obj << /Type /Pages /Kids [3 0 R] /Count 1 >> endobj\n" +
            "3 0 obj << /Type /Page /Parent 2 0 R /MediaBox [0 0 300 400] /Contents 4 0 R >> endobj\n" +
            "4 0 obj << /Length 44 >> stream\n" +
            "0.2 0.4 0.8 rg 20 20 260 360 re f\n" +
            "endstream endobj\n" +
            "xref\n0 5\n" +
            "0000000000 65535 f \n" +
            "0000000009 00000 n \n" +
            "0000000058 00000 n \n" +
            "0000000115 00000 n \n" +
            "0000000203 00000 n \n" +
            "trailer << /Size 5 /Root 1 0 R >>\n" +
            "startxref\n297\n%%EOF\n";

        var bytes = Encoding.ASCII.GetBytes(minimalPdf);
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream.GetOutputStreamAt(0)))
        {
            writer.WriteBytes(bytes);
            await writer.StoreAsync();
            await writer.FlushAsync();
            writer.DetachStream();
        }
        stream.Seek(0);

        var doc = await PdfDocument.LoadFromStreamAsync(stream);
        Assert.Equal(1u, doc.PageCount);

        using var page = doc.GetPage(0);
        // Windows.Data.Pdf converts 72-pt MediaBox [0 0 300 400] into 96-DPI DIPs (400 x 533.33)
        Assert.Equal(400, page.Size.Width, 0);
        Assert.True(page.Size.Height > 530);

        // Render high-res page stream + thumbnail stream + zoomed re-render on the same kept-alive PdfPage
        using var mainStream = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(mainStream, new PdfPageRenderOptions { DestinationWidth = 600 });
        Assert.True(mainStream.Size > 200);

        using var thumbStream = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(thumbStream, new PdfPageRenderOptions { DestinationWidth = 160 });
        Assert.True(thumbStream.Size > 100);

        using var zoomStream = new InMemoryRandomAccessStream();
        await page.RenderToStreamAsync(zoomStream, new PdfPageRenderOptions { DestinationWidth = 900 });
        Assert.True(zoomStream.Size > 200);
    }

    [Fact]
    public void OpenPdfBytes_ManagesMultipleTabs_AndDeduplicatesByKey()
    {
        var svc = new PdfViewerService();
        Assert.False(svc.IsOverlayOpen);
        Assert.False(svc.IsPillVisible);

        var t1 = svc.OpenPdfBytes(SamplePdf1, "Struk · TS001", "struk_TS001.pdf", PdfPrintProfile.ThermalReceipt, "struk:TS001");
        var t2 = svc.OpenPdfBytes(SamplePdf2, "Faktur A4 · TS001", "faktur_TS001.pdf", PdfPrintProfile.DocumentA4, "faktur:TS001");
        var t3 = svc.OpenPdfBytes(SamplePdf3, "Surat Jalan · TS001", "sj_TS001.pdf", PdfPrintProfile.DocumentA4, "sj:TS001");

        Assert.NotNull(t1);
        Assert.NotNull(t2);
        Assert.NotNull(t3);
        Assert.Equal(3, svc.Tabs.Count);
        Assert.Same(t3, svc.ActiveTab);
        Assert.True(svc.IsOverlayOpen);
        Assert.False(svc.IsPillVisible);
        Assert.Equal("80mm", t1!.BadgeText);
        Assert.Equal("A4", t2!.BadgeText);

        // Re-opening existing dedupeKey focuses existing tab instead of adding a 4th tab
        var t1Again = svc.OpenPdfBytes(SamplePdf2, "Struk · TS001", "struk_TS001.pdf", PdfPrintProfile.ThermalReceipt, "STRUK:ts001");
        Assert.Same(t1, t1Again);
        Assert.Equal(3, svc.Tabs.Count);
        Assert.Same(t1, svc.ActiveTab);
    }

    [Fact]
    public void Minimize_ShowsFloatingPill_AndCloseAll_HidesEverything()
    {
        var svc = new PdfViewerService();
        svc.OpenPdfBytes(SamplePdf1, "Struk · TS001", "struk.pdf", PdfPrintProfile.ThermalReceipt, "struk:1");
        svc.OpenPdfBytes(SamplePdf2, "Surat Jalan · TS001", "sj.pdf", PdfPrintProfile.DocumentA4, "sj:1");

        svc.Minimize();
        Assert.True(svc.IsMinimized);
        Assert.False(svc.IsOverlayOpen);
        Assert.True(svc.IsPillVisible);
        Assert.Equal("2 Dokumen PDF", svc.MinimizedPillText);

        // Opening another tab while minimized automatically un-minimizes and shows all 3 tabs
        var t3 = svc.OpenPdfBytes(SamplePdf3, "Faktur · TS001", "faktur.pdf", PdfPrintProfile.DocumentA4, "faktur:1");
        Assert.False(svc.IsMinimized);
        Assert.True(svc.IsOverlayOpen);
        Assert.False(svc.IsPillVisible);
        Assert.Equal(3, svc.Tabs.Count);
        Assert.Same(t3, svc.ActiveTab);

        // Closing active tab selects neighbor
        svc.CloseTab(t3);
        Assert.Equal(2, svc.Tabs.Count);
        Assert.NotNull(svc.ActiveTab);

        // CloseAll resets overlay and pill completely
        svc.Minimize();
        Assert.True(svc.IsPillVisible);
        svc.CloseAll();
        Assert.Empty(svc.Tabs);
        Assert.Null(svc.ActiveTab);
        Assert.False(svc.IsOverlayOpen);
        Assert.False(svc.IsPillVisible);
    }
}
