using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;

using CompanyEntity = UB.Web.Data.Entities.Company;

namespace UB.Web.Services.Company;

public sealed class CompanyService : ICompanyService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    public CompanyService(IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<CompanyEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Companies
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            searchText = searchText.Trim();

            query = query.Where(x =>
                (x.CompanyName ?? "").Contains(searchText) ||
                (x.CompanyNameEng ?? "").Contains(searchText) ||
                (x.Branch ?? "").Contains(searchText));
        }

        return await query
            .OrderBy(x => x.CompanyName)
            .ThenBy(x => x.Branch)
            .Select(x => new CompanyEntity
            {
                CompanyId = x.CompanyId,
                CompanyName = x.CompanyName,
                CompanyNameEng = x.CompanyNameEng,
                Branch = x.Branch,
                ModifiedTime = x.ModifiedTime,
                IsInActive = x.IsInActive
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<CompanyEntity?> GetByIdAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Companies
            .AsNoTracking()
            .Include(x => x.Address)
            .FirstOrDefaultAsync(
                x => x.CompanyId == companyId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);
    }

    public async Task<IReadOnlyList<Province>> GetProvincesAsync(
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Provinces
            .AsNoTracking()
            .Where(x =>
                (x.IsDelete ?? 0) == 0 &&
                (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.ProvinceName)
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(
        CompanyEntity company,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var companyName =
                company.CompanyName?.Trim() ?? string.Empty;

            if (companyName.Length == 0)
                throw new InvalidOperationException(
                    "กรุณาระบุชื่อบริษัท");

            var duplicate = await db.Companies
                .AsNoTracking()
                .AnyAsync(
                    x =>
                        (x.IsDelete ?? 0) == 0 &&
                        x.CompanyId != company.CompanyId &&
                        x.CompanyName == companyName,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException(
                    "ข้อมูลบริษัทซ้ำ");

            company.CompanyName = companyName;
            company.CompanyNameEng =
                company.CompanyNameEng?.Trim();
            company.Owner =
                company.Owner?.Trim();
            company.TaxId =
                company.TaxId?.Trim();
            company.Remark =
                company.Remark?.Trim();
            company.RegisterNo =
                company.RegisterNo?.Trim();
            company.CommitteeName =
                company.CommitteeName?.Trim();
            company.BankAccount =
                company.BankAccount?.Trim();
            company.BankAccount2 =
                company.BankAccount2?.Trim();

            if (company.CompanyId == 0)
            {
                company.CompanyId =
                    (await db.Companies.MaxAsync(
                        x => (long?)x.CompanyId,
                        cancellationToken) ?? 0) + 1;

                company.IsDelete ??= 0;
                company.IsInActive ??= 0;

                company.IsMainCompany =
                    company.IsMainCompany == 0 ? 0 : 1;

                if (company.Address is not null)
                {
                    company.Address.AddressId =
                        (await db.Addresses.MaxAsync(
                            x => (long?)x.AddressId,
                            cancellationToken) ?? 0) + 1;

                    company.Address.IsDelete ??= 0;

                    db.Addresses.Add(company.Address);

                    company.AddressId =
                        company.Address.AddressId;
                }

                company.CreateTime ??= DateTime.Now;

                db.Companies.Add(company);
            }
            else
            {
                var entity = await db.Companies
                    .FirstOrDefaultAsync(
                        x => x.CompanyId == company.CompanyId,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException(
                        "ไม่พบข้อมูลบริษัท");

                if (company.Address is not null)
                {
                    if (company.Address.AddressId == 0)
                    {
                        company.Address.AddressId =
                            (await db.Addresses.MaxAsync(
                                x => (long?)x.AddressId,
                                cancellationToken) ?? 0) + 1;

                        company.Address.IsDelete ??= 0;

                        db.Addresses.Add(company.Address);
                    }
                    else
                    {
                        var address = await db.Addresses
                            .FirstOrDefaultAsync(
                                x => x.AddressId ==
                                     company.Address.AddressId,
                                cancellationToken);

                        if (address is null)
                        {
                            db.Addresses.Add(company.Address);
                        }
                        else
                        {
                            db.Entry(address)
                                .CurrentValues
                                .SetValues(company.Address);
                        }
                    }

                    company.AddressId =
                        company.Address.AddressId;
                }

                db.Entry(entity)
                    .CurrentValues
                    .SetValues(company);
            }

            await db.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return company.CompanyId;
        }
        catch
        {
            await transaction.RollbackAsync(
                cancellationToken);

            throw;
        }
    }

    public async Task DeleteAsync(
        long companyId,
        long? modifiedBy,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Companies
            .FirstOrDefaultAsync(
                x =>
                    x.CompanyId == companyId &&
                    (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (entity is null)
            return;

        entity.IsDelete = 1;
        entity.ModifiedBy = modifiedBy;
        entity.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }
}