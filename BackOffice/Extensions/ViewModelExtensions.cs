using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Extensions;

internal static class ViewModelExtensions
{
    public static object? GetPageViewModel(this Frame frame)
    {
        if (frame?.Content is not null)
        {
            return (frame?.Content as FrameworkElement)?.DataContext;
        }

        return null;
    }
}
