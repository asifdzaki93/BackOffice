using BackOffice.Infrastructure.Api.Models;

namespace BackOffice.Core.Contracts.Services;

public interface ISessionService
{
    bool IsAuthenticated { get; }
    bool IsAdministrator { get; }
    string ServerBaseUrl { get; }
    UserInfoDto? CurrentUser { get; }
    IReadOnlySet<string> AllowedMenus { get; }

    event EventHandler? SessionChanged;

    void Initialize();
    void SetServerBaseUrl(string url);
    void SetSession(LoginResponse login);
    void ClearSession();
    bool HasMenuAccess(string menuCode);
    bool HasAnyMenuAccess(params string[] menuCodes);
}

