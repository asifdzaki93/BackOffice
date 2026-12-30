using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using BackOffice.Contracts.Services;
using BackOffice.Controls;
using BackOffice.Helpers;

namespace BackOffice.Views.Pages;

public sealed partial class NavShellPage : Page
{
    private readonly IBackdropSelectorService _backdropSelectorService;
    private readonly IThemeSelectorService _themeSelectorService;
    private readonly IPdfViewerService _pdfViewerService;
    private Popup? _pdfOverlayPopup;
    private PdfMultiTabOverlayControl? _pdfOverlayControl;
    private Popup? _pdfPillPopup;
    private Border? _pdfPillBorder;
    private TextBlock? _pdfPillLabel;

    public NavShellPageViewModel ViewModel { get; }
    public BackOffice.Services.AiCopilotCoordinatorService CopilotCoordinator { get; }

    public Frame ShellFrame => NavigationFrame;

    public NavShellPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<NavShellPageViewModel>();
        CopilotCoordinator = Ioc.Default.GetRequiredService<BackOffice.Services.AiCopilotCoordinatorService>();
        _backdropSelectorService = Ioc.Default.GetRequiredService<IBackdropSelectorService>();
        _themeSelectorService = Ioc.Default.GetRequiredService<IThemeSelectorService>();
        _pdfViewerService = Ioc.Default.GetRequiredService<IPdfViewerService>();
        DataContext = ViewModel;
        InitializeComponent();

#if TRAY_ICON
        var trayIcon = new TrayMenuControl();
        ContentArea.Children.Add(trayIcon);

        App.TrayIcon = trayIcon;
#endif

        ViewModel.NavigationService.Frame = ShellFrame;
        ViewModel.NavigationViewService.Initialize(NavigationViewControl);
        CopilotCoordinator.AttachNavigation(ViewModel.NavigationService);

        // A custom title bar is required for full window theme and Mica support.
        App.MainWindow.ExtendsContentIntoTitleBar = true;
        App.MainWindow.SetTitleBar(AppTitleBar);
        App.MainWindow.TitleBar = AppTitleBar;

        AppTitleBarText.Text = ConstantHelper.AppDisplayName;

