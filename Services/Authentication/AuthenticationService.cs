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

        return BuildLoginUser(user, privilegeCode);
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
