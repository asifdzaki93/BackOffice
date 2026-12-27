using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using BackOffice.Helpers;

namespace BackOffice.Views.Pages;

public sealed partial class NavShellPage : Page
{
    private readonly IBackdropSelectorService _backdropSelectorService;
    private readonly IThemeSelectorService _themeSelectorService;

    public NavShellPageViewModel ViewModel { get; }

    public Frame ShellFrame => NavigationFrame;

    public NavShellPage()
    {
        ViewModel = Ioc.Default.GetRequiredService<NavShellPageViewModel>();
        _backdropSelectorService = Ioc.Default.GetRequiredService<IBackdropSelectorService>();
        _themeSelectorService = Ioc.Default.GetRequiredService<IThemeSelectorService>();
        DataContext = ViewModel;
        InitializeComponent();

#if TRAY_ICON
        var trayIcon = new TrayMenuControl();
        ContentArea.Children.Add(trayIcon);

        App.TrayIcon = trayIcon;
#endif

        ViewModel.NavigationService.Frame = ShellFrame;
        ViewModel.NavigationViewService.Initialize(NavigationViewControl);

        // A custom title bar is required for full window theme and Mica support.
        App.MainWindow.ExtendsContentIntoTitleBar = true;
        App.MainWindow.SetTitleBar(AppTitleBar);
        App.MainWindow.TitleBar = AppTitleBar;

        AppTitleBarText.Text = ConstantHelper.AppDisplayName;

        App.MainWindow.Activated += MainWindow_Activated;
        _backdropSelectorService.BackdropTypeChanged += OnBackdropTypeChanged;
        _themeSelectorService.ThemeChanged += OnThemeChanged;
        ActualThemeChanged += OnActualThemeChanged;
        Unloaded += OnPageUnloaded;
    }

    private void OnActualThemeChanged(FrameworkElement sender, object args) => ApplyBackdropSurface();

    private void OnPageUnloaded(object sender, RoutedEventArgs e)
    {
        App.MainWindow.Activated -= MainWindow_Activated;
        _backdropSelectorService.BackdropTypeChanged -= OnBackdropTypeChanged;
        _themeSelectorService.ThemeChanged -= OnThemeChanged;
        ActualThemeChanged -= OnActualThemeChanged;
        Unloaded -= OnPageUnloaded;
        ViewModel.Dispose();
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        ApplyBackdropSurface();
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

        ShellContentArea.Background = backdropType switch
        {
            BackdropType.None => ThemeBrushHelper.ResolveBrush("PageCanvasBrush", effectiveTheme),
            BackdropType.Blur => ThemeBrushHelper.ResolveBrush("BlurTintBrush", effectiveTheme),
            BackdropType.Transparent => ThemeBrushHelper.ResolveBrush("TransparentTintBrush", effectiveTheme),
            _ => new SolidColorBrush(Colors.Transparent), // Mica & Acrylic show native OS material directly
        };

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

    private void Logout_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        ViewModel.LogoutCommand.Execute(null);
    }

    private async void ChangePassword_Tapped(object sender, Microsoft.UI.Xaml.Input.TappedRoutedEventArgs e)
    {
        try
        {
            var newPass = new PasswordBox { Header = "Kata Sandi Baru", PlaceholderText = "Minimal 4 karakter" };
            var dialog = new ContentDialog
            {
                Title = "Ganti Kata Sandi",
                Content = newPass,
                PrimaryButtonText = "Simpan",
                CloseButtonText = "Batal"
            };
            var dlgSvc = Ioc.Default.GetRequiredService<IDialogService>();
            if (await dlgSvc.ShowDialogAsync(App.MainWindow, dialog, 400) == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(newPass.Password))
            {
                var api = Ioc.Default.GetRequiredService<BackOffice.Infrastructure.Api.IKasirApiClient>();
                var res = await api.ChangePasswordAsync(newPass.Password);
                if (!res.Success)
                {
                    await dlgSvc.ShowOneButtonDialogAsync(App.MainWindow, "Gagal Mengganti Kata Sandi", res.Error ?? "Terjadi kesalahan.");
                }
            }
        }
        catch (Exception ex)
        {
            Serilog.Log.Error(ex, "ChangePassword_Tapped failed");
        }
    }
}
