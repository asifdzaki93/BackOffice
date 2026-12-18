using WinUI3Template.Core.Contracts.Services;
using WinUI3Template.Infrastructure.Api;
using WinUI3Template.Infrastructure.Api.Models;

namespace WinUI3Template.Core.Services;

public sealed class SessionService : ISessionService
{
    private const string ServerUrlKey = "KasirApiServerUrl";
    private const string DefaultServerUrl = "http://localhost:5050";

    private readonly ILocalSettingsService _localSettings;
    private readonly IKasirApiClient _apiClient;
    private readonly HashSet<string> _allowedMenus = new(StringComparer.OrdinalIgnoreCase);

    public bool IsAuthenticated { get; private set; }
    public bool IsAdministrator => string.Equals(CurrentUser?.UsrLevel?.Trim(), "Administrator", StringComparison.OrdinalIgnoreCase);
    public string ServerBaseUrl { get; private set; } = DefaultServerUrl;
    public UserInfoDto? CurrentUser { get; private set; }
    public IReadOnlySet<string> AllowedMenus => _allowedMenus;

    public event EventHandler? SessionChanged;

    public SessionService(ILocalSettingsService localSettings, IKasirApiClient apiClient)
    {
        _localSettings = localSettings;
        _apiClient = apiClient;
        _apiClient.UnauthorizedOccurred += (_, _) => ClearSession();
    }

    public void Initialize()
    {
        var saved = _localSettings.ReadSetting<string>(ServerUrlKey);
        ServerBaseUrl = string.IsNullOrWhiteSpace(saved) ? DefaultServerUrl : saved.Trim().TrimEnd('/');
        _apiClient.SetBaseUrl(ServerBaseUrl);
    }

    public void SetServerBaseUrl(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return;
        ServerBaseUrl = url.Trim().TrimEnd('/');
        _apiClient.SetBaseUrl(ServerBaseUrl);
        _ = SaveServerUrlSafelyAsync(ServerBaseUrl);
    }

    private async Task SaveServerUrlSafelyAsync(string url)
    {
        try
        {
            await _localSettings.SaveSettingAsync(ServerUrlKey, url);
        }
        catch
        {
            // Abaikan error penyimpanan lokal agar tidak menjadi unobserved exception
        }
    }

    public void SetSession(LoginResponse login)
    {
        CurrentUser = login.User;
        _allowedMenus.Clear();
        foreach (var menu in login.Menus.Where(m => m.Tampil == 1 && !string.IsNullOrWhiteSpace(m.IdMenu)))
        {
            _allowedMenus.Add(menu.IdMenu.Trim());
        }

        _apiClient.SetToken(login.Token);
        IsAuthenticated = true;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ClearSession()
    {
        CurrentUser = null;
        _allowedMenus.Clear();
        _apiClient.SetToken(null);
        IsAuthenticated = false;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool HasMenuAccess(string menuCode)
    {
        if (!IsAuthenticated)
            return false;
        if (IsAdministrator || string.IsNullOrWhiteSpace(menuCode))
            return true;
        return _allowedMenus.Contains(menuCode.Trim());
    }

    public bool HasAnyMenuAccess(params string[] menuCodes)
    {
        if (!IsAuthenticated)
            return false;
        if (IsAdministrator || menuCodes.Length == 0)
            return true;
        return menuCodes.Any(code => _allowedMenus.Contains(code.Trim()));
    }
}
