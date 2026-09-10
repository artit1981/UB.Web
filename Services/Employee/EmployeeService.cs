using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using EmployeeEntity = UB.Web.Data.Entities.Employee;
using UB.Web.Services.Common;

namespace UB.Web.Services.Employee;

public sealed class EmployeeService : IEmployeeService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public EmployeeService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<IReadOnlyList<EmployeeEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");

        if (permission is null)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Employees
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            searchText = searchText.Trim();

            query = query.Where(x =>
                (x.EmpCode ?? string.Empty).Contains(searchText) ||
                (x.Firstname ?? string.Empty).Contains(searchText) ||
                (x.LastName ?? string.Empty).Contains(searchText) ||
                (x.NickName ?? string.Empty).Contains(searchText) ||
                (x.FirstnameEng ?? string.Empty).Contains(searchText) ||
                (x.LastNameEng ?? string.Empty).Contains(searchText));
        }

        return await query
            .OrderBy(x => x.EmpCode)
            .ThenBy(x => x.Firstname)
            .ThenBy(x => x.LastName)
            .ToListAsync(cancellationToken);
    }

    public async Task<EmployeeEntity?> GetByIdAsync(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");

        if (permission is null)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.EmpId == employeeId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);
    }

    public async Task<long> SaveAsync(
        EmployeeEntity employee,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");

        if (permission is null)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์เข้าใช้งานหน้าพนักงาน");

        if (employee.EmpId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์เพิ่มพนักงาน");

        if (employee.EmpId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์แก้ไขพนักงาน");

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        employee.EmpCode = employee.EmpCode?.Trim();
        employee.Title = employee.Title?.Trim();
        employee.Firstname = employee.Firstname?.Trim();
        employee.LastName = employee.LastName?.Trim();
        employee.NickName = employee.NickName?.Trim();
        employee.TitleEng = employee.TitleEng?.Trim();
        employee.FirstnameEng = employee.FirstnameEng?.Trim();
        employee.LastNameEng = employee.LastNameEng?.Trim();
        employee.WorkingStatus = employee.WorkingStatus?.Trim();
        employee.Remark = employee.Remark?.Trim();

        if (string.IsNullOrWhiteSpace(employee.EmpCode))
            throw new InvalidOperationException("กรุณาระบุรหัสพนักงาน");

        if (string.IsNullOrWhiteSpace(employee.Firstname))
            throw new InvalidOperationException("กรุณาระบุชื่อพนักงาน");

        var userId = await GetCurrentUserIdAsync();
        var now = DateTime.Now;

        if (employee.EmpId == 0)
        {
            var duplicate = await db.Employees
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.EmpCode == employee.EmpCode,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("มีรหัสพนักงานนี้อยู่แล้ว");

            var maxId = await db.Employees
                .Select(x => (long?)x.EmpId)
                .MaxAsync(cancellationToken) ?? 0;

            employee.EmpId = maxId + 1;
            employee.IsDelete = 0;
            employee.IsInActive ??= 0;
            employee.CreateTime = now;
            employee.ModifiedTime = now;
            employee.CreateBy = userId;
            employee.ModifiedBy = userId;

            db.Employees.Add(employee);
        }
        else
        {
            var existing = await db.Employees
                .FirstOrDefaultAsync(
                    x => x.EmpId == employee.EmpId &&
                         (x.IsDelete ?? 0) == 0,
                    cancellationToken);

            if (existing is null)
                throw new InvalidOperationException("ไม่พบข้อมูลพนักงาน");

            var duplicate = await db.Employees
                .AsNoTracking()
                .AnyAsync(
                    x => x.EmpId != employee.EmpId &&
                         (x.IsDelete ?? 0) == 0 &&
                         x.EmpCode == employee.EmpCode,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("มีรหัสพนักงานนี้อยู่แล้ว");

            existing.EmpCode = employee.EmpCode;
            existing.Title = employee.Title;
            existing.Firstname = employee.Firstname;
            existing.LastName = employee.LastName;
            existing.TitleEng = employee.TitleEng;
            existing.FirstnameEng = employee.FirstnameEng;
            existing.LastNameEng = employee.LastNameEng;
            existing.NickName = employee.NickName;
            existing.StartDate = employee.StartDate;
            existing.WorkingStatus = employee.WorkingStatus;
            existing.EmpGroupId = employee.EmpGroupId;
            existing.PositionId = employee.PositionId;
            existing.ViewLevel = employee.ViewLevel;
            existing.TerritoryId = employee.TerritoryId;
            existing.AddressId = employee.AddressId;
            existing.HistoryId = employee.HistoryId;
            existing.Commission = employee.Commission;
            existing.CommissionId = employee.CommissionId;
            existing.TargetPerMonth = employee.TargetPerMonth;
            existing.Remark = employee.Remark;
            existing.IsInActive = employee.IsInActive;
            existing.ModifiedTime = now;
            existing.ModifiedBy = userId;
        }

        await db.SaveChangesAsync(cancellationToken);
        return employee.EmpId;
    }

    public async Task DeleteAsync(
        long employeeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync("/employee");

        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException(
                "คุณไม่มีสิทธิ์ลบพนักงาน");

        await using var db =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        var employee = await db.Employees
            .FirstOrDefaultAsync(
                x => x.EmpId == employeeId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (employee is null)
            throw new InvalidOperationException("ไม่พบข้อมูลพนักงาน");

        employee.IsDelete = 1;
        employee.ModifiedTime = DateTime.Now;
        employee.ModifiedBy = await GetCurrentUserIdAsync();

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<long?> GetCurrentUserIdAsync()
    {
        var state =
            await _authenticationStateProvider.GetAuthenticationStateAsync();

        var value = state.User.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId)
            ? userId
            : null;
    }
}
