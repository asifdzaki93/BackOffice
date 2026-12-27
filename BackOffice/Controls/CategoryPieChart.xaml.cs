using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using BackOffice.Helpers;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace BackOffice.Controls;

public sealed class CategoryPieSliceItem
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public string ValueText { get; set; } = string.Empty;
    public string PercentText { get; set; } = string.Empty;
    public double Percent { get; set; }
    public bool IsOther { get; set; }

    public CategoryPieSliceItem() { }

    public CategoryPieSliceItem(
        string key,
        string label,
        decimal value,
        string valueText,
        string percentText,
        double percent,
        bool isOther = false)
    {
        Key = key;
        Label = label;
        Value = value;
        ValueText = valueText;
        PercentText = percentText;
        Percent = percent;
        IsOther = isOther;
    }
}

public sealed partial class CategoryPieChart : UserControl
{
    private static readonly string[] SeriesKeys =
    [
        "ChartSeries1Brush",
        "ChartSeries2Brush",
        "ChartSeries3Brush",
        "ChartSeries4Brush",
        "ChartSeries5Brush",
        "ChartSeries6Brush",
        "ChartSeries7Brush",
    ];

    public static readonly DependencyProperty ItemsProperty =
        DependencyProperty.Register(nameof(Items), typeof(IList<CategoryPieSliceItem>), typeof(CategoryPieChart),
            new PropertyMetadata(null, OnVisualPropertyChanged));

