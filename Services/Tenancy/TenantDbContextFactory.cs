using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Tenancy;

/// <summary>
/// Creates DbContexts that know the member (tenant) of the signed-in user. Tenant 0 = unscoped (login, sign-up).
/// A signed-in user without a TenantId claim (cookie from before sign-up existed) is tenant 1.
/// </summary>
public sealed class TenantDbContextFactory : IDbContextFactory<UBDbContext>
{
    private readonly DbContextOptions<UBDbContext> _options;
    private readonly AuthenticationStateProvider _auth;
    private readonly IHttpContextAccessor _http;

    public TenantDbContextFactory(DbContextOptions<UBDbContext> options, AuthenticationStateProvider auth, IHttpContextAccessor http)
    { _options = options; _auth = auth; _http = http; }

    private async ValueTask<int> TenantAsync()
    {
        ClaimsPrincipal? user = null;
        try { user = (await _auth.GetAuthenticationStateAsync()).User; } catch { /* not inside a Blazor circuit */ }
        if (user?.Identity?.IsAuthenticated != true) user = _http.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true) return 0;
        return int.TryParse(user.FindFirst("TenantId")?.Value, out var id) && id > 0 ? id : 1;
    }

    public UBDbContext CreateDbContext() => new(_options) { TenantId = TenantAsync().AsTask().GetAwaiter().GetResult() };

    public async Task<UBDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default)
        => new(_options) { TenantId = await TenantAsync() };
}
