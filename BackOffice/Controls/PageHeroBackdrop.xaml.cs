using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Media;

namespace BackOffice.Controls;

public sealed partial class PageHeroBackdrop : UserControl
{
    public static readonly DependencyProperty DarkSourceProperty =
        DependencyProperty.Register(nameof(DarkSource), typeof(string), typeof(PageHeroBackdrop), new PropertyMetadata(string.Empty, OnSourceChanged));

    public static readonly DependencyProperty LightSourceProperty =
        DependencyProperty.Register(nameof(LightSource), typeof(string), typeof(PageHeroBackdrop), new PropertyMetadata(string.Empty, OnSourceChanged));

    public static readonly DependencyProperty HeroHeightProperty =
        DependencyProperty.Register(nameof(HeroHeight), typeof(double), typeof(PageHeroBackdrop), new PropertyMetadata(195d));

    public string DarkSource
    {
        get => (string)GetValue(DarkSourceProperty);
        set => SetValue(DarkSourceProperty, value);
    }

    public string LightSource
    {
        get => (string)GetValue(LightSourceProperty);
        set => SetValue(LightSourceProperty, value);
    }

    public double HeroHeight
    {
        get => (double)GetValue(HeroHeightProperty);
        set => SetValue(HeroHeightProperty, value);
    }

    private Compositor? _compositor;
    private SpriteVisual? _spriteVisual;
    private CompositionMaskBrush? _maskBrush;
    private CompositionSurfaceBrush? _surfaceBrush;
    private LoadedImageSurface? _loadedSurface;
    private string? _lastAppliedUri;

    public PageHeroBackdrop() => InitializeComponent();

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is PageHeroBackdrop control)
            control.UpdateImageForTheme();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnsureCompositionVisual();
        UpdateHeroMarginForWindowWidth();
        UpdateImageForTheme();
        UpdateVisualSize();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_surfaceBrush is not null)
            _surfaceBrush.Surface = null;
        DisposeLoadedSurface();
        _lastAppliedUri = null;
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        if (_compositor is not null)
            UpdateImageForTheme();
    }

    private void HeroHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateHeroMarginForWindowWidth();
        UpdateVisualSize();
    }

    private void UpdateHeroMarginForWindowWidth()
    {
        if (HeroBorder is null)
            return;

        var width = XamlRoot?.Size.Width ?? 1280;
        HeroBorder.Margin = width < 900
            ? new Thickness(-14, -10, -14, 0)
            : new Thickness(-24, -12, -24, 0);
    }

    private void EnsureCompositionVisual()
    {
        if (_compositor is not null || HeroHost is null)
            return;

        _compositor = ElementCompositionPreview.GetElementVisual(HeroHost).Compositor;

        var gradientBrush = _compositor.CreateLinearGradientBrush();
        gradientBrush.MappingMode = CompositionMappingMode.Relative;
        gradientBrush.StartPoint = new Vector2(0f, 0f);
        gradientBrush.EndPoint = new Vector2(0f, 1f);
        gradientBrush.ColorStops.Add(_compositor.CreateColorGradientStop(0.00f, global::Windows.UI.Color.FromArgb(255, 255, 255, 255)));
        gradientBrush.ColorStops.Add(_compositor.CreateColorGradientStop(0.38f, global::Windows.UI.Color.FromArgb(255, 255, 255, 255)));
        gradientBrush.ColorStops.Add(_compositor.CreateColorGradientStop(0.72f, global::Windows.UI.Color.FromArgb(95, 255, 255, 255)));
        gradientBrush.ColorStops.Add(_compositor.CreateColorGradientStop(1.00f, global::Windows.UI.Color.FromArgb(0, 255, 255, 255)));

        _surfaceBrush = _compositor.CreateSurfaceBrush();
        _surfaceBrush.Stretch = CompositionStretch.UniformToFill;
        _surfaceBrush.HorizontalAlignmentRatio = 1.0f;
        _surfaceBrush.VerticalAlignmentRatio = 0.0f;

        _maskBrush = _compositor.CreateMaskBrush();
        _maskBrush.Source = _surfaceBrush;
        _maskBrush.Mask = gradientBrush;

        _spriteVisual = _compositor.CreateSpriteVisual();
        _spriteVisual.Opacity = 0.92f;
        _spriteVisual.Brush = _maskBrush;

        ElementCompositionPreview.SetElementChildVisual(HeroHost, _spriteVisual);
    }

    private void UpdateVisualSize()
    {
        if (_spriteVisual is not null && HeroHost is not null)
            _spriteVisual.Size = new Vector2((float)HeroHost.ActualWidth, (float)HeroHost.ActualHeight);
    }

    private void UpdateImageForTheme()
    {
        if (_compositor is null || _surfaceBrush is null)
            return;

        var uri = ActualTheme == ElementTheme.Dark ? DarkSource : LightSource;
        if (string.IsNullOrWhiteSpace(uri))
            uri = string.IsNullOrWhiteSpace(DarkSource) ? LightSource : DarkSource;

        if (string.IsNullOrWhiteSpace(uri) || string.Equals(_lastAppliedUri, uri, StringComparison.Ordinal))
            return;

        try
        {
            var newSurface = LoadedImageSurface.StartLoadFromUri(new Uri(uri));
            _surfaceBrush.Surface = newSurface;
            DisposeLoadedSurface();
            _loadedSurface = newSurface;
            _lastAppliedUri = uri;
        }
        catch (UriFormatException)
        {
            // Ignore invalid URI at design time or partial property initialization.
        }
    }

    private void DisposeLoadedSurface()
    {
        if (_loadedSurface is not null)
        {
            var old = _loadedSurface;
            _loadedSurface = null;
            old.Dispose();
        }
    }
}
