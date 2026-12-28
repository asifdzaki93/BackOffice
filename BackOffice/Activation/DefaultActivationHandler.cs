using Microsoft.UI.Xaml;
using BackOffice.Core.Contracts.Services;

namespace BackOffice.Activation;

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
            ? BackOffice.ViewModels.Pages.NavShellPageViewModel.ResolveLandingPageViewModelName(_sessionService)
            : typeof(LoginPageViewModel).FullName!;

        _navigationService.NavigateTo(targetPage, args.Arguments, clearNavigation: true);
        await Task.CompletedTask;
    }
}
