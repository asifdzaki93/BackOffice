using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Microsoft.Windows.AppNotifications;

namespace BackOffice.Activation;

internal class AppNotificationActivationHandler(INavigationService navigationService, IAppNotificationService notificationService) : ActivationHandler<LaunchActivatedEventArgs>
{
    private readonly INavigationService _navigationService = navigationService;
    private readonly IAppNotificationService _notificationService = notificationService;

    protected override bool CanHandleInternal(LaunchActivatedEventArgs args)
    {
        return AppInstance.GetCurrent().GetActivatedEventArgs()?.Kind == ExtendedActivationKind.AppNotification;
    }

    protected override Task HandleInternalAsync(LaunchActivatedEventArgs args)
    {
        if (AppInstance.GetCurrent().GetActivatedEventArgs()?.Data is AppNotificationActivatedEventArgs activatedEventArgs)
        {
            var payload = _notificationService.ParseArguments(activatedEventArgs.Argument);
            if (string.Equals(payload["action"], "Settings", StringComparison.OrdinalIgnoreCase))
            {
                App.MainWindow.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
                {
                    _navigationService.NavigateTo(typeof(SettingsPageViewModel).FullName!);
                });
            }
        }

        App.MainWindow.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            App.MainWindow.Activate();
        });

        return Task.CompletedTask;
    }
}
