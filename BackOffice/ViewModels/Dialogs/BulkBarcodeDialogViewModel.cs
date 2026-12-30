using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Helpers;
using BackOffice.Infrastructure.Api;
using BackOffice.Infrastructure.Api.Models;
using BackOffice.Infrastructure.Models;
using Simpos.Printing;
using Simpos.Printing.Builders;
using Simpos.Printing.Models;
using Simpos.Printing.Transports;

namespace BackOffice.ViewModels.Dialogs;

public partial class BarcodeCopyRow : ObservableObject
{
    public string KodeBarang { get; init; } = string.Empty;
    public string NamaBarang { get; init; } = string.Empty;

    [ObservableProperty]
    private double _copies = 1;
}

public partial class BulkBarcodeDialogViewModel : ObservableObject
{
    private readonly IKasirApiClient _apiClient;
    private readonly BarcodePrinterSettings _settings;
    private readonly Dictionary<string, ItemDto> _itemLookup = new(StringComparer.OrdinalIgnoreCase);
    private bool _loadingProfile;

    public ObservableCollection<BarcodeCopyRow> Rows { get; } = [];
    public IReadOnlyList<LabelPresetOption> Presets => BarcodePrinterSettings.AllPresets;
    public ObservableCollection<string> Printers { get; } = [];

    [ObservableProperty] private string _subtitleText = string.Empty;
    [ObservableProperty] private string _activeTemplate = "pricetag_normal";
    [ObservableProperty] private LabelPresetOption? _selectedPreset;
    [ObservableProperty] private string _selectedPrinter = string.Empty;
    [ObservableProperty] private int _protocolIndex;
    [ObservableProperty] private double _labelWidthMm = 50;
    [ObservableProperty] private double _labelHeightMm = 30;
    [ObservableProperty] private double _columns = 1;
    [ObservableProperty] private double _horizontalGapMm;
    [ObservableProperty] private int _codeSourceIndex;
    [ObservableProperty] private int _topInfoIndex;
    [ObservableProperty] private bool _showTopInfo;
    [ObservableProperty] private bool _showStoreName;
    [ObservableProperty] private bool _showName = true;
    [ObservableProperty] private bool _showPrice = true;
    [ObservableProperty] private bool _showUnit = true;
    [ObservableProperty] private bool _showPlu = true;
    [ObservableProperty] private bool _showRackCode;
    [ObservableProperty] private bool _showWholesalePrice;
    [ObservableProperty] private bool _isUniformCopies = true;
    [ObservableProperty] private double _uniformCopies = 1;
    [ObservableProperty] private string _summaryText = "Total: 0 label";
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private bool _isBusy;

    public bool IsPerItemCopies => !IsUniformCopies;
    public bool IsNotBusy => !IsBusy;

    partial void OnIsBusyChanged(bool value) => OnPropertyChanged(nameof(IsNotBusy));

    public BulkBarcodeDialogViewModel(IKasirApiClient apiClient, IEnumerable<ItemDto> items, string initialTemplate = "pricetag_normal")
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

