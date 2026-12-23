using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using UB.Web.Models.Authentication;
using UB.Web.Models.Company;

namespace UB.Web.Services.Authentication;

public sealed class AuthenticationCookieService
{
    public async Task SignInAsync(
        HttpContext httpContext,
        LoginUser user,
        bool rememberMe,
        CompanySelectionItem? selectedCompany = null)
    {
        var claims = new List<Claim>
        {
            new(
                ClaimTypes.NameIdentifier,
                user.UserId.ToString()),

            new(
                ClaimTypes.Name,
                user.Username ?? string.Empty),

            new(
                "UserId",
                user.UserId.ToString()),

            new(
                "Username",
                user.Username ?? string.Empty),

            new(
                "EmployeeId",
                user.EmployeeId.ToString()),

            new(
                "EmployeeName",
                user.EmployeeName ?? string.Empty),

            new(
                "PrivilegeId",
                user.PrivilegeId.ToString()),

            new(
                "PrivilegeCode",
                user.PrivilegeCode ?? string.Empty),

            new(
                "ViewLevel",
                user.ViewLevel.ToString()),

            new(
                "TenantId",
                (user.TenantId > 0 ? user.TenantId : 1).ToString())
        };

        if (selectedCompany is not null)
        {
            claims.Add(
                new Claim(
                    "CompanyId",
                    selectedCompany.CompanyId.ToString()));

            claims.Add(
                new Claim(
                    "CompanyName",
                    selectedCompany.CompanyName ?? string.Empty));

            claims.Add(
                new Claim(
                    "CompanyBranch",
                    selectedCompany.Branch ?? string.Empty));
        }

        if (user.TerritoryId.HasValue)
        {
            claims.Add(
                new Claim(
                    "TerritoryId",
                    user.TerritoryId.Value.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims,
            CookieAuthenticationDefaults
                .AuthenticationScheme);

        var principal =
            new ClaimsPrincipal(identity);

        var properties =
            new AuthenticationProperties
            {
                IsPersistent = rememberMe,

                AllowRefresh = true
            };

        await httpContext.SignInAsync(
            CookieAuthenticationDefaults
                .AuthenticationScheme,
            principal,
            properties);
    }


    public async Task SignOutAsync(
        HttpContext httpContext)
    {
        await httpContext.SignOutAsync(
            CookieAuthenticationDefaults
                .AuthenticationScheme);
    }
}