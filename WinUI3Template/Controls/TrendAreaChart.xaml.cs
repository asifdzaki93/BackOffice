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

public sealed class ChartPointItem
{
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string? SubLabel { get; set; }

    public ChartPointItem() { }
    public ChartPointItem(string label, decimal value, string? subLabel = null)
    {
        Label = label;
        Value = value;
        SubLabel = subLabel;
    }
}

public sealed partial class TrendAreaChart : UserControl
{
    private static readonly CultureInfo IdCulture = CultureInfo.GetCultureInfo("id-ID");

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IList<ChartPointItem>), typeof(TrendAreaChart),
            new PropertyMetadata(null, OnItemsChanged));

    public IList<ChartPointItem>? Items
    {
        get => (IList<ChartPointItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public TrendAreaChart()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => RenderChart();
    }

    private static void OnItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is TrendAreaChart chart)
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

        decimal maxVal = data.Max(x => x.Value);
        if (maxVal <= 0) maxVal = 100_000m;

        var gridBrush = ResolveBrush("ChartGridBrush", Color.FromArgb(40, 120, 130, 150));
        var labelBrush = ResolveBrush("ChartAxisTextBrush", Color.FromArgb(200, 100, 110, 125));
        var accentBrush = ResolveBrush("BrandAccentBrush", Color.FromArgb(255, 15, 108, 189));
        var surfaceBrush = ResolveBrush("CardSurfaceBrush", Colors.White);
        var lineColor = accentBrush.Color;

        // Y-axis grid lines (3 levels)
        for (int i = 0; i <= 2; i++)
        {
            double y = padTop + plotH * (1.0 - i / 2.0);
            var line = new Line { X1 = padLeft, Y1 = y, X2 = width - padRight, Y2 = y, Stroke = gridBrush, StrokeThickness = 1 };
            ChartCanvas.Children.Add(line);

            decimal tickVal = maxVal * i / 2m;
            var tb = new TextBlock
            {
                Text = FormatShortCurrency(tickVal),
                FontSize = 11,
                Foreground = labelBrush
            };
            Canvas.SetLeft(tb, 4);
            Canvas.SetTop(tb, y - 8);
            ChartCanvas.Children.Add(tb);
        }

        // Compute points
        var pts = new List<Point>(data.Count);
        for (int i = 0; i < data.Count; i++)
        {
            double x = data.Count == 1 ? padLeft + plotW / 2.0 : padLeft + (plotW * i / (data.Count - 1));
            double y = padTop + plotH * (1.0 - (double)(data[i].Value / maxVal));
            pts.Add(new Point(x, y));
        }

        // Area fill
        var areaFig = new PathFigure { StartPoint = new Point(pts[0].X, padTop + plotH), IsClosed = true };
        areaFig.Segments.Add(new LineSegment { Point = pts[0] });
        for (int i = 1; i < pts.Count; i++)
            areaFig.Segments.Add(new LineSegment { Point = pts[i] });
        areaFig.Segments.Add(new LineSegment { Point = new Point(pts[^1].X, padTop + plotH) });

        var areaGeo = new PathGeometry();
        areaGeo.Figures.Add(areaFig);
        var areaBrush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(0, 1),
            GradientStops =
            [
                new GradientStop { Color = Color.FromArgb(70, lineColor.R, lineColor.G, lineColor.B), Offset = 0 },
                new GradientStop { Color = Color.FromArgb(5, lineColor.R, lineColor.G, lineColor.B), Offset = 1 }
            ]
        };
        ChartCanvas.Children.Add(new Path { Data = areaGeo, Fill = areaBrush });

        // Line path
        var lineFig = new PathFigure { StartPoint = pts[0], IsClosed = false };
        for (int i = 1; i < pts.Count; i++)
            lineFig.Segments.Add(new LineSegment { Point = pts[i] });
        var lineGeo = new PathGeometry();
        lineGeo.Figures.Add(lineFig);
        ChartCanvas.Children.Add(new Path
        {
            Data = lineGeo,
            Stroke = new SolidColorBrush(lineColor),
            StrokeThickness = 2.5
        });

        // Dots + X labels + Hover Tooltip
        int labelStep = Math.Max(1, data.Count / 6);
        for (int i = 0; i < data.Count; i++)
        {
            var pt = pts[i];
            var dot = new Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = accentBrush,
                Stroke = surfaceBrush,
                StrokeThickness = 2
            };
            ToolTipService.SetToolTip(dot, $"{data[i].Label}\nRp {data[i].Value.ToString("N0", IdCulture)}");
            Canvas.SetLeft(dot, pt.X - 4.5);
            Canvas.SetTop(dot, pt.Y - 4.5);
            ChartCanvas.Children.Add(dot);

            if (i % labelStep == 0 || i == data.Count - 1)
            {
                var xLbl = new TextBlock { Text = data[i].Label, FontSize = 11, Foreground = labelBrush };
                Canvas.SetLeft(xLbl, Math.Max(padLeft, pt.X - 16));
                Canvas.SetTop(xLbl, padTop + plotH + 6);
                ChartCanvas.Children.Add(xLbl);
            }
        }
    }

    private static SolidColorBrush ResolveBrush(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var obj) == true && obj is SolidColorBrush brush)
            return brush;
        return new SolidColorBrush(fallback);
    }

    private static string FormatShortCurrency(decimal val)
    {
        if (val >= 1_000_000m) return $"Rp {val / 1_000_000m:N1}M";
        if (val >= 1_000m) return $"Rp {val / 1_000m:N0}K";
        return $"Rp {val:N0}";
    }
}