        App.MainWindow.Activated += MainWindow_Activated;
        _backdropSelectorService.BackdropTypeChanged += OnBackdropTypeChanged;
        _themeSelectorService.ThemeChanged += OnThemeChanged;
        _pdfViewerService.StateChanged += OnPdfViewerStateChanged;
        ActualThemeChanged += OnActualThemeChanged;
        Unloaded += OnPageUnloaded;
        NavigationFrame.SizeChanged += (_, _) => SyncPdfPopupsLayoutAndTheme();
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args)
    {
        ApplyBackdropSurface();
        SyncPdfPopupsLayoutAndTheme();
    }

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.MainWindow.Activated -= MainWindow_Activated;
        _backdropSelectorService.BackdropTypeChanged -= OnBackdropTypeChanged;
        _themeSelectorService.ThemeChanged -= OnThemeChanged;
        _pdfViewerService.StateChanged -= OnPdfViewerStateChanged;
        ActualThemeChanged -= OnActualThemeChanged;
        Unloaded -= OnPageUnloaded;
        if (_pdfOverlayPopup is not null) _pdfOverlayPopup.IsOpen = false;
        if (_pdfPillPopup is not null) _pdfPillPopup.IsOpen = false;
        _pdfOverlayControl?.Detach();
        CopilotCoordinator.DetachNavigation();
        ViewModel.Dispose();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyBackdropSurface();
        UpdateCopilotSplitViewMode(ActualWidth);
        SyncPdfViewerPopups();
    }

    private void Page_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        UpdateCopilotSplitViewMode(e.NewSize.Width);
        SyncPdfPopupsLayoutAndTheme();
    }

    private void OnPdfViewerStateChanged(object? sender, EventArgs e)
    {
        if (DispatcherQueue.HasThreadAccess)
            SyncPdfViewerPopups();
        else
            DispatcherQueue.TryEnqueue(SyncPdfViewerPopups);
    }

    private void EnsurePdfPopupsCreated()
    {
        if (XamlRoot is null) return;

        if (_pdfOverlayPopup is null)
        {
            _pdfOverlayControl = new PdfMultiTabOverlayControl();
            _pdfOverlayPopup = new Popup
            {
                XamlRoot = XamlRoot,
                IsLightDismissEnabled = false,
                VerticalOffset = 32,
                HorizontalOffset = 0,
                Child = _pdfOverlayControl
            };
        }

        if (_pdfPillPopup is null)
        {
            _pdfPillLabel = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12.5,
                FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                Foreground = new SolidColorBrush(Colors.White),
                Text = _pdfViewerService.MinimizedPillText
            };

            var restoreContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            restoreContent.Children.Add(new FontIcon
            {
                FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily,
                Glyph = "\uEA90",
                FontSize = 14,
                Foreground = new SolidColorBrush(Colors.White)
            });
            restoreContent.Children.Add(_pdfPillLabel);

            var restoreBtn = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 5, 8, 5),
                Content = restoreContent
            };
            ToolTipService.SetToolTip(restoreBtn, "Tampilkan kembali Penampil PDF Multi-Tab");
            restoreBtn.Click += (_, _) => _pdfViewerService.Restore();

            var closeBtn = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(7, 5, 9, 5),
                Content = new FontIcon
                {
                    FontFamily = Application.Current.Resources["SymbolThemeFontFamily"] as FontFamily,
                    Glyph = "\uE711",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Colors.White)
                }
            };
            ToolTipService.SetToolTip(closeBtn, "Tutup semua dokumen PDF");
            closeBtn.Click += (_, _) => _pdfViewerService.CloseAll();

            var pillRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
            pillRow.Children.Add(restoreBtn);
            pillRow.Children.Add(closeBtn);

            _pdfPillBorder = new Border
            {
                CornerRadius = new CornerRadius(20),
                Padding = new Thickness(4, 2, 4, 2),
                Background = new SolidColorBrush(ColorHelper.FromArgb(255, 11, 92, 171)),
                BorderBrush = new SolidColorBrush(ColorHelper.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Child = pillRow
            };

            _pdfPillPopup = new Popup
            {
                XamlRoot = XamlRoot,
                IsLightDismissEnabled = false,
                Child = _pdfPillBorder
            };
        }
    }

    private void SyncPdfPopupsLayoutAndTheme()
    {
        if (XamlRoot is null) return;
        double w = XamlRoot.Size.Width > 0 ? XamlRoot.Size.Width : ActualWidth;
        double h = XamlRoot.Size.Height > 0 ? XamlRoot.Size.Height : ActualHeight;
        if (w <= 0 || h <= 0) return;

        var effectiveTheme = ThemeBrushHelper.GetEffectiveTheme(this);
        if (_pdfOverlayControl is not null && _pdfOverlayPopup is not null)
        {
            _pdfOverlayControl.RequestedTheme = effectiveTheme;
            // Tempatkan penuh di area konten ShellContentArea agar tidak ada bingkai ganda (sidebar tetap terlihat)
            double left = 0, top = 32, cw = w, ch = h - 32;
            try
            {
                var pt = ShellContentArea.TransformToVisual(null).TransformPoint(new global::Windows.Foundation.Point(0, 0));
                if (ShellContentArea.ActualWidth > 100 && ShellContentArea.ActualHeight > 100)
                {
                    left = pt.X; top = pt.Y;
                    cw = ShellContentArea.ActualWidth; ch = ShellContentArea.ActualHeight;
                }
            }
            catch { }
            _pdfOverlayPopup.HorizontalOffset = left;
            _pdfOverlayPopup.VerticalOffset = top;
            _pdfOverlayControl.Width = Math.Max(320, cw);
            _pdfOverlayControl.Height = Math.Max(320, ch);
        }
        if (_pdfPillPopup is not null && _pdfPillBorder is not null)
        {
            _pdfPillBorder.RequestedTheme = effectiveTheme;
            _pdfPillPopup.HorizontalOffset = Math.Max(16, w - 230);
            _pdfPillPopup.VerticalOffset = Math.Max(48, h - 58);
        }
    }

    private async void SyncPdfViewerPopups()
    {
        if (XamlRoot is null) return;
        EnsurePdfPopupsCreated();
        SyncPdfPopupsLayoutAndTheme();

        if (_pdfPillLabel is not null)
            _pdfPillLabel.Text = _pdfViewerService.MinimizedPillText;

        if (_pdfViewerService.IsOverlayOpen)
        {
            if (_pdfPillPopup is not null)
                _pdfPillPopup.IsOpen = false;

            if (_pdfOverlayPopup is not null)
            {
                var openPopups = VisualTreeHelper.GetOpenPopupsForXamlRoot(XamlRoot);
                bool alreadyTopmost = _pdfOverlayPopup.IsOpen &&
                    (openPopups.Count <= 1 || ReferenceEquals(openPopups[0], _pdfOverlayPopup));
                if (!alreadyTopmost)
                {
                    _pdfOverlayPopup.IsOpen = false;
                    _pdfOverlayPopup.IsOpen = true;
                }
            }
            if (_pdfOverlayControl is not null)
                await _pdfOverlayControl.RefreshActiveTabAsync();
        }
        else if (_pdfViewerService.IsPillVisible)
        {
            if (_pdfOverlayPopup is not null)
                _pdfOverlayPopup.IsOpen = false;
            // Tidak ada pill melayang: akses kembali lewat tombol PDF + badge di header halaman
            if (_pdfPillPopup is not null)
                _pdfPillPopup.IsOpen = false;
        }
        else
        {
            if (_pdfOverlayPopup is not null)
                _pdfOverlayPopup.IsOpen = false;
            if (_pdfPillPopup is not null)
                _pdfPillPopup.IsOpen = false;
        }
    }

    private void UpdateCopilotSplitViewMode(double width)
    {
        if (width <= 0) return;
        CopilotSplitView.DisplayMode = width >= 1280
            ? SplitViewDisplayMode.Inline
            : SplitViewDisplayMode.Overlay;
    }

    private void OnBackdropTypeChanged(object? sender, BackdropType type)
    {
        if (DispatcherQueue.HasThreadAccess)
            ApplyBackdropSurface(type);
        else
            DispatcherQueue.TryEnqueue(() => ApplyBackdropSurface(type));
    }

    private void OnThemeChanged(object? sender, ElementTheme theme)
    {
        if (DispatcherQueue.HasThreadAccess)
            ApplyBackdropSurface();
        else
            DispatcherQueue.TryEnqueue(() => ApplyBackdropSurface());
    }

    private void ApplyBackdropSurface(BackdropType? backdropOverride = null)
    {
        var effectiveTheme = ThemeBrushHelper.GetEffectiveTheme(this);
        var backdropType = backdropOverride ?? _backdropSelectorService.BackdropType;

        var surfaceBrush = backdropType switch
        {
            BackdropType.None => ThemeBrushHelper.ResolveBrush("PageCanvasBrush", effectiveTheme),
            BackdropType.Blur => ThemeBrushHelper.ResolveBrush("BlurTintBrush", effectiveTheme),
            BackdropType.Transparent => ThemeBrushHelper.ResolveBrush("TransparentTintBrush", effectiveTheme),
            _ => new SolidColorBrush(Colors.Transparent), // Mica, MicaAlt & Acrylic show native OS material directly
        };

        ContentArea.Background = surfaceBrush;
        ShellContentArea.Background = new SolidColorBrush(Colors.Transparent);

        TitleBarHelper.UpdateTitleBar(App.MainWindow, effectiveTheme);
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        App.MainWindow.Activated -= MainWindow_Activated;
        App.MainWindow.TitleBarText = AppTitleBarText;
    }

    private void NavigationViewControl_DisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args)
    {
        AppTitleBar.Margin = new Thickness()
        {
            Left = sender.CompactPaneLength * (sender.DisplayMode == NavigationViewDisplayMode.Minimal ? 2 : 1),
            Top = AppTitleBar.Margin.Top,
            Right = AppTitleBar.Margin.Right,
            Bottom = AppTitleBar.Margin.Bottom
        };
    }

    private void QuickAskAiAccelerator_Invoked(
        Microsoft.UI.Xaml.Input.KeyboardAccelerator sender,
        Microsoft.UI.Xaml.Input.KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        CopilotCoordinator.ToggleDrawer();
    }
}
