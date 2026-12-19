using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace WinUI3Template.Helpers;

/// <summary>
/// Resolves ThemeDictionaries brushes accurately against the active ElementTheme
/// instead of Application.Current.Resources.TryGetValue (which ignores ActualTheme).
/// </summary>
public static class ThemeBrushHelper
{
    public static ElementTheme GetEffectiveTheme(FrameworkElement? element = null)
    {
        if (element is not null && element.ActualTheme is ElementTheme.Light or ElementTheme.Dark)
            return element.ActualTheme;

        if (App.MainWindow?.Content is FrameworkElement root && root.ActualTheme is ElementTheme.Light or ElementTheme.Dark)
            return root.ActualTheme;

        return Microsoft.UI.Xaml.Application.Current?.RequestedTheme == ApplicationTheme.Dark
            ? ElementTheme.Dark
            : ElementTheme.Light;
    }

    public static Brush ResolveBrush(string key, ElementTheme theme)
    {
        var effective = theme is ElementTheme.Light or ElementTheme.Dark ? theme : GetEffectiveTheme();
        var themeKey = effective == ElementTheme.Dark ? "Dark" : "Light";

        var resources = Microsoft.UI.Xaml.Application.Current?.Resources;
        if (resources is not null && TryLookupInDictionary(resources, key, themeKey, out var value) && value is Brush brush)
            return brush;

        return new SolidColorBrush(Colors.Transparent);
    }

    public static SolidColorBrush ResolveSolidColorBrush(string key, ElementTheme theme)
    {
        if (ResolveBrush(key, theme) is SolidColorBrush scb)
            return scb;

        return new SolidColorBrush(Colors.Transparent);
    }

    private static bool TryLookupInDictionary(ResourceDictionary dict, string key, string themeKey, out object? value)
    {
        // Search ThemeDictionaries in current dictionary first (exact active theme, then Default)
        if (dict.ThemeDictionaries.Count > 0)
        {
            if (dict.ThemeDictionaries.TryGetValue(themeKey, out var tdObj) &&
                tdObj is ResourceDictionary td &&
                td.TryGetValue(key, out value))
                return true;

            if (dict.ThemeDictionaries.TryGetValue("Default", out var defObj) &&
                defObj is ResourceDictionary defTd &&
                defTd.TryGetValue(key, out value))
                return true;
        }

        // Search MergedDictionaries in reverse precedence order (last added wins)
        for (int i = dict.MergedDictionaries.Count - 1; i >= 0; i--)
        {
            if (TryLookupInDictionary(dict.MergedDictionaries[i], key, themeKey, out value))
                return true;
        }

        // Finally direct top-level entries
        return dict.TryGetValue(key, out value);
    }
}

