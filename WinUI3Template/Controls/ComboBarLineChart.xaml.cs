using System.Globalization;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace WinUI3Template.Controls;

public sealed class ComboPointItem
{
    public string Label { get; set; } = string.Empty;
    public decimal BarValue { get; set; }
    public decimal LineValue { get; set; }

    public ComboPointItem() { }
    public ComboPointItem(string label, decimal barValue, decimal lineValue)
    {
        Label = label;
        BarValue = barValue;
        LineValue = lineValue;
    }
}

public sealed partial class ComboBarLineChart : UserControl
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IList<ComboPointItem>), typeof(ComboBarLineChart),
            new PropertyMetadata(null, OnVisualPropertyChanged));

    public static readonly DependencyProperty PrimaryLabelProperty =
        DependencyProperty.Register(nameof(PrimaryLabel), typeof(string), typeof(ComboBarLineChart),
            new PropertyMetadata("Omzet", OnVisualPropertyChanged));

    public static readonly DependencyProperty SecondaryLabelProperty =
        DependencyProperty.Register(nameof(SecondaryLabel), typeof(string), typeof(ComboBarLineChart),
            new PropertyMetadata("Laba", OnVisualPropertyChanged));

    public static readonly DependencyProperty ShowLineProperty =
        DependencyProperty.Register(nameof(ShowLine), typeof(bool), typeof(ComboBarLineChart),
            new PropertyMetadata(true, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsCurrencyAxisProperty =
        DependencyProperty.Register(nameof(IsCurrencyAxis), typeof(bool), typeof(ComboBarLineChart),
            new PropertyMetadata(true, OnVisualPropertyChanged));

    public IList<ComboPointItem>? Items
    {
        get => (IList<ComboPointItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public string PrimaryLabel
    {
        get => (string)GetValue(PrimaryLabelProperty);
        set => SetValue(PrimaryLabelProperty, value);
    }

    public string SecondaryLabel
    {
        get => (string)GetValue(SecondaryLabelProperty);
        set => SetValue(SecondaryLabelProperty, value);
    }

    public bool ShowLine
    {
        get => (bool)GetValue(ShowLineProperty);
        set => SetValue(ShowLineProperty, value);
    }

    public bool IsCurrencyAxis
    {
        get => (bool)GetValue(IsCurrencyAxisProperty);
        set => SetValue(IsCurrencyAxisProperty, value);
    }

    public ComboBarLineChart()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => RenderChart();
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is ComboBarLineChart chart)
            chart.RenderChart();
    }

    private void ChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => RenderChart();

    public void RenderChart()
    {
        ChartCanvas.Children.Clear();
        var data = Items;
        if (data is null || data.Count == 0)
        {
            EmptyText.Visibility = Visibility.Visible;
            return;
        }
        EmptyText.Visibility = Visibility.Collapsed;

        double width = ChartCanvas.ActualWidth;
        double height = ChartCanvas.ActualHeight;
        if (width < 60 || height < 60) return;

        const double padLeft = 64;
        const double padRight = 18;
        const double padTop = 18;
        const double padBottom = 26;
        double plotW = width - padLeft - padRight;
        double plotH = height - padTop - padBottom;

        bool showLine = ShowLine;
        bool isCurrency = IsCurrencyAxis;
        string primaryLabel = string.IsNullOrWhiteSpace(PrimaryLabel) ? "Nilai" : PrimaryLabel;
        string secondaryLabel = string.IsNullOrWhiteSpace(SecondaryLabel) ? "Pembanding" : SecondaryLabel;

        decimal maxVal = showLine
            ? data.Max(x => Math.Max(x.BarValue, x.LineValue))
            : data.Max(x => x.BarValue);
        if (maxVal <= 0) maxVal = isCurrency ? 100_000m : 10m;

        var gridBrush = ResolveBrush("ChartGridBrush", Color.FromArgb(40, 120, 130, 150));
        var labelBrush = ResolveBrush("ChartAxisTextBrush", Color.FromArgb(200, 100, 110, 125));
        var barBrush = ResolveBrush("BrandAccentBrush", Color.FromArgb(255, 15, 108, 189));
        var lineBrush = ResolveBrush("ChartSecondaryBrush", Color.FromArgb(255, 224, 122, 34));
        var surfaceBrush = ResolveBrush("CardSurfaceBrush", Colors.White);

        for (int i = 0; i <= 2; i++)
        {
            double y = padTop + plotH * (1.0 - i / 2.0);
            ChartCanvas.Children.Add(new Line { X1 = padLeft, Y1 = y, X2 = width - padRight, Y2 = y, Stroke = gridBrush, StrokeThickness = 1 });
            var tb = new TextBlock { Text = FormatAxisValue(maxVal * i / 2m, isCurrency), FontSize = 11, Foreground = labelBrush };
            Canvas.SetLeft(tb, 4);
            Canvas.SetTop(tb, y - 8);
            ChartCanvas.Children.Add(tb);
        }

        double slotW = plotW / data.Count;
        double barW = Math.Clamp(slotW * 0.52, 6, 36);
        var linePts = new List<Point>(data.Count);
        int labelStep = Math.Max(1, data.Count / 10);

        for (int i = 0; i < data.Count; i++)
        {
            double cx = padLeft + slotW * i + slotW / 2.0;
            double barVal = (double)Math.Max(0, data[i].BarValue);
            double barH = Math.Max(barVal > 0 ? 2 : 0, plotH * (barVal / (double)maxVal));
            double barY = padTop + plotH - barH;

            var rect = new Rectangle
            {
                Width = barW,
                Height = barH,
                RadiusX = 3,
                RadiusY = 3,
                Fill = barBrush
            };
            var tip = showLine
                ? $"{data[i].Label}\n{primaryLabel}: {FormatTooltipValue(data[i].BarValue, isCurrency)}\n{secondaryLabel}: {FormatTooltipValue(data[i].LineValue, isCurrency)}"
                : $"{data[i].Label}\n{primaryLabel}: {FormatTooltipValue(data[i].BarValue, isCurrency)}";
            ToolTipService.SetToolTip(rect, tip);
            Canvas.SetLeft(rect, cx - barW / 2.0);
            Canvas.SetTop(rect, barY);
            ChartCanvas.Children.Add(rect);

            if (showLine)
            {
                double lineY = padTop + plotH * (1.0 - (double)(Math.Max(0, data[i].LineValue) / maxVal));
                linePts.Add(new Point(cx, lineY));
            }

            if (i % labelStep == 0 || i == data.Count - 1)
            {
                var xLbl = new TextBlock { Text = data[i].Label, FontSize = 10, Foreground = labelBrush };
                Canvas.SetLeft(xLbl, Math.Max(padLeft, cx - 18));
                Canvas.SetTop(xLbl, padTop + plotH + 6);
                ChartCanvas.Children.Add(xLbl);
            }
        }

        if (showLine && linePts.Count > 1)
        {
            var fig = new PathFigure { StartPoint = linePts[0], IsClosed = false };
            for (int i = 1; i < linePts.Count; i++)
                fig.Segments.Add(new LineSegment { Point = linePts[i] });
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            ChartCanvas.Children.Add(new Path { Data = geo, Stroke = lineBrush, StrokeThickness = 2 });
        }

        if (showLine)
        {
            foreach (var pt in linePts)
            {
                var dot = new Ellipse
                {
                    Width = 8,
                    Height = 8,
                    Fill = lineBrush,
                    Stroke = surfaceBrush,
                    StrokeThickness = 1.5
                };
                Canvas.SetLeft(dot, pt.X - 4);
                Canvas.SetTop(dot, pt.Y - 4);
                ChartCanvas.Children.Add(dot);
            }
        }
    }

    private static SolidColorBrush ResolveBrush(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var obj) == true && obj is SolidColorBrush brush)
            return brush;
        return new SolidColorBrush(fallback);
    }

    private static string FormatAxisValue(decimal val, bool isCurrency)
    {
        if (isCurrency)
        {
            if (val >= 1_000_000m) return $"Rp {val / 1_000_000m:N1}M";
            if (val >= 1_000m) return $"Rp {val / 1_000m:N0}K";
            return $"Rp {val:N0}";
        }
        if (val >= 1_000_000m) return $"{val / 1_000_000m:N1}M";
        if (val >= 1_000m) return $"{val / 1_000m:N1}K";
        return val.ToString("N0", IdCulture);
    }

    private static string FormatTooltipValue(decimal val, bool isCurrency) =>
        isCurrency ? $"Rp {Math.Round(val, 0).ToString("N0", IdCulture)}" : val.ToString(val % 1 == 0 ? "N0" : "N2", IdCulture);
}

