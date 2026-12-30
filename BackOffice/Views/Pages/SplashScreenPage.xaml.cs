using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;

namespace BackOffice.Views.Pages;

/// <summary>
/// Display the modern Fluent 2 app splash screen.
/// </summary>
public sealed partial class SplashScreenPage : Page
{
    private readonly string AppDisplayName = ConstantHelper.AppDisplayName;
    private readonly string AppVersionLabel;

    public SplashScreenPage()
    {
        var v = typeof(SplashScreenPage).Assembly.GetName().Version;
        AppVersionLabel = v is not null ? $"v{v.Major}.{v.Minor}.{v.Build}" : "v1.0.0";

        InitializeComponent();
        DataContext = this;
        App.MainWindow.ExtendsContentIntoTitleBar = true;
    }

    private void Page_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateHeroBackdropForTheme();
        App.SplashScreenLoadingTCS?.TrySetResult();
    }

    private void Page_ActualThemeChanged(FrameworkElement sender, object args) => UpdateHeroBackdropForTheme();

    private void UpdateHeroBackdropForTheme()
    {
        if (SplashHeroBg is null)
            return;

        var uri = ActualTheme == ElementTheme.Dark
            ? "ms-appx:///Assets/Visuals/hero_beranda_dark.png"
            : "ms-appx:///Assets/Visuals/hero_beranda_light.png";
        SplashHeroBg.Source = new BitmapImage(new Uri(uri));
    }

    private void Image_ImageOpened(object sender, RoutedEventArgs e)
    {
        App.SplashScreenLoadingTCS?.TrySetResult();
    }

    private void Image_ImageFailed(object sender, RoutedEventArgs e)
    {
        App.SplashScreenLoadingTCS?.TrySetResult();
    }
}
