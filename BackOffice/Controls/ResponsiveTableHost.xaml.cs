using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Controls;

public sealed partial class ResponsiveTableHost : UserControl
{
    public static readonly DependencyProperty MinTableWidthProperty =
        DependencyProperty.Register(nameof(MinTableWidth), typeof(double), typeof(ResponsiveTableHost), new PropertyMetadata(740d, OnSizePropsChanged));

    public static readonly DependencyProperty RowSpacingProperty =
        DependencyProperty.Register(nameof(RowSpacing), typeof(double), typeof(ResponsiveTableHost), new PropertyMetadata(8d));

    public static readonly DependencyProperty HeaderContentProperty =
        DependencyProperty.Register(nameof(HeaderContent), typeof(object), typeof(ResponsiveTableHost), new PropertyMetadata(null));

    public static readonly DependencyProperty BodyContentProperty =
        DependencyProperty.Register(nameof(BodyContent), typeof(object), typeof(ResponsiveTableHost), new PropertyMetadata(null));

    public double MinTableWidth
    {
        get => (double)GetValue(MinTableWidthProperty);
        set => SetValue(MinTableWidthProperty, value);
    }

    public double RowSpacing
    {
        get => (double)GetValue(RowSpacingProperty);
        set => SetValue(RowSpacingProperty, value);
    }

    public object? HeaderContent
    {
        get => GetValue(HeaderContentProperty);
        set => SetValue(HeaderContentProperty, value);
    }

    public object? BodyContent
    {
        get => GetValue(BodyContentProperty);
        set => SetValue(BodyContentProperty, value);
    }

    public ResponsiveTableHost() => InitializeComponent();

    private static void OnSizePropsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ResponsiveTableHost host)
            host.UpdateInnerDimensions();
    }

    private void HorizontalScroller_SizeChanged(object sender, SizeChangedEventArgs e) => UpdateInnerDimensions();

    private void UpdateInnerDimensions()
    {
        if (HorizontalScroller is null || InnerTableGrid is null)
            return;

        var availW = Math.Floor(HorizontalScroller.ActualWidth);
        var availH = Math.Floor(HorizontalScroller.ActualHeight);

        if (availW > 0)
            InnerTableGrid.Width = Math.Max(availW, MinTableWidth);

        if (availH > 0)
            InnerTableGrid.Height = availH;
    }
}

