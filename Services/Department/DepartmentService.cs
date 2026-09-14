using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Department;
using UB.Web.Services.Common;

using DepartmentEntity = UB.Web.Data.Entities.Department;

namespace UB.Web.Services.Department;

public sealed class DepartmentService : IDepartmentService
{
    private const string PermissionRoute = "/master/department";
    private const string RefTable = "Department";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public DepartmentService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<IReadOnlyList<DepartmentEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลแผนก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from department in db.Set<DepartmentEntity>().AsNoTracking()
            join employee in db.Employees.AsNoTracking()
                on department.ManagerId equals (long?)employee.EmpId into employees
            from employee in employees.DefaultIfEmpty()
            where (department.IsDelete ?? 0) == 0
            select new DepartmentEntity
            {
                DepartmentId = department.DepartmentId,
                ManagerId = department.ManagerId,
                Code = department.Code,
                NameThai = department.NameThai,
                NameEng = department.NameEng,
                Remark = department.Remark,
                CreateBy = department.CreateBy,
                CreateTime = department.CreateTime,
                ModifiedBy = department.ModifiedBy,
                ModifiedTime = department.ModifiedTime,
                IsInActive = department.IsInActive,
                IsDelete = department.IsDelete,
                ManagerName = employee == null
                    ? null
                    : ((employee.Title ?? "") + " " +
                       (employee.Firstname ?? "") + " " +
                       (employee.LastName ?? "")).Trim()
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.Code ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword) ||
                (x.ManagerName ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.Code)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<DepartmentEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลแผนก");

        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from department in db.Set<DepartmentEntity>().AsNoTracking()
            join employee in db.Employees.AsNoTracking()
                on department.ManagerId equals (long?)employee.EmpId into employees
            from employee in employees.DefaultIfEmpty()
            where (department.IsDelete ?? 0) == 0
            select new DepartmentEntity
            {
                DepartmentId = department.DepartmentId,
                ManagerId = department.ManagerId,
                Code = department.Code,
                NameThai = department.NameThai,
                NameEng = department.NameEng,
                Remark = department.Remark,
                CreateBy = department.CreateBy,
                CreateTime = department.CreateTime,
                ModifiedBy = department.ModifiedBy,
                ModifiedTime = department.ModifiedTime,
                IsInActive = department.IsInActive,
                IsDelete = department.IsDelete,
                ManagerName = employee == null
                    ? null
                    : ((employee.Title ?? "") + " " +
                       (employee.Firstname ?? "") + " " +
                       (employee.LastName ?? "")).Trim()
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.Code ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword) ||
                (x.ManagerName ?? string.Empty).Contains(keyword));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(x => x.Code)
            .ThenBy(x => x.DepartmentId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<DepartmentEntity?> GetByIdAsync(
        long departmentId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลแผนก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var department = await db.Set<DepartmentEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.DepartmentId == departmentId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (department is null)
            return null;

        if (department.ManagerId.HasValue && department.ManagerId.Value > 0)
        {
            department.ManagerName = await db.Employees
                .AsNoTracking()
                .Where(x =>
                    x.EmpId == department.ManagerId.Value &&
                    (x.IsDelete ?? 0) == 0)
                .Select(x =>
                    ((x.Title ?? "") + " " +
                     (x.Firstname ?? "") + " " +
                     (x.LastName ?? "")).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }

        await LoadAuditNamesAsync(db, department, cancellationToken);
        return department;
    }

    public async Task<IReadOnlyList<DepartmentManagerOption>> GetManagerOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลแผนก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Employees
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.EmpCode)
            .ThenBy(x => x.Firstname)
            .ThenBy(x => x.LastName)
            .Select(x => new DepartmentManagerOption
            {
                Id = x.EmpId,
                Code = x.EmpCode,
                Name = ((x.Title ?? "") + " " +
                        (x.Firstname ?? "") + " " +
                        (x.LastName ?? "")).Trim()
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(
        DepartmentEntity department,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลแผนก");

        if (department.DepartmentId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มแผนก");

        if (department.DepartmentId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขแผนก");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = department.Code?.Trim() ?? string.Empty;
        var nameThai = department.NameThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสแผนก");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อแผนก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<DepartmentEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.DepartmentId != department.DepartmentId &&
                         x.Code == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสแผนกนี้มีอยู่แล้วในระบบ");

            department.Code = code;
            department.NameThai = nameThai;
            department.NameEng = department.NameEng?.Trim();
            department.Remark = department.Remark?.Trim();

            var now = DateTime.Now;
            DepartmentEntity entity;

            if (department.DepartmentId == 0)
            {
                var id = (await db.Set<DepartmentEntity>()
                    .MaxAsync(x => (long?)x.DepartmentId, cancellationToken) ?? 0) + 1;

                entity = new DepartmentEntity
                {
                    DepartmentId = id,
                    ManagerId = department.ManagerId,
                    Code = department.Code,
                    NameThai = department.NameThai,
                    NameEng = department.NameEng,
                    Remark = department.Remark,
                    CreateBy = currentUserId,
                    CreateTime = now,
                    IsInActive = department.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Set<DepartmentEntity>().Add(entity);
                department.DepartmentId = id;
                department.CreateBy = entity.CreateBy;
                department.CreateTime = entity.CreateTime;
            }
            else
            {
                entity = await db.Set<DepartmentEntity>()
                    .FirstOrDefaultAsync(
                        x => x.DepartmentId == department.DepartmentId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลแผนกที่ต้องการแก้ไข");

                entity.ManagerId = department.ManagerId;
                entity.Code = department.Code;
                entity.NameThai = department.NameThai;
                entity.NameEng = department.NameEng;
                entity.Remark = department.Remark;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;
                entity.IsInActive = department.IsInActive ?? 0;

                department.ModifiedBy = entity.ModifiedBy;
                department.ModifiedTime = entity.ModifiedTime;
            }

            await db.SaveChangesAsync(cancellationToken);

            // Legacy frmDepartment saves NoteDAO rows as part of Save().
            // The shared NoteService keeps the same RefTable/RefID model.
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return department.DepartmentId;
    }

    public async Task DeleteAsync(
        long departmentId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบแผนก");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Set<DepartmentEntity>()
            .FirstOrDefaultAsync(
                x => x.DepartmentId == departmentId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (entity is null)
            return;

        entity.IsDelete = 1;
        entity.ModifiedBy = currentUserId;
        entity.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        DepartmentEntity department,
        CancellationToken cancellationToken)
    {
        if (department.CreateBy.HasValue)
        {
            department.CreateByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x =>
                    x.UserId == department.CreateBy.Value &&
                    (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (department.ModifiedBy.HasValue)
        {
            department.ModifiedByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x =>
                    x.UserId == department.ModifiedBy.Value &&
                    (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        var principal = state.User;

        var value =
            principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ??
            principal.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
