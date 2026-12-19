using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using WinUI3Template.Helpers;

namespace WinUI3Template.Converters;

public sealed partial class StatusBgBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        StatusBrushHelper.ResolveBrush(value?.ToString(), isBackground: true);

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

public sealed partial class StatusFgBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        StatusBrushHelper.ResolveBrush(value?.ToString(), isBackground: false);

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotSupportedException();
}

internal static class StatusBrushHelper
{
    public static Brush ResolveBrush(string? status, bool isBackground, ElementTheme? themeOverride = null)
    {
        var s = (status ?? string.Empty).Trim().ToLowerInvariant();
        var prefix = s switch
        {
            "aktif" or "selesai" or "diterima" or "lunas" or "berhasil" or "aman" or "cash" or "tunai" or "terjual" or "jual" => "StatusSuccess",
            "order (po)" or "dikirim" or "piutang" or "menunggu kirim" or "kurang" or "over" or "melimpah" or "dead stock" or "retur" => "StatusWarning",
            "belum lunas" or "stok kritis" or "kritis" or "habis" or "minus" or "void" or "jatuh tempo" => "StatusDanger",
            "nonaktif" or "0 jual" or "belum terjual" => "StatusNeutral",
            _ => "StatusInfo"
        };

        var key = isBackground ? $"{prefix}BgBrush" : $"{prefix}FgBrush";
        var theme = themeOverride ?? ThemeBrushHelper.GetEffectiveTheme();
        return ThemeBrushHelper.ResolveBrush(key, theme);
    }
}
