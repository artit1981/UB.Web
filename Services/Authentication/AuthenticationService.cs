using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using AdminUserEntity = UB.Web.Data.Entities.AdminUser;
using EmployeeEntity = UB.Web.Data.Entities.Employee;
using UB.Web.Models.Authentication;

namespace UB.Web.Services.Authentication;

public sealed class AuthenticationService : IAuthenticationService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly LegacyPasswordService _legacyPasswordService;

    public AuthenticationService(
        IDbContextFactory<UBDbContext> dbFactory,
        LegacyPasswordService legacyPasswordService)
    {
        _dbFactory = dbFactory;
        _legacyPasswordService = legacyPasswordService;
    }

    public async Task<LoginUser?> ValidateLoginAsync(string username, string password)
    {
        username = username.Trim();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            return null;

        await using var db = await _dbFactory.CreateDbContextAsync();

        var user = await db.AdminUsers
            .AsNoTracking()
            .Include(x => x.Employee)
            .FirstOrDefaultAsync(x =>
                x.UserName == username &&
                (x.IsDelete ?? 0) == 0 &&
                (x.IsInActive ?? 0) == 0);

        if (user is null || !_legacyPasswordService.VerifyPassword(user.Password, password))
            return null;

        var privilegeCode = string.Empty;
        if (user.PrivilegeId is > 0)
        {
            privilegeCode = await db.Privileges
                .AsNoTracking()
                .Where(x =>
                    x.PrivilegeId == user.PrivilegeId.Value &&
                    (x.IsDelete ?? 0) == 0 &&
                    (x.IsInActive ?? 0) == 0)
                .Select(x => x.PrivilegeCode)
                .FirstOrDefaultAsync() ?? string.Empty;
        }

        var login = BuildLoginUser(user, privilegeCode);
        login.TenantId = await GetTenantIdAsync(db, user.UserId);
        if (login.TenantId != 1 && !await IsTenantActiveAsync(db, login.TenantId)) return null;   // suspended member
        return login;
    }

    /// <summary>Member (tenant) of the user; users that are not mapped belong to tenant 1. Before the TenantUser table exists everyone is tenant 1.</summary>
    private static async Task<int> GetTenantIdAsync(UBDbContext db, long userId)
    {
        try
        {
            var rows = await db.Database.SqlQueryRaw<int>("SELECT CAST(TenantID AS int) AS Value FROM TenantUser WHERE UserID = {0}", userId).ToListAsync();
            return rows.Count > 0 ? rows[0] : 1;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208) { return 1; }
    }

    private static async Task<bool> IsTenantActiveAsync(UBDbContext db, int tenantId)
    {
        try
        {
            var rows = await db.Database.SqlQueryRaw<int>("SELECT CAST(IsActive AS int) AS Value FROM Tenant WHERE TenantID = {0}", tenantId).ToListAsync();
            return rows.Count == 0 || rows[0] != 0;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208) { return true; }
    }

    private static LoginUser BuildLoginUser(AdminUserEntity user, string privilegeCode)
    {
        var employee = user.Employee;
        var employeeName = employee is null
            ? string.Empty
            : $"{employee.Title}{employee.Firstname} {employee.LastName}".Trim();

        return new LoginUser
        {
            UserId = user.UserId,
            Username = user.UserName ?? string.Empty,
            EmployeeId = user.EmpId ?? 0,
            EmployeeName = employeeName,
            PrivilegeId = user.PrivilegeId ?? 0,
            PrivilegeCode = privilegeCode,
            TerritoryId = employee?.TerritoryId,
            ViewLevel = employee?.ViewLevel ?? 3
        };
    }
}
