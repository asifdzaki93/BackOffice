using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using BackOffice.Core.Contracts.Services;
using BackOffice.Infrastructure.Api;

namespace BackOffice.ViewModels.Pages;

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

    [ObservableProperty]
    private bool _isScanningLan;

    public System.Collections.ObjectModel.ObservableCollection<DiscoveredServer> DiscoveredServers { get; } = [];

    public Func<Task>? OnLoginSucceededAsync { get; set; }

    [RelayCommand]
    private async Task ScanLanAsync()
    {
        if (IsBusy || IsScanningLan) return;
        IsScanningLan = true;
        ConnectionStatus = "Memindai server KasirApiService di jaringan LAN (port 5050)...";
        DiscoveredServers.Clear();
        try
        {
            var found = await LanServerScanner.ScanLocalNetworkAsync(LanServerScanner.DefaultLanPort);
            foreach (var s in found) DiscoveredServers.Add(s);
            if (found.Count > 0)
            {
                ServerUrl = found[0].Url;
                _sessionService.SetServerBaseUrl(ServerUrl);
                IsConnectionSuccess = true;
                var tunnelInfo = !string.IsNullOrWhiteSpace(found[0].TunnelPublicUrl) ? $" · Tunnel: {found[0].TunnelPublicUrl}" : "";
                ConnectionStatus = $"Ditemukan {found.Count} server — dipilih {found[0].Url} ({found[0].LatencyMs} ms){tunnelInfo}";
            }
            else
            {
                IsConnectionSuccess = false;
                ConnectionStatus = "Tidak ditemukan server KasirApiService pada port 5050 di jaringan LAN.";
            }
        }
        catch (Exception ex)
        {
            IsConnectionSuccess = false;
            ConnectionStatus = $"Gagal memindai LAN: {ex.Message}";
        }
        finally
        {
            IsScanningLan = false;
        }
    }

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
            ServerUrl = LanServerScanner.NormalizeBaseUrl(ServerUrl);
            _sessionService.SetServerBaseUrl(ServerUrl);
            var res = await _apiClient.CheckHealthAsync();
            if (res.Success && res.Data is not null)
            {
                IsConnectionSuccess = true;
                var ver = string.IsNullOrWhiteSpace(res.Data.ApiVersion) ? "" : $" v{res.Data.ApiVersion}";
                var tunnel = res.Data.TunnelEnabled && !string.IsNullOrWhiteSpace(res.Data.TunnelStatus)
                    ? $"\nTunnel: {res.Data.TunnelStatus}"
                    : "";
                ConnectionStatus = $"Terhubung ({res.Data.Status}{ver}){tunnel}";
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
                if (OnLoginSucceededAsync is not null)
                {
                    await OnLoginSucceededAsync();
                }
                else
                {
                    _navigationService.NavigateTo(NavShellPageViewModel.ResolveLandingPageViewModelName(_sessionService), clearNavigation: true);
                }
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

