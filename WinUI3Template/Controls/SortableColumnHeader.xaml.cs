using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUI3Template.Helpers;

namespace WinUI3Template.Controls;

public sealed partial class SortableColumnHeader : UserControl
{
    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(nameof(Text), typeof(string), typeof(SortableColumnHeader),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty ColumnKeyProperty =
        DependencyProperty.Register(nameof(ColumnKey), typeof(string), typeof(SortableColumnHeader),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty ActiveColumnProperty =
        DependencyProperty.Register(nameof(ActiveColumn), typeof(string), typeof(SortableColumnHeader),
            new PropertyMetadata(string.Empty, OnVisualPropertyChanged));

    public static readonly DependencyProperty IsDescendingProperty =
        DependencyProperty.Register(nameof(IsDescending), typeof(bool), typeof(SortableColumnHeader),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public static readonly DependencyProperty CommandProperty =
        DependencyProperty.Register(nameof(Command), typeof(ICommand), typeof(SortableColumnHeader),
            new PropertyMetadata(null));

    public static readonly DependencyProperty AlignRightProperty =
        DependencyProperty.Register(nameof(AlignRight), typeof(bool), typeof(SortableColumnHeader),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public static readonly DependencyProperty AlignCenterProperty =
        DependencyProperty.Register(nameof(AlignCenter), typeof(bool), typeof(SortableColumnHeader),
            new PropertyMetadata(false, OnVisualPropertyChanged));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string ColumnKey
    {
        get => (string)GetValue(ColumnKeyProperty);
        set => SetValue(ColumnKeyProperty, value);
    }

    public string ActiveColumn
    {
        get => (string)GetValue(ActiveColumnProperty);
        set => SetValue(ActiveColumnProperty, value);
    }

    public bool IsDescending
    {
        get => (bool)GetValue(IsDescendingProperty);
        set => SetValue(IsDescendingProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public bool AlignRight
    {
        get => (bool)GetValue(AlignRightProperty);
        set => SetValue(AlignRightProperty, value);
    }

    public bool AlignCenter
    {
        get => (bool)GetValue(AlignCenterProperty);
        set => SetValue(AlignCenterProperty, value);
    }

    public SortableColumnHeader()
    {
        InitializeComponent();
        ActualThemeChanged += (_, _) => UpdateVisualState();
    }

    private void Control_Loaded(object sender, RoutedEventArgs e) => UpdateVisualState();

    private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SortableColumnHeader header)
            header.UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        if (LabelText is null || SortGlyph is null || HeaderBtn is null) return;

        LabelText.Text = Text ?? string.Empty;
        HeaderBtn.HorizontalContentAlignment = AlignRight
            ? HorizontalAlignment.Right
            : (AlignCenter ? HorizontalAlignment.Center : HorizontalAlignment.Left);

        ToolTipService.SetToolTip(HeaderBtn, $"Klik untuk mengurutkan berdasarkan {Text}");

        bool isActive = !string.IsNullOrEmpty(ColumnKey) &&
                        string.Equals(ColumnKey, ActiveColumn, StringComparison.OrdinalIgnoreCase);

        var theme = ThemeBrushHelper.GetEffectiveTheme(this);
        if (isActive)
        {
            SortGlyph.Glyph = IsDescending ? "\uE74B" : "\uE74A";
            SortGlyph.Opacity = 1.0;
            var accent = ThemeBrushHelper.ResolveBrush("BrandAccentBrush", theme);
            LabelText.Foreground = accent;
            SortGlyph.Foreground = accent;
        }
        else
        {
            SortGlyph.Glyph = "\uE8CB";
            SortGlyph.Opacity = 0.55;
            var headerBrush = ThemeBrushHelper.ResolveBrush("TableHeaderTextBrush", theme);
            LabelText.Foreground = headerBrush;
            SortGlyph.Foreground = headerBrush;
        }
    }

    private void HeaderBtn_Click(object sender, RoutedEventArgs e)
    {
        if (Command?.CanExecute(ColumnKey) == true)
            Command.Execute(ColumnKey);
    }
}