    public static readonly DependencyProperty SelectedKeyProperty =
        DependencyProperty.Register(nameof(SelectedKey), typeof(string), typeof(CategoryPieChart),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public event EventHandler<string>? SliceClicked;

    public IList<CategoryPieSliceItem>? Items
    {
        get => (IList<CategoryPieSliceItem>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public string SelectedKey
    {
        get => (string)GetValue(SelectedKeyProperty);
        set => SetValue(SelectedKeyProperty, value);
    }

    public CategoryPieChart()
    {
        InitializeComponent();
        ActualThemeChanged += OnActualThemeChanged;
        Unloaded += OnChartUnloaded;
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => RenderChart();

    private void OnChartUnloaded(object sender, RoutedEventArgs e)
    {
        ActualThemeChanged -= OnActualThemeChanged;
        Unloaded -= OnChartUnloaded;
    }

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is CategoryPieChart chart)
            chart.RenderChart();
    }

    private void RenderChart()
    {
        PieCanvas.Children.Clear();
        LegendPanel.Children.Clear();

        var data = Items;
        if (data is null || data.Count == 0)
        {
            EmptyText.Visibility = Visibility.Visible;
            CenterValueText.Text = string.Empty;
            CenterLabelText.Text = string.Empty;
            return;
        }

        decimal total = data.Sum(x => Math.Max(0m, x.Value));
        if (total <= 0m)
        {
            EmptyText.Visibility = Visibility.Visible;
            CenterValueText.Text = string.Empty;
            CenterLabelText.Text = string.Empty;
            return;
        }

        EmptyText.Visibility = Visibility.Collapsed;

        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        var separatorBrush = ThemeBrushHelper.ResolveBrush("CardSurfaceBrush", theme);
        var primaryTextBrush = ThemeBrushHelper.ResolveBrush("TextFillColorPrimaryBrush", theme);
        var secondaryTextBrush = ThemeBrushHelper.ResolveBrush("TextFillColorSecondaryBrush", theme);
        var subtleBgBrush = ThemeBrushHelper.ResolveBrush("CardSubtleBrush", theme);
        var otherBrush = ThemeBrushHelper.ResolveBrush("ChartSeriesOtherBrush", theme);
        var transparentBrush = new SolidColorBrush(Colors.Transparent);

        string activeKey = (SelectedKey ?? string.Empty).Trim();
        bool hasFilter = !string.IsNullOrEmpty(activeKey);
        var activeSlice = hasFilter
            ? data.FirstOrDefault(s => !s.IsOther && string.Equals(s.Key, activeKey, StringComparison.OrdinalIgnoreCase))
            : null;

        if (activeSlice is not null)
        {
            CenterValueText.Text = activeSlice.PercentText;
            CenterLabelText.Text = activeSlice.Label;
        }
        else
        {
            int namedCount = data.Count(s => !s.IsOther);
            bool hasOther = data.Any(s => s.IsOther);
            CenterValueText.Text = hasOther ? $"{namedCount}+" : namedCount.ToString();
            CenterLabelText.Text = "Klik filter";
        }

        const double cx = 78;
        const double cy = 78;
        const double outerR = 72;
        const double innerR = 44;

        double startAngle = -90.0;
        for (int i = 0; i < data.Count; i++)
        {
            var slice = data[i];
            if (slice.Value <= 0m) continue;

            double sweep = (double)(slice.Value / total) * 360.0;
            var sliceBrush = slice.IsOther
                ? otherBrush
                : ThemeBrushHelper.ResolveBrush(SeriesKeys[i % SeriesKeys.Length], theme);
            bool isSelected = activeSlice is not null && !slice.IsOther
                && string.Equals(slice.Key, activeSlice.Key, StringComparison.OrdinalIgnoreCase);
            double opacity = activeSlice is null || isSelected ? 1.0 : 0.36;

            Path path;
            if (sweep >= 359.5)
            {
                path = CreateFullRingPath(cx, cy, outerR, innerR, sliceBrush);
            }
            else
            {
                double drawOuter = isSelected ? outerR + 3 : outerR;
                path = CreateDonutSlicePath(cx, cy, drawOuter, innerR, startAngle, sweep, sliceBrush, separatorBrush);
            }

            path.Opacity = opacity;
            var tip = slice.IsOther
                ? $"{slice.Label}\n{slice.ValueText} ({slice.PercentText})"
                : $"{slice.Label}\n{slice.ValueText} ({slice.PercentText})\n{(isSelected ? "Klik untuk reset filter" : "Klik untuk filter kelompok")}";
            ToolTipService.SetToolTip(path, tip);

            if (!slice.IsOther)
            {
                var capturedKey = slice.Key;
                path.PointerPressed += (_, _) => SliceClicked?.Invoke(this, capturedKey);
                path.PointerEntered += (_, _) =>
                {
                    if (activeSlice is null || !isSelected)
                        path.Opacity = 0.85;
                    ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Hand);
                };
                path.PointerExited += (_, _) =>
                {
                    path.Opacity = opacity;
                    ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.Arrow);
                };
            }

            PieCanvas.Children.Add(path);
            startAngle += sweep;

            // Compact clickable legend row
            var rowBorder = new Border
            {
                Padding = new Thickness(6, 4, 6, 4),
                CornerRadius = new CornerRadius(5),
                Background = isSelected ? subtleBgBrush : transparentBrush,
                Opacity = opacity
            };

            var rowGrid = new Grid { ColumnSpacing = 6 };
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dot = new Ellipse
            {
                Width = 8,
                Height = 8,
                VerticalAlignment = VerticalAlignment.Center,
                Fill = sliceBrush
            };
            Grid.SetColumn(dot, 0);

            var nameText = new TextBlock
            {
                FontSize = 11,
                FontWeight = isSelected ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = primaryTextBrush,
                Text = slice.Label,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(nameText, 1);

            var valText = new TextBlock
            {
                FontSize = 11,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = primaryTextBrush,
                Text = slice.ValueText
            };
            Grid.SetColumn(valText, 2);

            var pctText = new TextBlock
            {
                FontSize = 10,
                Width = 38,
                TextAlignment = TextAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Foreground = secondaryTextBrush,
                Text = slice.PercentText
            };
            Grid.SetColumn(pctText, 3);

            rowGrid.Children.Add(dot);
            rowGrid.Children.Add(nameText);
            rowGrid.Children.Add(valText);
            rowGrid.Children.Add(pctText);
            rowBorder.Child = rowGrid;
            ToolTipService.SetToolTip(rowBorder, tip);

            if (!slice.IsOther)
            {
                var capturedKey = slice.Key;
                rowBorder.PointerPressed += (_, _) => SliceClicked?.Invoke(this, capturedKey);
                rowBorder.PointerEntered += (_, _) =>
                {
                    if (!isSelected) rowBorder.Background = subtleBgBrush;
                    rowBorder.Opacity = 1.0;
                };
                rowBorder.PointerExited += (_, _) =>
                {
                    rowBorder.Background = isSelected ? subtleBgBrush : transparentBrush;
                    rowBorder.Opacity = opacity;
                };
            }

            LegendPanel.Children.Add(rowBorder);
        }
    }

    private static Path CreateFullRingPath(double cx, double cy, double outerR, double innerR, Brush fill)
    {
        var geometry = new GeometryGroup { FillRule = FillRule.EvenOdd };
        geometry.Children.Add(new EllipseGeometry { Center = new Point(cx, cy), RadiusX = outerR, RadiusY = outerR });
        geometry.Children.Add(new EllipseGeometry { Center = new Point(cx, cy), RadiusX = innerR, RadiusY = innerR });
        return new Path { Data = geometry, Fill = fill };
    }

    private static Path CreateDonutSlicePath(
        double cx,
        double cy,
        double outerR,
        double innerR,
        double startAngleDeg,
        double sweepAngleDeg,
        Brush fill,
        Brush stroke)
    {
        double startRad = startAngleDeg * Math.PI / 180.0;
        double endRad = (startAngleDeg + sweepAngleDeg) * Math.PI / 180.0;
        bool isLargeArc = sweepAngleDeg > 180.0;

        var p1 = new Point(cx + outerR * Math.Cos(startRad), cy + outerR * Math.Sin(startRad));
        var p2 = new Point(cx + outerR * Math.Cos(endRad), cy + outerR * Math.Sin(endRad));
        var p3 = new Point(cx + innerR * Math.Cos(endRad), cy + innerR * Math.Sin(endRad));
        var p4 = new Point(cx + innerR * Math.Cos(startRad), cy + innerR * Math.Sin(startRad));

        var figure = new PathFigure { StartPoint = p1, IsClosed = true, IsFilled = true };
        figure.Segments.Add(new ArcSegment
        {
            Point = p2,
            Size = new Size(outerR, outerR),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = isLargeArc
        });
        figure.Segments.Add(new LineSegment { Point = p3 });
        figure.Segments.Add(new ArcSegment
        {
            Point = p4,
            Size = new Size(innerR, innerR),
            SweepDirection = SweepDirection.Counterclockwise,
            IsLargeArc = isLargeArc
        });

        var geo = new PathGeometry();
        geo.Figures.Add(figure);

        return new Path
        {
            Data = geo,
            Fill = fill,
            Stroke = stroke,
            StrokeThickness = 1.5
        };
    }
}
