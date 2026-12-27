using System.Collections.ObjectModel;
using System.ComponentModel;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Models;
using Simpos.Printing;
using Simpos.Printing.Models;

namespace BackOffice.Views.Dialogs;

public sealed class BarcodeCopyRow : INotifyPropertyChanged
{
    public string KodeBarang { get; init; } = string.Empty;
    public string NamaBarang { get; init; } = string.Empty;
    private double _copies = 1;
    public double Copies
    {
        get => _copies;
        set
        {
            if (Math.Abs(_copies - value) > 0.001)
            {
                _copies = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Copies)));
            }
        }
    }
    public event PropertyChangedEventHandler? PropertyChanged;
}

public sealed partial class BulkBarcodeDialog : ContentDialog
{
    private readonly IKasirApiClient _apiClient;
    private readonly BarcodePrinterSettings _settings;
    private readonly ObservableCollection<BarcodeCopyRow> _rows = [];
    private readonly Dictionary<string, ItemDto> _itemLookup = new(StringComparer.OrdinalIgnoreCase);
    private string _activeTemplate = "pricetag_normal";
    private bool _loadingProfile;

    public BulkBarcodeDialog(IKasirApiClient apiClient, IEnumerable<ItemDto> items, string initialTemplate = "pricetag_normal")
    {
        _apiClient = apiClient;
        _settings = BarcodePrinterSettings.Load();
        _activeTemplate = initialTemplate switch
        {
            "barcode_label" => "barcode_label",
            "pricetag_compact" => "pricetag_compact",
            "pricetag_promo" => "pricetag_promo",
            _ => _settings.PriceTagProfile.Template is "pricetag_compact" or "pricetag_promo"
                ? _settings.PriceTagProfile.Template
                : "pricetag_normal"
        };

        InitializeComponent();

        foreach (var item in items)
        {
            _itemLookup[item.KodeBarang] = item;
            _rows.Add(new BarcodeCopyRow
            {
                KodeBarang = item.KodeBarang,
                NamaBarang = item.NamaBarang,
                Copies = 1
            });
        }

        PresetCombo.ItemsSource = BarcodePrinterSettings.AllPresets;
        CopiesList.ItemsSource = _rows;

        var printers = new List<string> { string.Empty };
        printers.AddRange(PrinterPrintHelper.GetInstalledPrinters());
        PrinterCombo.ItemsSource = printers;

        var sharedCfg = new SimposPrintService().Config.Label;
        ProtocolCombo.SelectedIndex = sharedCfg.LabelProtocol switch
        {
            LabelProtocol.Tspl => 1,
            LabelProtocol.Zpl => 2,
            _ => 0
        };

        SubtitleText.Text = $"{_rows.Count} barang dipilih · nama toko otomatis dari SETING.NAMA_PERUSAHAAN bila dikosongkan";
        ModeBar.SelectedItem = _activeTemplate switch
        {
            "barcode_label" => ModeBarcode,
            "pricetag_compact" => ModePriceTagCompact,
            "pricetag_promo" => ModePriceTagPromo,
            _ => ModePriceTagNormal
        };
        ApplyProfile(_activeTemplate == "barcode_label" ? _settings.BarcodeLabelProfile : _settings.PriceTagProfile);
        UpdateSummary();
    }

    private void ApplyProfile(BarcodeLabelProfile p)
    {
        _loadingProfile = true;
        try
        {
            PresetCombo.SelectedItem = BarcodePrinterSettings.AllPresets.FirstOrDefault(x => x.Code == p.Preset)
                ?? BarcodePrinterSettings.AllPresets[0];
            PrinterCombo.SelectedItem = p.PrinterName ?? string.Empty;
            WidthBox.Value = p.LabelWidthMm;
            HeightBox.Value = p.LabelHeightMm;
            ColsBox.Value = p.Columns;
            GapHBox.Value = p.HorizontalGapMm;
            CodeSourceCombo.SelectedIndex = string.Equals(p.CodeSource, "plu", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            ShowStoreChk.IsChecked = p.ShowStoreName;
            ShowNameChk.IsChecked = p.ShowName;
            ShowPriceChk.IsChecked = p.ShowPrice;
            ShowUnitChk.IsChecked = p.ShowUnit;
            ShowPluChk.IsChecked = p.ShowPlu;
            ShowRackChk.IsChecked = p.ShowRackCode;
            ShowWholesaleChk.IsChecked = p.ShowWholesalePrice;
            TopInfoCombo.Visibility = _activeTemplate == "barcode_label" ? Visibility.Visible : Visibility.Collapsed;
            TopInfoCombo.SelectedIndex = p.LabelTopInfo?.ToLowerInvariant() switch
            {
                "nama" => 1,
                "barcode2" => 2,
                "none" => 3,
                _ => 0
            };
        }
        finally
        {
            _loadingProfile = false;
        }
    }

    private void ModeBar_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (PresetCombo is null || sender.SelectedItem?.Tag is not string tag) return;
        _activeTemplate = tag;
        ApplyProfile(tag == "barcode_label" ? _settings.BarcodeLabelProfile : _settings.PriceTagProfile);
        UpdateSummary();
    }

