using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using global::Windows.Data.Pdf;
using global::Windows.Storage;
using global::Windows.Storage.Pickers;
using global::Windows.Storage.Streams;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Dialog pemilih file foto/PDF nota pembelian yang mengekstrak via AI Vision,
/// lalu menyerahkan hasilnya ke ReceiptScanReviewDialog (terpadu dengan Input Pembelian).
/// </summary>
public sealed partial class ReceiptAiWizardDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    private readonly List<StorageFile> _selectedFiles = [];

    public ReceiptParseResponseDto? ParsedResult { get; private set; }

    public ReceiptAiWizardDialog(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        InitializeComponent();
    }

    private async void PickFiles_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker
            {
                ViewMode = PickerViewMode.Thumbnail,
                SuggestedStartLocation = PickerLocationId.PicturesLibrary
            };
            picker.FileTypeFilter.Add(".jpg");
            picker.FileTypeFilter.Add(".jpeg");
            picker.FileTypeFilter.Add(".png");
            picker.FileTypeFilter.Add(".webp");
            picker.FileTypeFilter.Add(".pdf");

            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var picked = await picker.PickMultipleFilesAsync();
            if (picked is null || picked.Count == 0) return;

            _selectedFiles.Clear();
            foreach (var f in picked.Take(5))
                _selectedFiles.Add(f);

            FileSummaryText.Text = _selectedFiles.Count == 1
                ? _selectedFiles[0].Name
                : $"{_selectedFiles.Count} file dipilih (terakhir: {_selectedFiles[^1].Name})";
            IsPrimaryButtonEnabled = _selectedFiles.Count > 0;
            StatusText.Text = string.Empty;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReceiptAiWizardDialog.PickFiles_Click failed");
            StatusText.Text = ex.Message;
        }
    }

    private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        var tempFiles = new List<string>();
        try
        {
            BusyBar.Visibility = Visibility.Visible;
            IsPrimaryButtonEnabled = false;
            StatusText.Text = "Menyiapkan halaman & menganalisis nota dengan AI Vision...";

            var imagePaths = new List<string>();
            var tempDir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice", "scan_faktur");
            Directory.CreateDirectory(tempDir);

            foreach (var file in _selectedFiles)
            {
                if (imagePaths.Count >= 5) break;
                if (file.FileType.Equals(".pdf", StringComparison.OrdinalIgnoreCase))
                {
                    var pdfDoc = await PdfDocument.LoadFromFileAsync(file);
                    uint pageCount = Math.Min(pdfDoc.PageCount, (uint)(5 - imagePaths.Count));
                    for (uint i = 0; i < pageCount; i++)
                    {
                        using var page = pdfDoc.GetPage(i);
                        var outPath = Path.Combine(tempDir, $"pdf_{Guid.NewGuid():N}_p{i + 1}.png");
                        var folder = await StorageFolder.GetFolderFromPathAsync(tempDir);
                        var storageOut = await folder.CreateFileAsync(Path.GetFileName(outPath), CreationCollisionOption.ReplaceExisting);
                        using (IRandomAccessStream stream = await storageOut.OpenAsync(FileAccessMode.ReadWrite))
                        {
                            await page.RenderToStreamAsync(stream, new PdfPageRenderOptions { DestinationWidth = 1800 });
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
                StatusText.Text = "Tidak ada halaman faktur yang dapat diproses.";
                args.Cancel = true;
                return;
            }

            var res = await _apiClient.ParseReceiptImagesAsync(imagePaths);
            if (!res.Success || res.Data is null)
            {
                StatusText.Text = res.Error ?? "Gagal mengekstrak nota.";
                args.Cancel = true;
                return;
            }

            ParsedResult = res.Data;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReceiptAiWizardDialog.ContentDialog_PrimaryButtonClick failed");
            StatusText.Text = ex.Message;
            args.Cancel = true;
        }
        finally
        {
            BusyBar.Visibility = Visibility.Collapsed;
            IsPrimaryButtonEnabled = _selectedFiles.Count > 0;
            foreach (var tf in tempFiles)
            {
                try { if (File.Exists(tf)) File.Delete(tf); } catch { }
            }
            deferral.Complete();
        }
    }
}
