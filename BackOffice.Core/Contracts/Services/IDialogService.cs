using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using BackOffice.Core.Services;

namespace BackOffice.Core.Contracts.Services;

public interface IDialogService
{
    Task<ContentDialogResult> ShowDialogAsync(Window window, ContentDialog dialog, double? preferredWidth = null);

    Task ShowOneButtonDialogAsync(Window window, string title, string content);

    Task<WidgetDialogResult> ShowTwoButtonDialogAsync(Window window, string title, string content, string leftButton = null!, string rightButton = null!);

    Task<WidgetDialogResult> ShowThreeButtonDialogAsync(Window window, string title, string content, string leftButton = null!, string centerButton = null!, string rightButton = null!);

    Task ShowFullScreenOneButtonDialogAsync(string title, string content);

    Task<WidgetDialogResult> ShowFullScreenTwoButtonDialogAsync(string title, string content, string leftButton = null!, string rightButton = null!);

    Task<WidgetDialogResult> ShowFullScreenThreeButtonDialogAsync(string title, string content, string leftButton = null!, string centerButton = null!, string rightButton = null!);
}
