using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Views.Dialogs;

/// <summary>
/// Wizard OCR Nota Pembelian (Sumopod Vision via server proxy POST /api/ai/receipt/parse).
/// Wajib konfirmasi eksplisit user sebelum menyimpan Draft PO ke database.
/// </summary>
public sealed partial class ReceiptAiWizardDialog : ContentDialog
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");
    private readonly IKasirApiClient _apiClient;
    private readonly List<string> _selectedFiles = [];
    public ObservableCollection<ReceiptParsedItemDto> ParsedItems { get; } = [];

    public ReceiptAiWizardDialog(IKasirApiClient apiClient)
    {
        _apiClient = apiClient;
        InitializeComponent();
    }

    private async void PickImage_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = await Ioc.Default.GetRequiredService<IFilePickerService>()
                .PickOpenFileAsync(".jpg", ".jpeg", ".png");
            if (string.IsNullOrWhiteSpace(path)) return;
            _selectedFiles.Add(path);
            FileSummaryText.Text = $"{_selectedFiles.Count} gambar dipilih (terakhir: {Path.GetFileName(path)})";
            ParseBtn.IsEnabled = _selectedFiles.Count > 0;
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReceiptAiWizardDialog.PickImage_Click failed");
            StatusText.Text = ex.Message;
        }
    }

    private async void ParseAi_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedFiles.Count == 0) return;
        BusyBar.Visibility = Visibility.Visible;
        ParseBtn.IsEnabled = false;
        StatusText.Text = "Mengekstrak isi nota melalui server AI (Sumopod)...";
        try
        {
            var res = await _apiClient.ParseReceiptImagesAsync(_selectedFiles);
            if (!res.Success || res.Data is null)
            {
                StatusText.Text = res.Error ?? "Gagal mengekstrak nota.";
                return;
            }
            SupplierBox.Text = res.Data.SupplierName ?? string.Empty;
            InvoiceNoBox.Text = res.Data.InvoiceNumber ?? string.Empty;
            GrandTotalBox.Text = $"Rp {res.Data.GrandTotal.ToString("N0", IdCulture)}";
            ParsedItems.Clear();
            int newCount = 0;
            foreach (var it in res.Data.Items)
            {
                if (it.IsNewItem) newCount++;
                ParsedItems.Add(it);
            }
            StatusText.Text = $"Selesai: {ParsedItems.Count} baris ditemukan ({newCount} belum cocok SKU master). Periksa sebelum centang konfirmasi.";
            UpdatePrimaryEnabled();
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReceiptAiWizardDialog.ParseAi_Click failed");
            StatusText.Text = ex.Message;
        }
        finally
        {
            BusyBar.Visibility = Visibility.Collapsed;
            ParseBtn.IsEnabled = _selectedFiles.Count > 0;
        }
    }

    private void ConfirmReview_Changed(object sender, RoutedEventArgs e) => UpdatePrimaryEnabled();

    private void UpdatePrimaryEnabled()
    {
        IsPrimaryButtonEnabled = ConfirmReviewChk.IsChecked == true
            && ParsedItems.Any(i => !string.IsNullOrWhiteSpace(i.MatchedKodeBarang));
    }

    private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var deferral = args.GetDeferral();
        try
        {
            var matched = ParsedItems.Where(i => !string.IsNullOrWhiteSpace(i.MatchedKodeBarang)).ToList();
            if (matched.Count == 0)
            {
                StatusText.Text = "Tidak ada item yang cocok dengan SKU master untuk disimpan sebagai Draft PO.";
                args.Cancel = true;
                return;
            }

            var req = new
            {
                kodePemasok = SupplierBox.Text?.Trim(),
                noFaktur = InvoiceNoBox.Text?.Trim(),
                catatan = $"Draft PO dari OCR Nota AI ({_selectedFiles.Count} halaman)",
                items = matched.Select(i => new
                {
                    kodeBarang = i.MatchedKodeBarang,
                    qty = i.Qty,
                    hargaBeli = i.UnitPrice,
                    diskon = i.DiscountRp
                }).ToList()
            };

            var res = await _apiClient.PostAsync("/api/purchasing/orders", req);
            if (!res.Success)
            {
                StatusText.Text = res.Error ?? "Gagal menyimpan Draft PO.";
                args.Cancel = true;
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ReceiptAiWizardDialog.ContentDialog_PrimaryButtonClick failed");
            StatusText.Text = ex.Message;
            args.Cancel = true;
        }
        finally
        {
            deferral.Complete();
        }
    }
}

