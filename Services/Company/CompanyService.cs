using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;

using CompanyEntity = UB.Web.Data.Entities.Company;

namespace UB.Web.Services.Company;

public sealed class CompanyService : ICompanyService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public CompanyService(
        IDbContextFactory<UBDbContext> dbFactory,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _authenticationStateProvider = authenticationStateProvider;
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
                (x.CompanyName ?? string.Empty).Contains(searchText) ||
                (x.CompanyNameEng ?? string.Empty).Contains(searchText) ||
                (x.Branch ?? string.Empty).Contains(searchText));
        }

        return await query
            .OrderBy(x => x.CompanyName)
            .ThenBy(x => x.Branch)
            .ToListAsync(cancellationToken);
    }

    public async Task<CompanyEntity?> GetByIdAsync(
        long companyId,
        CancellationToken cancellationToken = default)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var company = await db.Companies
            .AsNoTracking()
            .Include(x => x.Address)
            .FirstOrDefaultAsync(
                x => x.CompanyId == companyId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (company is null)
            return null;

        // SQL Server 2012 compatible:
        // Avoid collection.Contains() here because EF Core 9 can translate
        // it to OPENJSON(), which is not available in SQL Server 2012.
        if (company.CreateBy.HasValue || company.ModifiedBy.HasValue)
        {
            var users = await db.AdminUsers
                .AsNoTracking()
                .Where(x =>
                    (company.CreateBy.HasValue &&
                     x.UserId == company.CreateBy.Value)
                    ||
                    (company.ModifiedBy.HasValue &&
                     x.UserId == company.ModifiedBy.Value))
                .ToListAsync(cancellationToken);

            if (company.CreateBy.HasValue)
            {
                var createUser = users.FirstOrDefault(
                    x => x.UserId == company.CreateBy.Value);

                company.CreateByUserName = createUser?.UserName;
            }

            if (company.ModifiedBy.HasValue)
            {
                var modifiedUser = users.FirstOrDefault(
                    x => x.UserId == company.ModifiedBy.Value);

                company.ModifiedByUserName = modifiedUser?.UserName;
            }
        }

        return company;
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
        var currentUserId = await GetCurrentUserIdAsync();

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        await using var transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var companyName =
                company.CompanyName?.Trim() ?? string.Empty;

            if (companyName.Length == 0)
                throw new InvalidOperationException(
                    "กรุณาระบุชื่อบริษัท");

            // Matches legacy CompanyDAO.CheckExist:
            // non-deleted CompanyName must be unique.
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
                    "มีชื่อบริษัทนี้อยู่แล้ว");

            Normalize(company);

            var now = DateTime.Now;

            if (company.CompanyId == 0)
            {
                // Matches legacy GenNewID("CompanyID", "Company", tr):
                // SELECT MAX(CompanyID) + 1.
                company.CompanyId =
                    (await db.Companies
                        .MaxAsync(
                            x => (long?)x.CompanyId,
                            cancellationToken) ?? 0) + 1;

                company.IsDelete ??= 0;
                company.IsInActive ??= 0;
                company.IsMainCompany =
                    company.IsMainCompany == 0 ? 0 : 1;

                company.CreateBy = currentUserId;
                company.CreateTime = now;

                if (company.Address is not null)
                {
                    company.Address.AddressId =
                        (await db.Addresses
                            .MaxAsync(
                                x => (long?)x.AddressId,
                                cancellationToken) ?? 0) + 1;

                    company.Address.IsDelete ??= 0;
                    company.AddressId = company.Address.AddressId;

                    db.Addresses.Add(company.Address);
                }

                db.Companies.Add(company);
            }
            else
            {
                var entity = await db.Companies
                    .FirstOrDefaultAsync(
                        x => x.CompanyId == company.CompanyId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException(
                        "ไม่พบข้อมูลบริษัท");

                // Preserve legacy audit fields on edit.
                company.CreateBy = entity.CreateBy;
                company.CreateTime = entity.CreateTime;
                company.ModifiedBy = currentUserId;
                company.ModifiedTime = now;

                company.IsDelete = entity.IsDelete;
                company.IsMainCompany =
                    company.IsMainCompany == 0 ? 0 : 1;

                if (company.Address is not null)
                {
                    if (company.Address.AddressId == 0)
                    {
                        company.Address.AddressId =
                            (await db.Addresses
                                .MaxAsync(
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
                            company.Address.IsDelete ??= 0;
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
                else
                {
                    company.AddressId = entity.AddressId;
                }

                db.Entry(entity)
                    .CurrentValues
                    .SetValues(company);
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return company.CompanyId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long companyId,
        long? modifiedBy,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = await GetCurrentUserIdAsync();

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
        entity.ModifiedBy = modifiedBy ?? currentUserId;
        entity.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<long?> GetCurrentUserIdAsync()
    {
        var state =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var user = state.User;

        if (user.Identity?.IsAuthenticated != true)
            return null;

        var value =
            user.FindFirst(
                ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId)
            ? userId
            : null;
    }

    private static void Normalize(CompanyEntity company)
    {
        company.CompanyName =
            company.CompanyName?.Trim();

        company.CompanyNameEng =
            company.CompanyNameEng?.Trim();

        company.Owner =
            company.Owner?.Trim();

        company.Branch =
            company.Branch?.Trim();

        company.TaxId =
            company.TaxId?.Trim();

        company.TaxType =
            company.TaxType?.Trim();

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

        if (company.Address is not null)
        {
            company.Address.AddressName =
                company.Address.AddressName?.Trim();

            company.Address.AddressNo =
                company.Address.AddressNo?.Trim();

            company.Address.GroupNo =
                company.Address.GroupNo?.Trim();

            company.Address.Building =
                company.Address.Building?.Trim();

            company.Address.Lane =
                company.Address.Lane?.Trim();

            company.Address.Street =
                company.Address.Street?.Trim();

            company.Address.District =
                company.Address.District?.Trim();

            company.Address.Amphur =
                company.Address.Amphur?.Trim();

            company.Address.Province =
                company.Address.Province?.Trim();

            company.Address.PostalCode =
                company.Address.PostalCode?.Trim();

            company.Address.Country =
                company.Address.Country?.Trim();

            company.Address.ContactName =
                company.Address.ContactName?.Trim();

            company.Address.MobilePhone =
                company.Address.MobilePhone?.Trim();

            company.Address.Phone1 =
                company.Address.Phone1?.Trim();

            company.Address.Phone2 =
                company.Address.Phone2?.Trim();

            company.Address.Phone3 =
                company.Address.Phone3?.Trim();

            company.Address.Fax =
                company.Address.Fax?.Trim();

            company.Address.Email1 =
                company.Address.Email1?.Trim();

            company.Address.Email2 =
                company.Address.Email2?.Trim();

            company.Address.Email3 =
                company.Address.Email3?.Trim();

            company.Address.Website =
                company.Address.Website?.Trim();

            company.Address.Remark =
                company.Address.Remark?.Trim();
        }
    }
}