    private void PresetCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingProfile || WidthBox is null || PresetCombo.SelectedItem is not LabelPresetOption preset || preset.Code == "custom")
            return;
        _loadingProfile = true;
        try
        {
            WidthBox.Value = preset.WidthMm;
            HeightBox.Value = preset.HeightMm;
            ColsBox.Value = preset.Columns;
            GapHBox.Value = preset.GapHMm;
        }
        finally { _loadingProfile = false; }
        UpdateSummary();
    }

    private void CopyMode_Changed(object sender, RoutedEventArgs e)
    {
        if (UniformRadio is null || UniformCopiesBox is null || PerItemPanel is null) return;
        bool uniform = UniformRadio.IsChecked == true;
        UniformCopiesBox.Visibility = uniform ? Visibility.Visible : Visibility.Collapsed;
        PerItemPanel.Visibility = uniform ? Visibility.Collapsed : Visibility.Visible;
        UpdateSummary();
    }

    private void Spec_Changed(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdateSummary();
    private void RowCopy_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => UpdateSummary();

    private void UpdateSummary()
    {
        if (SummaryText is null || PresetCombo is null || UniformRadio is null || UniformCopiesBox is null || ColsBox is null) return;
        int totalLabels = UniformRadio.IsChecked == true
            ? _rows.Count * Math.Max(1, (int)(double.IsNaN(UniformCopiesBox.Value) ? 1 : UniformCopiesBox.Value))
            : _rows.Sum(r => Math.Max(1, (int)(double.IsNaN(r.Copies) ? 1 : r.Copies)));
        int cols = Math.Max(1, (int)(double.IsNaN(ColsBox.Value) ? 1 : ColsBox.Value));
        var modeName = _activeTemplate switch
        {
            "barcode_label" => "Label Barcode",
            "pricetag_compact" => "Price Tag Ringkas",
            "pricetag_promo" => "Price Tag Promo",
            _ => "Price Tag Normal"
        };
        int pages = (int)Math.Ceiling((double)totalLabels / cols);
        SummaryText.Text = $"{modeName} · Total {totalLabels:N0} label ({pages:N0} baris/grid)";
    }

    private BarcodePdfRequest BuildRequest()
    {
        var preset = PresetCombo.SelectedItem as LabelPresetOption;
        bool uniform = UniformRadio.IsChecked == true;
        int uniCopies = Math.Clamp((int)(double.IsNaN(UniformCopiesBox.Value) ? 1 : UniformCopiesBox.Value), 1, 500);
        var items = _rows.Select(r => new BarcodePdfItemRequest
        {
            KodeBarang = r.KodeBarang,
            Copies = uniform ? uniCopies : Math.Clamp((int)(double.IsNaN(r.Copies) ? 1 : r.Copies), 1, 500)
        }).ToList();

        return new BarcodePdfRequest
        {
            Items = items,
            PaperMode = preset?.PaperMode ?? "roll",
            Preset = preset?.Code ?? "custom",
            Template = _activeTemplate,
            LabelWidthMm = (float)Math.Clamp(double.IsNaN(WidthBox.Value) ? 50 : WidthBox.Value, 15, 210),
            LabelHeightMm = (float)Math.Clamp(double.IsNaN(HeightBox.Value) ? 30 : HeightBox.Value, 10, 297),
            Columns = Math.Clamp((int)(double.IsNaN(ColsBox.Value) ? 1 : ColsBox.Value), 1, 6),
            HorizontalGapMm = (float)Math.Clamp(double.IsNaN(GapHBox.Value) ? 0 : GapHBox.Value, 0, 20),
            VerticalGapMm = preset?.GapVMm ?? 0f,
            PageMarginLeftMm = preset?.MarginLeftMm ?? 1.5f,
            PageMarginTopMm = preset?.MarginTopMm ?? 0f,
            StoreName = _settings.StoreName,
            ShowStoreName = ShowStoreChk.IsChecked == true,
            ShowName = ShowNameChk.IsChecked == true,
            ShowPrice = ShowPriceChk.IsChecked == true,
            ShowUnit = ShowUnitChk.IsChecked == true,
            ShowPlu = ShowPluChk.IsChecked == true,
            ShowRackCode = ShowRackChk.IsChecked == true,
            ShowWholesalePrice = ShowWholesaleChk.IsChecked == true,
            CodeSource = (CodeSourceCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "barcode",
            LabelTopInfo = (TopInfoCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "alias"
        };
    }

    private async Task<string?> GenerateTempPdfAsync()
    {
        PreviewSaveBtn.IsEnabled = false;
        PrintDirectBtn.IsEnabled = false;
        StatusText.Text = "Membuat dokumen PDF...";
        try
        {
            var res = await _apiClient.DownloadBarcodePdfAsync(BuildRequest());
            if (!res.Success || res.Data is null || res.Data.Length == 0)
            {
                StatusText.Text = res.Error ?? "Gagal membuat PDF.";
                return null;
            }
            var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"{_activeTemplate}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
            await File.WriteAllBytesAsync(file, res.Data);
            return file;
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Gagal membuat PDF: {ex.Message}";
            return null;
        }
        finally
        {
            PreviewSaveBtn.IsEnabled = true;
            PrintDirectBtn.IsEnabled = true;
        }
    }

    private async void PreviewPdf_Click(object sender, RoutedEventArgs e)
    {
        var file = await GenerateTempPdfAsync();
        if (file is null) return;
        PrinterPrintHelper.OpenPdf(file);
        StatusText.Text = $"PDF dibuka: {Path.GetFileName(file)}";
    }

    private async void PrintDirect_Click(object sender, RoutedEventArgs e)
    {
        var printer = PrinterCombo.SelectedItem as string;
        string protoTag = (ProtocolCombo.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "pdf";

        if (protoTag is "tspl" or "zpl")
        {
            PrintDirectBtn.IsEnabled = false;
            try
            {
                bool uniform = UniformRadio.IsChecked == true;
                int uniCopies = Math.Clamp((int)(double.IsNaN(UniformCopiesBox.Value) ? 1 : UniformCopiesBox.Value), 1, 500);
                var labelItems = _rows.Select(r =>
                {
                    _itemLookup.TryGetValue(r.KodeBarang, out var dto);
                    int copies = uniform ? uniCopies : Math.Clamp((int)(double.IsNaN(r.Copies) ? 1 : r.Copies), 1, 500);
                    string code = string.IsNullOrWhiteSpace(dto?.Barcode) ? r.KodeBarang : dto.Barcode;
                    return new PrintLabelItem(r.KodeBarang, code, r.NamaBarang, dto?.HrgJual ?? 0m, dto?.Satuan ?? "PCS", dto?.KodeRak ?? "", copies);
                }).ToList();

                var svc = new SimposPrintService();
                var prof = svc.Config.Label.Clone();
                prof.Name = printer ?? prof.Name;
                prof.LabelProtocol = protoTag == "zpl" ? LabelProtocol.Zpl : LabelProtocol.Tspl;
                prof.LabelWidthMm = (float)Math.Clamp(double.IsNaN(WidthBox.Value) ? 50 : WidthBox.Value, 15, 210);
                prof.LabelHeightMm = (float)Math.Clamp(double.IsNaN(HeightBox.Value) ? 30 : HeightBox.Value, 10, 297);
                prof.LabelColumns = Math.Clamp((int)(double.IsNaN(ColsBox.Value) ? 1 : ColsBox.Value), 1, 6);
                prof.LabelGapHMm = (float)Math.Clamp(double.IsNaN(GapHBox.Value) ? 0 : GapHBox.Value, 0, 20);
                prof.LabelGapVMm = (PresetCombo.SelectedItem as LabelPresetOption)?.GapVMm ?? 2f;

                var builder = prof.LabelProtocol == LabelProtocol.Zpl
                    ? (Simpos.Printing.Builders.ILabelCommandBuilder)new Simpos.Printing.Builders.ZplLabelBuilder()
                    : new Simpos.Printing.Builders.TsplLabelBuilder();
                var raw = builder.Build(labelItems, prof);
                var (ok, rawErr) = await Simpos.Printing.Transports.RawTransports.SendAsync(prof, raw, "Label Barcode");
                StatusText.Text = ok
                    ? $"RAW {protoTag.ToUpperInvariant()} terkirim ke {prof.GetTargetDisplay()}."
                    : (rawErr ?? "Gagal mengirim perintah RAW label.");
            }
            finally
            {
                PrintDirectBtn.IsEnabled = true;
            }
            return;
        }

        var file = await GenerateTempPdfAsync();
        if (file is null) return;
        var bytes = await File.ReadAllBytesAsync(file);
        var (sent, err) = await PrinterPrintHelper.PrintPdfBytesSilentAsync(bytes, Path.GetFileNameWithoutExtension(file), printer);
        StatusText.Text = sent
            ? $"Terkirim ke printer {(string.IsNullOrWhiteSpace(printer) ? "default Windows" : printer)}."
            : err;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Hide();
}

