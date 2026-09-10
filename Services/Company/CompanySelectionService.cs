using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Company;

namespace UB.Web.Services.Company;

public interface ICompanySelectionService
{
    Task<IReadOnlyList<CompanySelectionItem>> GetSelectableCompaniesAsync(
        CancellationToken cancellationToken = default);

    Task<CompanySelectionItem?> GetByIdAsync(
        long companyId,
        CancellationToken cancellationToken = default);
}

public sealed class CompanySelectionService : ICompanySelectionService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    public CompanySelectionService(
        IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<CompanySelectionItem>>
        GetSelectableCompaniesAsync(
            CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Companies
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
    }

    public async Task<CompanySelectionItem?> GetByIdAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Companies
            .AsNoTracking()
            .Where(x =>
                x.CompanyId == companyId &&
                (x.IsDelete ?? 0) == 0)
            .Select(x => new CompanySelectionItem
            {
                CompanyId = x.CompanyId,
                CompanyName = x.CompanyName ?? string.Empty,
                Branch = x.Branch ?? string.Empty
            })
            .FirstOrDefaultAsync(cancellationToken);
    }
}
