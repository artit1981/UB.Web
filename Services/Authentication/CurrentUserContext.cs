using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace UB.Web.Services.Authentication;

public sealed class CurrentUserContext
    : ICurrentUserContext
{
    private readonly AuthenticationStateProvider
        _authenticationStateProvider;

    public CurrentUserContext(
        AuthenticationStateProvider authenticationStateProvider)
    {
        _authenticationStateProvider =
            authenticationStateProvider;
    }

    public bool IsAuthenticated { get; private set; }

    public long UserId { get; private set; }

    public string Username { get; private set; }
        = string.Empty;

    public long EmployeeId { get; private set; }

    public string EmployeeName { get; private set; }
        = string.Empty;

    public long PrivilegeId { get; private set; }

    public string PrivilegeCode { get; private set; }
        = string.Empty;

    public long? TerritoryId { get; private set; }

    public int ViewLevel { get; private set; }

    public long? CompanyId { get; private set; }

    public async Task InitializeAsync()
    {
        var authenticationState =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var user = authenticationState.User;

        IsAuthenticated =
            user.Identity?.IsAuthenticated == true;

        if (!IsAuthenticated)
        {
            return;
        }

        UserId =
            GetLongClaim(
                user,
                ClaimTypes.NameIdentifier);

        Username =
            user.Identity?.Name
            ?? string.Empty;

        EmployeeId =
            GetLongClaim(
                user,
                "EmployeeId");

        EmployeeName =
            GetClaim(
                user,
                "EmployeeName");

        PrivilegeId =
            GetLongClaim(
                user,
                "PrivilegeId");

        PrivilegeCode =
            GetClaim(
                user,
                "PrivilegeCode");

        TerritoryId =
            GetNullableLongClaim(
                user,
                "TerritoryId");

        ViewLevel =
            GetIntClaim(
                user,
                "ViewLevel",
                3);

        CompanyId =
            GetNullableLongClaim(
                user,
                "CompanyId");
    }

    private static string GetClaim(
        ClaimsPrincipal user,
        string claimType)
    {
        return user.FindFirst(claimType)?.Value
               ?? string.Empty;
    }

    private static long GetLongClaim(
        ClaimsPrincipal user,
        string claimType)
    {
        return long.TryParse(
            user.FindFirst(claimType)?.Value,
            out var value)
                ? value
                : 0;
    }

    private static long? GetNullableLongClaim(
        ClaimsPrincipal user,
        string claimType)
    {
        return long.TryParse(
            user.FindFirst(claimType)?.Value,
            out var value)
                ? value
                : null;
    }

    private static int GetIntClaim(
        ClaimsPrincipal user,
        string claimType,
        int defaultValue)
    {
        return int.TryParse(
            user.FindFirst(claimType)?.Value,
            out var value)
                ? value
                : defaultValue;
    }
}