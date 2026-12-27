using System.Text.Json.Serialization;

namespace BackOffice.Infrastructure.Models;

/// <summary>
/// Source-generated System.Text.Json context untuk kesiapan Native AOT / Trimming pada BackOffice.Infrastructure.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(BarcodePrinterSettings))]
[JsonSerializable(typeof(BarcodeLabelProfile))]
[JsonSerializable(typeof(LabelPresetOption))]
public sealed partial class BackOfficeJsonContext : JsonSerializerContext
{
}

