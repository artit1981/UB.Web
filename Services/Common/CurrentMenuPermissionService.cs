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
    private static readonly HashSet<string> SharedReadRoutes = new(StringComparer.OrdinalIgnoreCase)
    {
        "/master/currency", "/master/vat-type", "/master/tax-type", "/master/bank", "/master/province", "/master/opportunity-stage"
    };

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

        var matches = menus
            .Where(menu =>
                MenuRouteRegistry.TryGetRoute(menu, out var menuRoute) &&
                menuRoute.Equals(route, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            // Shared data (no TenantID) is managed by the owner only, but every member's screens read it
            // (currency, VAT type, bank, province ... drop-downs): read-only access for everybody else.
            if (SharedReadRoutes.Contains(route))
                return new MenuItemModel { MenuId = 0, MenuDisplay = route, IsVisible = true, IsEnable = true };
            return null;
        }

        // A legacy screen may have more than one Menu row mapped to the
        // same web route, such as Bank and BankControl. The effective
        // permission for the web screen must preserve the permissions
        // exposed by all matching legacy rows instead of depending on
        // whichever row happens to be returned first.
        var first = matches[0];

        return new MenuItemModel
        {
            MenuId = first.MenuId,
            ShowMode = first.ShowMode,
            System = first.System,
            Module = first.Module,
            MenuName = first.MenuName,
            MenuDisplay = first.MenuDisplay,
            TableName = first.TableName,
            IsVisible = matches.Any(x => x.IsVisible),
            IsEnable = matches.Any(x => x.IsEnable),
            CanAdd = matches.Any(x => x.CanAdd),
            CanEdit = matches.Any(x => x.CanEdit),
            CanDelete = matches.Any(x => x.CanDelete),
            CanPrint = matches.Any(x => x.CanPrint),
            CanImport = matches.Any(x => x.CanImport),
            CanQuick = matches.Any(x => x.CanQuick),
            CanCopy = matches.Any(x => x.CanCopy),
            CanAssign = matches.Any(x => x.CanAssign),
            CanConvert = matches.Any(x => x.CanConvert)
        };
    }
}
