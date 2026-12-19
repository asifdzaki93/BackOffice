using Microsoft.UI.Xaml;

namespace WinUI3Template.Core.Helpers;

/// <summary>
/// Helper for theme related operations.
/// </summary>
public class ThemeHelper
{
    public static void SetRequestedThemeAsync(Window window, ElementTheme theme)
    {
        if (window.Content is FrameworkElement rootElement)
        {
            rootElement.RequestedTheme = theme;

            var effectiveTheme = theme == ElementTheme.Default
                ? (Application.Current?.RequestedTheme == ApplicationTheme.Dark ? ElementTheme.Dark : ElementTheme.Light)
                : theme;

            TitleBarHelper.UpdateTitleBar(window, effectiveTheme);
        }
    }
}
