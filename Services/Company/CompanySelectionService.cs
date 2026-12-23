using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Company;

namespace UB.Web.Services.Company;

public interface ICompanySelectionService
{
    /// <summary>tenantId = member of the signed-in user (pass it from the login endpoint where the cookie is not applied yet); null = read it from the current user.</summary>
    Task<IReadOnlyList<CompanySelectionItem>> GetSelectableCompaniesAsync(
        int? tenantId = null,
        CancellationToken cancellationToken = default);

    Task<CompanySelectionItem?> GetByIdAsync(
        long companyId,
        int? tenantId = null,
        CancellationToken cancellationToken = default);
}

public sealed class CompanySelectionService : ICompanySelectionService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    private readonly Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider _auth;

    public CompanySelectionService(
        IDbContextFactory<UBDbContext> dbFactory,
        Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider auth)
    {
        _auth = auth;
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<CompanySelectionItem>>
        GetSelectableCompaniesAsync(
            int? tenantId = null,
            CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var tenant = tenantId ?? await TenantIdAsync();
        var mapped = new Dictionary<long, int>();
        try
        {
            foreach (var m in await db.Database.SqlQueryRaw<TenantCompanyRow>("SELECT CAST(CompanyID AS bigint) AS CompanyId, CAST(TenantID AS int) AS TenantId FROM TenantCompany").ToListAsync(cancellationToken))
                mapped[m.CompanyId] = m.TenantId;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208) { }

        // a company that is not mapped belongs to tenant 1 (existing company)
        var all = await db.Companies
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.CompanyName)
            .ThenBy(x => x.Branch)
            .Select(x => new CompanySelectionItem
            {
                CompanyId = x.CompanyId,
                CompanyName = x.CompanyName ?? string.Empty,
                Branch = x.Branch ?? string.Empty
            })
            .ToListAsync(cancellationToken);
        return all.Where(x => (mapped.TryGetValue(x.CompanyId, out var t) ? t : 1) == tenant).ToList();
    }

    private sealed class TenantCompanyRow
    {
        public long CompanyId { get; set; }
        public int TenantId { get; set; }
    }

    private async Task<int> TenantIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        return int.TryParse(s.User.FindFirst("TenantId")?.Value, out var id) && id > 0 ? id : 1;
    }

    public async Task<CompanySelectionItem?> GetByIdAsync(
        long companyId,
        int? tenantId = null,
        CancellationToken cancellationToken = default)
    {
        // only a company of the member's own list can be selected
        var list = await GetSelectableCompaniesAsync(tenantId, cancellationToken);
        return list.FirstOrDefault(x => x.CompanyId == companyId);
    }
}
