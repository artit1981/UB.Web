using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Authentication;

namespace UB.Web.Services.Authentication;

public sealed class AuthenticationService
    : IAuthenticationService
{
    private readonly IDbContextFactory<UBDbContext>
        _dbFactory;

    private readonly LegacyPasswordService
        _legacyPasswordService;

    public AuthenticationService(
        IDbContextFactory<UBDbContext> dbFactory,
        LegacyPasswordService legacyPasswordService)
    {
        _dbFactory = dbFactory;
        _legacyPasswordService =
            legacyPasswordService;
    }

    public async Task<LoginUser?> ValidateLoginAsync(
        string username,
        string password)
    {
        username = username.Trim();

        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password))
        {
            return null;
        }

        await using var db =
            await _dbFactory.CreateDbContextAsync();

        var user = await db.AdminUsers
            .AsNoTracking()
            .Include(x => x.Employee)
            .Include(x => x.Privilege)
            .FirstOrDefaultAsync(x =>
                x.UserName == username &&
                (x.IsDelete ?? 0) == 0 &&
                (x.IsInActive ?? 0) == 0);

        if (user is null)
        {
            return null;
        }

        if (!VerifyPassword(user, password))
        {
            return null;
        }

        return BuildLoginUser(user);
    }

    private bool VerifyPassword(
        AdminUser user,
        string password)
    {
        return _legacyPasswordService.VerifyPassword(
            user.Password,
            password);
    }

    private static LoginUser BuildLoginUser(
        AdminUser user)
    {
        var employee = user.Employee;
        var privilege = user.Privilege;

        var employeeName =
            employee is null
                ? string.Empty
                : $"{employee.Title}" +
                  $"{employee.Firstname} " +
                  $"{employee.LastName}".Trim();

        return new LoginUser
        {
            UserId = user.UserId,

            Username = user.UserName ?? string.Empty,

            EmployeeId = user.EmpId ?? 0,

            EmployeeName = employeeName,

            PrivilegeId = user.PrivilegeId ?? 0,

            PrivilegeCode =
                privilege?.PrivilegeCode
                ?? string.Empty,

            TerritoryId =
                employee?.TerritoryId,

            ViewLevel =
                employee?.ViewLevel ?? 3
        };
    }
}