using Microsoft.UI.Xaml;
using WinUI3Template.Core.Contracts.Services;

namespace WinUI3Template.Activation;

internal class DefaultActivationHandler(
    INavigationService navigationService,
    ISessionService sessionService) : ActivationHandler<LaunchActivatedEventArgs>
{
    private readonly INavigationService _navigationService = navigationService;
    private readonly ISessionService _sessionService = sessionService;

    protected override bool CanHandleInternal(LaunchActivatedEventArgs args)
    {
        return _navigationService.Frame?.Content == null;
    }

    protected async override Task HandleInternalAsync(LaunchActivatedEventArgs args)
    {
        _sessionService.Initialize();
        var targetPage = _sessionService.IsAuthenticated
            ? typeof(HomePageViewModel).FullName!
            : typeof(LoginPageViewModel).FullName!;

        _navigationService.NavigateTo(targetPage, args.Arguments, clearNavigation: true);
        await Task.CompletedTask;
    }
}