        foreach (var item in items)
        {
            _itemLookup[item.KodeBarang] = item;
            var row = new BarcodeCopyRow
            {
                KodeBarang = item.KodeBarang,
                NamaBarang = item.NamaBarang,
                Copies = 1
            };
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(BarcodeCopyRow.Copies))
                    UpdateSummary();
            };
            Rows.Add(row);
        }

        Printers.Add(string.Empty);
        foreach (var p in PrinterPrintHelper.GetInstalledPrinters())
            Printers.Add(p);

        var sharedCfg = new SimposPrintService().Config.Label;
        ProtocolIndex = sharedCfg.LabelProtocol switch
        {
            LabelProtocol.Tspl => 1,
            LabelProtocol.Zpl => 2,
            _ => 0
        };

        SubtitleText = $"{Rows.Count} barang dipilih · nama toko otomatis dari SETING.NAMA_PERUSAHAAN bila dikosongkan";
        ApplyProfile(_activeTemplate == "barcode_label" ? _settings.BarcodeLabelProfile : _settings.PriceTagProfile);
        UpdateSummary();
    }

    partial void OnIsUniformCopiesChanged(bool value)
    {
        OnPropertyChanged(nameof(IsPerItemCopies));
        UpdateSummary();
    }

    partial void OnUniformCopiesChanged(double value) => UpdateSummary();
    partial void OnColumnsChanged(double value) => UpdateSummary();

    partial void OnSelectedPresetChanged(LabelPresetOption? value)
    {
        if (_loadingProfile || value is null || value.Code == "custom")
            return;
        _loadingProfile = true;
        try
        {
            LabelWidthMm = value.WidthMm;
            LabelHeightMm = value.HeightMm;
            Columns = value.Columns;
            HorizontalGapMm = value.GapHMm;
        }
        finally
        {
            _loadingProfile = false;
        }
        UpdateSummary();
    }

    public void SelectTemplate(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return;
        ActiveTemplate = tag;
        ApplyProfile(tag == "barcode_label" ? _settings.BarcodeLabelProfile : _settings.PriceTagProfile);
        UpdateSummary();
    }

    private void ApplyProfile(BarcodeLabelProfile p)
    {
        _loadingProfile = true;
        try
        {
            SelectedPreset = Presets.FirstOrDefault(x => x.Code == p.Preset) ?? Presets[0];
            SelectedPrinter = p.PrinterName ?? string.Empty;
            LabelWidthMm = p.LabelWidthMm;
            LabelHeightMm = p.LabelHeightMm;
            Columns = p.Columns;
            HorizontalGapMm = p.HorizontalGapMm;
            CodeSourceIndex = string.Equals(p.CodeSource, "plu", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            ShowStoreName = p.ShowStoreName;
            ShowName = p.ShowName;
            ShowPrice = p.ShowPrice;
            ShowUnit = p.ShowUnit;
            ShowPlu = p.ShowPlu;
            ShowRackCode = p.ShowRackCode;
            ShowWholesalePrice = p.ShowWholesalePrice;
            ShowTopInfo = ActiveTemplate == "barcode_label";
            TopInfoIndex = p.LabelTopInfo?.ToLowerInvariant() switch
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

    public void UpdateSummary()
    {
        int totalLabels = IsUniformCopies
            ? Rows.Count * Math.Max(1, (int)(double.IsNaN(UniformCopies) ? 1 : UniformCopies))
            : Rows.Sum(r => Math.Max(1, (int)(double.IsNaN(r.Copies) ? 1 : r.Copies)));
        int cols = Math.Max(1, (int)(double.IsNaN(Columns) ? 1 : Columns));
        var modeName = ActiveTemplate switch
        {
            "barcode_label" => "Label Barcode",
            "pricetag_compact" => "Price Tag Ringkas",
            "pricetag_promo" => "Price Tag Promo",
            _ => "Price Tag Normal"
        };
        int pages = (int)Math.Ceiling((double)totalLabels / cols);
        SummaryText = $"{modeName} · Total {totalLabels:N0} label ({pages:N0} baris/grid)";
    }

    public BarcodePdfRequest BuildRequest()
    {
        var preset = SelectedPreset;
        int uniCopies = Math.Clamp((int)(double.IsNaN(UniformCopies) ? 1 : UniformCopies), 1, 500);
        var items = Rows.Select(r => new BarcodePdfItemRequest
        {
            KodeBarang = r.KodeBarang,
            Copies = IsUniformCopies ? uniCopies : Math.Clamp((int)(double.IsNaN(r.Copies) ? 1 : r.Copies), 1, 500)
        }).ToList();

        string topInfo = TopInfoIndex switch
        {
            1 => "nama",
            2 => "barcode2",
            3 => "none",
            _ => "alias"
        };

        return new BarcodePdfRequest
        {
            Items = items,
            PaperMode = preset?.PaperMode ?? "roll",
            Preset = preset?.Code ?? "custom",
            Template = ActiveTemplate,
            LabelWidthMm = (float)Math.Clamp(double.IsNaN(LabelWidthMm) ? 50 : LabelWidthMm, 15, 210),
            LabelHeightMm = (float)Math.Clamp(double.IsNaN(LabelHeightMm) ? 30 : LabelHeightMm, 10, 297),
            Columns = Math.Clamp((int)(double.IsNaN(Columns) ? 1 : Columns), 1, 6),
            HorizontalGapMm = (float)Math.Clamp(double.IsNaN(HorizontalGapMm) ? 0 : HorizontalGapMm, 0, 20),
            VerticalGapMm = preset?.GapVMm ?? 0f,
            PageMarginLeftMm = preset?.MarginLeftMm ?? 1.5f,
            PageMarginTopMm = preset?.MarginTopMm ?? 0f,
            StoreName = _settings.StoreName,
            ShowStoreName = ShowStoreName,
            ShowName = ShowName,
            ShowPrice = ShowPrice,
            ShowUnit = ShowUnit,
            ShowPlu = ShowPlu,
            ShowRackCode = ShowRackCode,
            ShowWholesalePrice = ShowWholesalePrice,
            CodeSource = CodeSourceIndex == 1 ? "plu" : "barcode",
            LabelTopInfo = topInfo
        };
    }

    private async Task<string?> GenerateTempPdfAsync()
    {
        StatusText = "Membuat dokumen PDF...";
        var res = await _apiClient.DownloadBarcodePdfAsync(BuildRequest());
        if (!res.Success || res.Data is null || res.Data.Length == 0)
        {
            StatusText = res.Error ?? "Gagal membuat PDF.";
            return null;
        }
        var dir = Path.Combine(Path.GetTempPath(), "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{ActiveTemplate}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf");
        await File.WriteAllBytesAsync(file, res.Data);
        return file;
    }

    [RelayCommand]
    public async Task PreviewPdfAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var file = await GenerateTempPdfAsync();
            if (file is null) return;
            var profile = ActiveTemplate.Contains("a4", StringComparison.OrdinalIgnoreCase)
                ? BackOffice.Contracts.Services.PdfPrintProfile.DocumentA4
                : BackOffice.Contracts.Services.PdfPrintProfile.BarcodeLabel;
            var viewer = CommunityToolkit.Mvvm.DependencyInjection.Ioc.Default.GetService<BackOffice.Contracts.Services.IPdfViewerService>();
            if (viewer is not null)
                await viewer.OpenPdfFileAsync(file, $"Label · {ActiveTemplate}", profile);
            StatusText = $"Pratinjau PDF dibuka: {Path.GetFileName(file)}";
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BulkBarcodeDialogViewModel.PreviewPdfAsync failed");
            StatusText = $"Gagal membuat PDF: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task PrintDirectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            var printer = SelectedPrinter;
            if (ProtocolIndex is 1 or 2)
            {
                string protoName = ProtocolIndex == 2 ? "ZPL" : "TSPL";
                int uniCopies = Math.Clamp((int)(double.IsNaN(UniformCopies) ? 1 : UniformCopies), 1, 500);
                var labelItems = Rows.Select(r =>
                {
                    _itemLookup.TryGetValue(r.KodeBarang, out var dto);
                    int copies = IsUniformCopies ? uniCopies : Math.Clamp((int)(double.IsNaN(r.Copies) ? 1 : r.Copies), 1, 500);
                    string code = string.IsNullOrWhiteSpace(dto?.Barcode) ? r.KodeBarang : dto.Barcode;
                    return new PrintLabelItem(r.KodeBarang, code, r.NamaBarang, dto?.HrgJual ?? 0m, dto?.Satuan ?? "PCS", dto?.KodeRak ?? "", copies);
                }).ToList();

                var svc = new SimposPrintService();
                var prof = svc.Config.Label.Clone();
                prof.Name = printer ?? prof.Name;
                prof.LabelProtocol = ProtocolIndex == 2 ? LabelProtocol.Zpl : LabelProtocol.Tspl;
                prof.LabelWidthMm = (float)Math.Clamp(double.IsNaN(LabelWidthMm) ? 50 : LabelWidthMm, 15, 210);
                prof.LabelHeightMm = (float)Math.Clamp(double.IsNaN(LabelHeightMm) ? 30 : LabelHeightMm, 10, 297);
                prof.LabelColumns = Math.Clamp((int)(double.IsNaN(Columns) ? 1 : Columns), 1, 6);
                prof.LabelGapHMm = (float)Math.Clamp(double.IsNaN(HorizontalGapMm) ? 0 : HorizontalGapMm, 0, 20);
                prof.LabelGapVMm = SelectedPreset?.GapVMm ?? 2f;

                ILabelCommandBuilder builder = prof.LabelProtocol == LabelProtocol.Zpl
                    ? new ZplLabelBuilder()
                    : new TsplLabelBuilder();
                var raw = builder.Build(labelItems, prof);
                var (ok, rawErr) = await RawTransports.SendAsync(prof, raw, "Label Barcode");
                StatusText = ok
                    ? $"RAW {protoName} terkirim ke {prof.GetTargetDisplay()}."
                    : (rawErr ?? "Gagal mengirim perintah RAW label.");
                return;
            }

            var file = await GenerateTempPdfAsync();
            if (file is null) return;
            var bytes = await File.ReadAllBytesAsync(file);
            var (sent, err) = await PrinterPrintHelper.PrintPdfBytesSilentAsync(bytes, Path.GetFileNameWithoutExtension(file), printer);
            StatusText = sent
                ? $"Terkirim ke printer {(string.IsNullOrWhiteSpace(printer) ? "default Windows" : printer)}."
                : (err ?? "Gagal mencetak PDF.");
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "BulkBarcodeDialogViewModel.PrintDirectAsync failed");
            StatusText = $"Gagal mencetak label: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
