using System.Text.Json;

namespace BackOffice.Infrastructure.Models;

public sealed record LabelPresetOption(
    string Code,
    string Label,
    string PaperMode, // a4 | roll
    float WidthMm,
    float HeightMm,
    int Columns,
    float GapHMm,
    float GapVMm,
    float MarginLeftMm,
    float MarginTopMm);

public sealed class BarcodeLabelProfile
{
    public string PrinterName { get; set; } = string.Empty;
    public string PaperMode { get; set; } = "a4";
    public string Preset { get; set; } = "a4_3x8";
    public string Template { get; set; } = "pricetag_normal"; // pricetag_normal | pricetag_compact | pricetag_promo | barcode_label
    public string LabelTopInfo { get; set; } = "nama"; // nama | alias | barcode2 | none
    public float LabelWidthMm { get; set; } = 70f;
    public float LabelHeightMm { get; set; } = 37f;
    public int Columns { get; set; } = 3;
    public float HorizontalGapMm { get; set; } = 0f;
    public float VerticalGapMm { get; set; } = 0f;
    public float PageMarginLeftMm { get; set; } = 0f;
    public float PageMarginTopMm { get; set; } = 0.5f;
    public bool ShowStoreName { get; set; } = true;
    public bool ShowName { get; set; } = true;
    public bool ShowPrice { get; set; } = true;
    public bool ShowUnit { get; set; } = true;
    public bool ShowPlu { get; set; } = true;
    public bool ShowRackCode { get; set; } = true;
    public bool ShowWholesalePrice { get; set; } = false;
    public string CodeSource { get; set; } = "barcode"; // barcode | plu

    public BarcodeLabelProfile Clone() => (BarcodeLabelProfile)MemberwiseClone();

    public void ApplyPreset(LabelPresetOption preset)
    {
        Preset = preset.Code;
        PaperMode = preset.PaperMode;
        LabelWidthMm = preset.WidthMm;
        LabelHeightMm = preset.HeightMm;
        Columns = preset.Columns;
        HorizontalGapMm = preset.GapHMm;
        VerticalGapMm = preset.GapVMm;
        PageMarginLeftMm = preset.MarginLeftMm;
        PageMarginTopMm = preset.MarginTopMm;
    }
}

public sealed class BarcodePrinterSettings
{
    public string StoreName { get; set; } = string.Empty; // kosong = otomatis dari SETING.NAMA_PERUSAHAAN
    public BarcodeLabelProfile PriceTagProfile { get; set; } = CreateDefaultPriceTagProfile();
    public BarcodeLabelProfile BarcodeLabelProfile { get; set; } = CreateDefaultBarcodeLabelProfile();

    public static BarcodeLabelProfile CreateDefaultPriceTagProfile() => new()
    {
        PrinterName = string.Empty,
        PaperMode = "a4",
        Preset = "a4_3x8",
        Template = "pricetag_normal",
        LabelTopInfo = "nama",
        LabelWidthMm = 70f,
        LabelHeightMm = 37f,
        Columns = 3,
        HorizontalGapMm = 0f,
        VerticalGapMm = 0f,
        PageMarginLeftMm = 0f,
        PageMarginTopMm = 0.5f,
        ShowStoreName = true,
        ShowName = true,
        ShowPrice = true,
        ShowUnit = true,
        ShowPlu = true,
        ShowRackCode = true,
        ShowWholesalePrice = false,
        CodeSource = "barcode"
    };

    public static BarcodeLabelProfile CreateDefaultBarcodeLabelProfile() => new()
    {
        PrinterName = string.Empty,
        PaperMode = "roll",
        Preset = "roll_3c_33x15",
        Template = "barcode_label",
        LabelTopInfo = "alias",
        LabelWidthMm = 33f,
        LabelHeightMm = 15f,
        Columns = 3,
        HorizontalGapMm = 2f,
        VerticalGapMm = 0f,
        PageMarginLeftMm = 1.5f,
        PageMarginTopMm = 0f,
        ShowStoreName = false,
        ShowName = true,
        ShowPrice = true,
        ShowUnit = false,
        ShowPlu = true,
        ShowRackCode = false,
        ShowWholesalePrice = false,
        CodeSource = "barcode"
    };

    public static IReadOnlyList<LabelPresetOption> AllPresets { get; } =
    [
        new("a4_3x8", "A4 3×8 (70×37 mm — Label Rak)", "a4", 70f, 37f, 3, 0f, 0f, 0f, 0.5f),
        new("a4_3x7", "A4 3×7 (70×42.4 mm — Label Rak Besar)", "a4", 70f, 42.4f, 3, 0f, 0f, 0f, 0f),
        new("a4_4x10", "A4 4×10 (52.5×29.7 mm — Stiker A4)", "a4", 52.5f, 29.7f, 4, 0f, 0f, 0f, 0f),
        new("roll_1c_58x40", "Thermal 1 Kolom · 58×40 mm", "roll", 58f, 40f, 1, 0f, 0f, 1.5f, 0f),
        new("roll_1c_50x30", "Thermal 1 Kolom · 50×30 mm", "roll", 50f, 30f, 1, 0f, 0f, 1.5f, 0f),
        new("roll_1c_40x30", "Thermal 1 Kolom · 40×30 mm", "roll", 40f, 30f, 1, 0f, 0f, 1.5f, 0f),
        new("roll_2c_40x30", "Thermal 2 Kolom · 40×30 mm (gap 2mm)", "roll", 40f, 30f, 2, 2f, 0f, 1.5f, 0f),
        new("roll_2c_35x22", "Thermal 2 Kolom · 35×22 mm (gap 2mm)", "roll", 35f, 22f, 2, 2f, 0f, 1.5f, 0f),
        new("roll_3c_33x15", "Thermal 3 Kolom · 33×15 mm (gap 2mm)", "roll", 33f, 15f, 3, 2f, 0f, 1.5f, 0f),
        new("custom", "Kustom (Atur mm manual)", "roll", 50f, 30f, 1, 2f, 0f, 1.5f, 0f)
    ];

    private static string GetSettingsPath()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "SIMPOSBackOffice");
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, "printer_settings.json");
    }

    public static BarcodePrinterSettings Load()
    {
        try
        {
            var path = GetSettingsPath();
            if (!File.Exists(path)) return new BarcodePrinterSettings();
            var json = File.ReadAllText(path);
            var loaded = JsonSerializer.Deserialize(json, BackOfficeJsonContext.Default.BarcodePrinterSettings);
            if (loaded is null) return new BarcodePrinterSettings();
            loaded.PriceTagProfile ??= CreateDefaultPriceTagProfile();
            loaded.BarcodeLabelProfile ??= CreateDefaultBarcodeLabelProfile();
            return loaded;
        }
        catch
        {
            return new BarcodePrinterSettings();
        }
    }

    public void Save()
    {
        var path = GetSettingsPath();
        var json = JsonSerializer.Serialize(this, BackOfficeJsonContext.Default.BarcodePrinterSettings);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, json);
        File.Move(tmp, path, overwrite: true);
    }
}

