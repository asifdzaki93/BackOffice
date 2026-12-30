using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace BackOffice.Extensions;

internal static class ViewModelExtensions
{
    public static object? GetPageViewModel(this Frame frame)
    {
        if (frame?.Content is FrameworkElement fe)
        {
            if (fe.DataContext is not null)
                return fe.DataContext;

            // Fallback ke properti publik ViewModel bagi halaman x:Bind yang tidak menyetel DataContext
            var vmProp = fe.GetType().GetProperty("ViewModel");
            if (vmProp is not null && vmProp.CanRead)
                return vmProp.GetValue(fe);
        }

        return null;
    }
}
