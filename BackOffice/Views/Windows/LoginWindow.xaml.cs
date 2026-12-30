using System.ComponentModel;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Graphics;
using Windows.System;
using WinRT.Interop;
using BackOffice.ViewModels.Pages;

namespace BackOffice.Views.Windows;

public sealed partial class LoginWindow : Window
{
    private const double LogicalWidth = 820;
    private const double BaseLogicalHeight = 520;
    private const double ExpandedLogicalHeight = 625;

    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int HTCAPTION = 0x0002;

    private readonly IntPtr _hwnd;
    private double _appliedScale = -1;
    private bool _isConfigured;
    private bool _isExiting;

    public LoginPageViewModel ViewModel { get; }

    internal bool SuppressExitOnClose { get; set; }

    public static bool Not(bool value) => !value;
    public static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
    public static Visibility VisibleIfHasText(string? value) => string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;

    public LoginWindow()
    {
        ViewModel = Ioc.Default.GetRequiredService<LoginPageViewModel>();
        ViewModel.OnLoginSucceededAsync = () => App.CompleteLoginAsync();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;

        InitializeComponent();

        _hwnd = WindowNative.GetWindowHandle(this);
        ConfigureAndCenter();
    }

    public void ConfigureAndCenter()
    {
        if (!_isConfigured)
        {
            _isConfigured = true;

            if (AppWindow.Presenter is OverlappedPresenter presenter)
            {
                presenter.IsResizable = false;
                presenter.IsMaximizable = false;
                presenter.IsMinimizable = false;
                presenter.SetBorderAndTitleBar(true, false);
            }

            ExtendsContentIntoTitleBar = true;
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Collapsed;
            AppWindow.SetIcon(Constants.AppIconPath);
            Title = ConstantHelper.AppDisplayName;
            SetTitleBar(DragHeaderBar);
            ApplyRoundedCorners(_hwnd);
        }

        ResizeToCurrentStateAndCenter();
    }

    private void ResizeToCurrentStateAndCenter()
    {
        double scale = GetScaleFactor();
        _appliedScale = scale;

        double targetLogicalHeight = ViewModel.ShowServerConfig ? ExpandedLogicalHeight : BaseLogicalHeight;
        int pixelWidth = (int)Math.Ceiling(LogicalWidth * scale);
        int pixelHeight = (int)Math.Ceiling(targetLogicalHeight * scale);

        AppWindow.ResizeClient(new SizeInt32(pixelWidth, pixelHeight));
        CenterOnScreen();
    }

    private void CenterOnScreen()
    {
        var displayArea = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
        var workArea = displayArea.WorkArea;
        var size = AppWindow.Size;

        int posX = workArea.X + (workArea.Width - size.Width) / 2;
        int posY = workArea.Y + (workArea.Height - size.Height) / 2;
        AppWindow.Move(new PointInt32(posX, posY));
    }

    private double GetScaleFactor()
    {
        if (RootGrid.XamlRoot is { RasterizationScale: > 0 } xamlRoot)
            return xamlRoot.RasterizationScale;

        uint dpi = GetDpiForWindow(_hwnd);
        return dpi > 0 ? dpi / 96.0 : 1.0;
    }

    private void RootGrid_Loaded(object sender, RoutedEventArgs e)
    {
        if (RootGrid.XamlRoot is { RasterizationScale: > 0 } xamlRoot
            && Math.Abs(xamlRoot.RasterizationScale - _appliedScale) > 0.01)
        {
            ResizeToCurrentStateAndCenter();
        }

        if (string.IsNullOrWhiteSpace(ViewModel.UsrId))
            UsrIdBox.Focus(FocusState.Programmatic);
        else
            PasswordBox.Focus(FocusState.Programmatic);
    }

    private void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LoginPageViewModel.ShowServerConfig))
        {
            DispatcherQueue.TryEnqueue(ResizeToCurrentStateAndCenter);
        }
    }

    private void PasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter && ViewModel.LoginCommand.CanExecute(null))
        {
            ViewModel.LoginCommand.Execute(null);
        }
    }

    private void DragArea_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.GetCurrentPoint(RootGrid).Properties.IsLeftButtonPressed)
        {
            e.Handled = true;
            _ = ReleaseCapture();
            _ = SendMessageW(_hwnd, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void LoginWindow_Closed(object sender, WindowEventArgs args)
    {
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
        ViewModel.OnLoginSucceededAsync = null;

        if (ReferenceEquals(App.LoginWindow, this))
            App.LoginWindow = null;

        if (!SuppressExitOnClose && !_isExiting && App.MainWindow is null)
        {
            _isExiting = true;
            App.Exit();
        }
    }

    private static void ApplyRoundedCorners(IntPtr hwnd)
    {
        try
        {
            int preference = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref preference, sizeof(int));
        }
        catch
        {
            // Ignore on older Windows versions without rounded corner attribute support.
        }
    }

    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessageW(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
}

