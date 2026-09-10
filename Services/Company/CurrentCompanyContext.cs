using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Company;

namespace UB.Web.Services.Company;

public sealed class CurrentCompanyContext : ICurrentCompanyContext
{
    private readonly AuthenticationStateProvider _authenticationStateProvider;
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    private bool _initialized;

    public CurrentCompanyContext(
        AuthenticationStateProvider authenticationStateProvider,
        IDbContextFactory<UBDbContext> dbFactory)
    {
        _authenticationStateProvider = authenticationStateProvider;
        _dbFactory = dbFactory;
    }

    public bool IsSelected =>
        CompanyId > 0 && Company is not null;

    public long CompanyId { get; private set; }

    public CurrentCompany? Company { get; private set; }

    public async Task InitializeAsync(
        CancellationToken cancellationToken = default)
    {
        if (_initialized)
            return;

        _initialized = true;

        var authenticationState =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var principal = authenticationState.User;

        if (principal.Identity?.IsAuthenticated != true)
            return;

        CompanyId = GetLongClaim(
            principal,
            "CompanyId");

        if (CompanyId <= 0)
            return;

        await LoadCompanyAsync(
            CompanyId,
            cancellationToken);
    }

    public async Task RefreshAsync(
        CancellationToken cancellationToken = default)
    {
        var authenticationState =
            await _authenticationStateProvider
                .GetAuthenticationStateAsync();

        var principal = authenticationState.User;

        if (principal.Identity?.IsAuthenticated != true)
        {
            CompanyId = 0;
            Company = null;
            _initialized = true;
            return;
        }

        var companyId =
            GetLongClaim(principal, "CompanyId");

        CompanyId = companyId;

        if (CompanyId <= 0)
        {
            Company = null;
            _initialized = true;
            return;
        }

        await LoadCompanyAsync(
            CompanyId,
            cancellationToken);

        _initialized = true;
    }

    private async Task LoadCompanyAsync(
        long companyId,
        CancellationToken cancellationToken)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync(
                cancellationToken);

        var company = await db.Companies
            .AsNoTracking()
            .Include(x => x.Address)
            .Where(x =>
                x.CompanyId == companyId &&
                (x.IsDelete ?? 0) == 0)
            .Select(x => new CurrentCompany
            {
                CompanyId = x.CompanyId,
                CompanyName = x.CompanyName ?? string.Empty,
                CompanyNameEng = x.CompanyNameEng ?? string.Empty,
                Owner = x.Owner ?? string.Empty,
                Branch = x.Branch ?? string.Empty,
                TaxId = x.TaxId ?? string.Empty,
                TaxType = x.TaxType ?? string.Empty,
                TaxRate = x.TaxRate,
                AddressId = x.AddressId,

                AddressName = x.Address != null
                    ? x.Address.AddressName ?? string.Empty
                    : string.Empty,

                AddressNo = x.Address != null
                    ? x.Address.AddressNo ?? string.Empty
                    : string.Empty,

                GroupNo = x.Address != null
                    ? x.Address.GroupNo ?? string.Empty
                    : string.Empty,

                Building = x.Address != null
                    ? x.Address.Building ?? string.Empty
                    : string.Empty,

                Lane = x.Address != null
                    ? x.Address.Lane ?? string.Empty
                    : string.Empty,

                Street = x.Address != null
                    ? x.Address.Street ?? string.Empty
                    : string.Empty,

                District = x.Address != null
                    ? x.Address.District ?? string.Empty
                    : string.Empty,

                Amphur = x.Address != null
                    ? x.Address.Amphur ?? string.Empty
                    : string.Empty,

                Province = x.Address != null
                    ? x.Address.Province ?? string.Empty
                    : string.Empty,

                PostalCode = x.Address != null
                    ? x.Address.PostalCode ?? string.Empty
                    : string.Empty,

                Country = x.Address != null
                    ? x.Address.Country ?? string.Empty
                    : string.Empty,

                ContactName = x.Address != null
                    ? x.Address.ContactName ?? string.Empty
                    : string.Empty,

                MobilePhone = x.Address != null
                    ? x.Address.MobilePhone ?? string.Empty
                    : string.Empty,

                Phone1 = x.Address != null
                    ? x.Address.Phone1 ?? string.Empty
                    : string.Empty,

                Phone2 = x.Address != null
                    ? x.Address.Phone2 ?? string.Empty
                    : string.Empty,

                Phone3 = x.Address != null
                    ? x.Address.Phone3 ?? string.Empty
                    : string.Empty,

                Fax = x.Address != null
                    ? x.Address.Fax ?? string.Empty
                    : string.Empty,

                Email1 = x.Address != null
                    ? x.Address.Email1 ?? string.Empty
                    : string.Empty,

                Email2 = x.Address != null
                    ? x.Address.Email2 ?? string.Empty
                    : string.Empty,

                Email3 = x.Address != null
                    ? x.Address.Email3 ?? string.Empty
                    : string.Empty,

                Website = x.Address != null
                    ? x.Address.Website ?? string.Empty
                    : string.Empty,

                BankAccount = x.BankAccount ?? string.Empty,
                BankAccount2 = x.BankAccount2 ?? string.Empty,
                UnderLimit = x.UnderLimit,
                IsMainCompany = x.IsMainCompany
            })
            .FirstOrDefaultAsync(cancellationToken);

        Company = company;

        if (Company is null)
        {
            CompanyId = 0;
        }
    }

    private static long GetLongClaim(
        ClaimsPrincipal principal,
        string claimType)
    {
        return long.TryParse(
            principal.FindFirst(claimType)?.Value,
            out var value)
                ? value
                : 0;
    }
}
