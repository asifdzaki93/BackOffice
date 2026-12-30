using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace BackOffice.Controls;

public sealed partial class KpiCard : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(KpiCard), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty ValueTextProperty =
        DependencyProperty.Register(nameof(ValueText), typeof(string), typeof(KpiCard), new PropertyMetadata("0"));
    public static readonly DependencyProperty BadgeTextProperty =
        DependencyProperty.Register(nameof(BadgeText), typeof(string), typeof(KpiCard), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty FooterTextProperty =
        DependencyProperty.Register(nameof(FooterText), typeof(string), typeof(KpiCard), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty ProgressValueProperty =
        DependencyProperty.Register(nameof(ProgressValue), typeof(double), typeof(KpiCard), new PropertyMetadata(0d));
    public static readonly DependencyProperty ShowProgressProperty =
        DependencyProperty.Register(nameof(ShowProgress), typeof(bool), typeof(KpiCard), new PropertyMetadata(false));
    public static readonly DependencyProperty IsLoadingProperty =
        DependencyProperty.Register(nameof(IsLoading), typeof(bool), typeof(KpiCard), new PropertyMetadata(false));
    public static readonly DependencyProperty IconGlyphProperty =
        DependencyProperty.Register(nameof(IconGlyph), typeof(string), typeof(KpiCard), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty AccentToneProperty =
        DependencyProperty.Register(nameof(AccentTone), typeof(string), typeof(KpiCard), new PropertyMetadata("Blue", OnVisualPropertyChanged));
    public static readonly DependencyProperty UseGlassSurfaceProperty =
        DependencyProperty.Register(nameof(UseGlassSurface), typeof(bool), typeof(KpiCard), new PropertyMetadata(false, OnVisualPropertyChanged));

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string ValueText { get => (string)GetValue(ValueTextProperty); set => SetValue(ValueTextProperty, value); }
    public string BadgeText { get => (string)GetValue(BadgeTextProperty); set => SetValue(BadgeTextProperty, value); }
    public string FooterText { get => (string)GetValue(FooterTextProperty); set => SetValue(FooterTextProperty, value); }
    public double ProgressValue { get => (double)GetValue(ProgressValueProperty); set => SetValue(ProgressValueProperty, value); }
    public bool ShowProgress { get => (bool)GetValue(ShowProgressProperty); set => SetValue(ShowProgressProperty, value); }
    public bool IsLoading { get => (bool)GetValue(IsLoadingProperty); set => SetValue(IsLoadingProperty, value); }
    public string IconGlyph { get => (string)GetValue(IconGlyphProperty); set => SetValue(IconGlyphProperty, value); }
    public string AccentTone { get => (string)GetValue(AccentToneProperty); set => SetValue(AccentToneProperty, value); }
    public bool UseGlassSurface { get => (bool)GetValue(UseGlassSurfaceProperty); set => SetValue(UseGlassSurfaceProperty, value); }

    public KpiCard() => InitializeComponent();

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is KpiCard card)
            card.ApplyVisualTokens();
    }

    private void OnLoaded(object sender, RoutedEventArgs e) => ApplyVisualTokens();

    private void OnActualThemeChanged(FrameworkElement sender, object args) => ApplyVisualTokens();

    private void ApplyVisualTokens()
    {
        if (RootBorder is null || IconBadgeBorder is null || IconBadgeGlyph is null)
            return;

        if (UseGlassSurface)
        {
            if (TryGetBrush("GlassCardSurfaceBrush") is { } glassBg)
                RootBorder.Background = glassBg;
            if (TryGetBrush("GlassCardBorderBrush") is { } glassBorder)
                RootBorder.BorderBrush = glassBorder;
        }
        else
        {
            if (TryGetBrush("CardBackgroundFillColorDefaultBrush") is { } cardBg)
                RootBorder.Background = cardBg;
            if (TryGetBrush("CardStrokeColorDefaultBrush") is { } cardBorder)
                RootBorder.BorderBrush = cardBorder;
        }

        var (bgKey, fgKey) = (AccentTone ?? "Blue").ToLowerInvariant() switch
        {
            "emerald" or "green" => ("AccentEmeraldBgBrush", "AccentEmeraldFgBrush"),
            "amber" or "orange" => ("AccentAmberBgBrush", "AccentAmberFgBrush"),
            "purple" or "violet" => ("AccentPurpleBgBrush", "AccentPurpleFgBrush"),
            "cyan" or "teal" => ("AccentCyanBgBrush", "AccentCyanFgBrush"),
            _ => ("AccentBlueBgBrush", "AccentBlueFgBrush")
        };

        if (TryGetBrush(bgKey) is { } badgeBg)
            IconBadgeBorder.Background = badgeBg;
        if (TryGetBrush(fgKey) is { } badgeFg)
            IconBadgeGlyph.Foreground = badgeFg;
    }

    private Brush? TryGetBrush(string key)
    {
        if (Application.Current?.Resources is not { } res)
            return null;

        var themeKey = ActualTheme == ElementTheme.Dark ? "Dark" : "Light";
        if (TryGetFromThemeDictionary(res, themeKey, key) is { } themed)
            return themed;

        if (res.TryGetValue(key, out var val) && val is Brush brush)
            return brush;
        return null;
    }

    private static Brush? TryGetFromThemeDictionary(ResourceDictionary dict, string themeKey, string key)
    {
        if (dict.ThemeDictionaries.TryGetValue(themeKey, out var tdObj)
            && tdObj is ResourceDictionary td
            && td.TryGetValue(key, out var val)
            && val is Brush brush)
        {
            return brush;
        }

        foreach (var merged in dict.MergedDictionaries)
        {
            if (TryGetFromThemeDictionary(merged, themeKey, key) is { } found)
                return found;
        }

        return null;
    }
}
