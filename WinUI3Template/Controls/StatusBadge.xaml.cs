using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Converters;
using WinUI3Template.Helpers;

namespace WinUI3Template.Controls;

public sealed partial class StatusBadge : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(StatusBadge),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty CompactProperty =
        DependencyProperty.Register(nameof(Compact), typeof(bool), typeof(StatusBadge),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public bool Compact
    {
        get => (bool)GetValue(CompactProperty);
        set => SetValue(CompactProperty, value);
    }

    public StatusBadge()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => UpdateVisuals();
    }

    private void Control_Loaded(object sender, RoutedEventArgs e) => UpdateVisuals();

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is StatusBadge badge)
            badge.UpdateVisuals();
    }

    private void UpdateVisuals()
    {
        if (PillBorder is null || PillText is null) return;

        var label = Text ?? string.Empty;
        PillText.Text = label;
        PillBorder.Padding = Compact ? new Thickness(6, 1, 6, 1) : new Thickness(8, 3, 8, 3);
        PillBorder.CornerRadius = Compact ? new CornerRadius(8) : new CornerRadius(10);
        PillText.FontSize = Compact ? 10 : 11;

        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        PillBorder.Background = StatusBrushHelper.ResolveBrush(label, isBackground: true, theme);
        PillText.Foreground = StatusBrushHelper.ResolveBrush(label, isBackground: false, theme);
    }
}

