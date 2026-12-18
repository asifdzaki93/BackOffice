using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace WinUI3Template.Controls;

public sealed partial class PageHeaderBar : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty SubtitleProperty =
        DependencyProperty.Register(nameof(Subtitle), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty BranchLabelProperty =
        DependencyProperty.Register(nameof(BranchLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Pusat"));
    public static readonly DependencyProperty PeriodLabelProperty =
        DependencyProperty.Register(nameof(PeriodLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty UserLabelProperty =
        DependencyProperty.Register(nameof(UserLabel), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Admin"));
    public static readonly DependencyProperty SearchTextProperty =
        DependencyProperty.Register(nameof(SearchText), typeof(string), typeof(PageHeaderBar), new PropertyMetadata(string.Empty));
    public static readonly DependencyProperty SearchPlaceholderProperty =
        DependencyProperty.Register(nameof(SearchPlaceholder), typeof(string), typeof(PageHeaderBar), new PropertyMetadata("Cari transaksi, SKU..."));
    public static readonly DependencyProperty ShowSearchProperty =
        DependencyProperty.Register(nameof(ShowSearch), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));
    public static readonly DependencyProperty ShowRefreshProperty =
        DependencyProperty.Register(nameof(ShowRefresh), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));
    public static readonly DependencyProperty HasAlertProperty =
        DependencyProperty.Register(nameof(HasAlert), typeof(bool), typeof(PageHeaderBar), new PropertyMetadata(false));

    public event RoutedEventHandler? RefreshClicked;
    public event RoutedEventHandler? NotificationClicked;
    public event EventHandler? SearchSubmitted;

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Subtitle { get => (string)GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string BranchLabel { get => (string)GetValue(BranchLabelProperty); set => SetValue(BranchLabelProperty, value); }
    public string PeriodLabel { get => (string)GetValue(PeriodLabelProperty); set => SetValue(PeriodLabelProperty, value); }
    public string UserLabel { get => (string)GetValue(UserLabelProperty); set => SetValue(UserLabelProperty, value); }
    public string SearchText { get => (string)GetValue(SearchTextProperty); set => SetValue(SearchTextProperty, value); }
    public string SearchPlaceholder { get => (string)GetValue(SearchPlaceholderProperty); set => SetValue(SearchPlaceholderProperty, value); }
    public bool ShowSearch { get => (bool)GetValue(ShowSearchProperty); set => SetValue(ShowSearchProperty, value); }
    public bool ShowRefresh { get => (bool)GetValue(ShowRefreshProperty); set => SetValue(ShowRefreshProperty, value); }
    public bool HasAlert { get => (bool)GetValue(HasAlertProperty); set => SetValue(HasAlertProperty, value); }

    public PageHeaderBar() => InitializeComponent();

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => RefreshClicked?.Invoke(this, e);
    private void NotificationButton_Click(object sender, RoutedEventArgs e) => NotificationClicked?.Invoke(this, e);

    private void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
            SearchSubmitted?.Invoke(this, EventArgs.Empty);
    }
}

