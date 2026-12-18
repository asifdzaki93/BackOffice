using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;

namespace WinUI3Template.ViewModels.Pages;

public partial class LoginPageViewModel : ObservableRecipient
{
    private readonly IKasirApiClient _apiClient;
    private readonly ISessionService _sessionService;
    private readonly INavigationService _navigationService;

    [ObservableProperty]
    private string _usrId = "admin";

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _serverUrl = "http://localhost:5050";

    [ObservableProperty]
    private bool _showServerConfig;

    [ObservableProperty]
    private bool _isBusy;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _connectionStatus;

    [ObservableProperty]
    private bool _isConnectionSuccess;

    public LoginPageViewModel(
        IKasirApiClient apiClient,
        ISessionService sessionService,
        INavigationService navigationService)
    {
        _apiClient = apiClient;
        _sessionService = sessionService;
        _navigationService = navigationService;
        _serverUrl = _sessionService.ServerBaseUrl;
    }

    [RelayCommand]
    private void ToggleServerConfig()
    {
        ShowServerConfig = !ShowServerConfig;
    }

    [RelayCommand]
    private async Task TestConnectionAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        ConnectionStatus = null;

        try
        {
            _sessionService.SetServerBaseUrl(ServerUrl);
            var res = await _apiClient.CheckHealthAsync();
            if (res.Success && res.Data is not null)
            {
                IsConnectionSuccess = true;
                ConnectionStatus = $"Terhubung ({res.Data.Status})";
            }
            else
            {
                IsConnectionSuccess = false;
                ConnectionStatus = res.Error ?? "Gagal terhubung ke server.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;

        if (string.IsNullOrWhiteSpace(UsrId) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "ID pengguna dan kata sandi wajib diisi.";
            return;
        }

        IsBusy = true;
        try
        {
            _sessionService.SetServerBaseUrl(ServerUrl);
            var res = await _apiClient.LoginAsync(UsrId.Trim(), Password);
            if (res.Success && res.Data is not null)
            {
                _sessionService.SetSession(res.Data);
                Password = string.Empty;
                _navigationService.NavigateTo(typeof(HomePageViewModel).FullName!, clearNavigation: true);
            }
            else
            {
                ErrorMessage = res.Error ?? "Login gagal. Periksa ID pengguna dan kata sandi.";
            }
        }
        finally
        {
            IsBusy = false;
        }
    }
}

