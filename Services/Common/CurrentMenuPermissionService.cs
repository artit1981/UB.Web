using Microsoft.AspNetCore.Components.Authorization;
using UB.Web.Models.Common;
using UB.Web.Services.Authentication;

namespace UB.Web.Services.Common;

public interface ICurrentMenuPermissionService
{
    Task<MenuItemModel?> GetAsync(string route);
}

public sealed class CurrentMenuPermissionService
    : ICurrentMenuPermissionService
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly IMenuService _menuService;

    public CurrentMenuPermissionService(
        AuthenticationStateProvider authenticationStateProvider,
        IMenuService menuService)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _menuService = menuService;
    }

    public async Task<MenuItemModel?> GetAsync(string route)
    {
        var state =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var principal = state.User;

        if (principal.Identity?.IsAuthenticated != true)
            return null;

        // AuthenticationCookieService currently stores the claims with
        // the legacy/simple names (PrivilegeId, UserId, etc.). Support
        // AuthenticationClaimTypes as well so the permission service does
        // not depend on one claim naming convention.
        var privilegeText =
            principal.FindFirst(AuthenticationClaimTypes.PrivilegeId)?.Value
            ?? principal.FindFirst("PrivilegeId")?.Value;

        if (!long.TryParse(privilegeText, out var privilegeId) ||
            privilegeId <= 0)
        {
            return null;
        }

        var menus =
            await _menuService.GetUserMenusAsync(privilegeId);

        return menus.FirstOrDefault(menu =>
            MenuRouteRegistry.TryGetRoute(menu, out var menuRoute) &&
            menuRoute.Equals(route, StringComparison.OrdinalIgnoreCase));
    }
}
