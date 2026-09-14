using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Territory;
using UB.Web.Services.Common;
using TerritoryEntity = UB.Web.Data.Entities.Territory;

namespace UB.Web.Services.Territory;

public sealed class TerritoryService : ITerritoryService
{
    private const string Route = "/master/territory";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public TerritoryService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth)
    {
        _dbFactory = dbFactory;
        _permission = permission;
        _auth = auth;
    }

    public async Task<IReadOnlyList<TerritoryEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลทีมขาย");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from t in db.Set<TerritoryEntity>().AsNoTracking()
            join e in db.Employees.AsNoTracking()
                on t.ManagerId equals (long?)e.EmpId into employees
            from e in employees.DefaultIfEmpty()
            where (t.IsDelete ?? 0) == 0
            select new TerritoryEntity
            {
                TerritoryId = t.TerritoryId,
                ManagerId = t.ManagerId,
                CommissionId = t.CommissionId,
                Code = t.Code,
                NameThai = t.NameThai,
                NameEng = t.NameEng,
                Remark = t.Remark,
                CreateBy = t.CreateBy,
                CreateTime = t.CreateTime,
                ModifiedBy = t.ModifiedBy,
                ModifiedTime = t.ModifiedTime,
                IsInActive = t.IsInActive,
                IsDelete = t.IsDelete,
                ManagerName = e == null
                    ? null
                    : ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")).Trim()
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var k = searchText.Trim();
            query = query.Where(x =>
                (x.Code ?? "").Contains(k) ||
                (x.NameThai ?? "").Contains(k) ||
                (x.NameEng ?? "").Contains(k) ||
                (x.ManagerName ?? "").Contains(k));
        }

        return await query
            .OrderBy(x => x.Code)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<(IReadOnlyList<TerritoryEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลทีมขาย");

        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from t in db.Set<TerritoryEntity>().AsNoTracking()
            join e in db.Employees.AsNoTracking()
                on t.ManagerId equals (long?)e.EmpId into employees
            from e in employees.DefaultIfEmpty()
            where (t.IsDelete ?? 0) == 0
            select new TerritoryEntity
            {
                TerritoryId = t.TerritoryId,
                ManagerId = t.ManagerId,
                CommissionId = t.CommissionId,
                Code = t.Code,
                NameThai = t.NameThai,
                NameEng = t.NameEng,
                Remark = t.Remark,
                CreateBy = t.CreateBy,
                CreateTime = t.CreateTime,
                ModifiedBy = t.ModifiedBy,
                ModifiedTime = t.ModifiedTime,
                IsInActive = t.IsInActive,
                IsDelete = t.IsDelete,
                ManagerName = e == null
                    ? null
                    : ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")).Trim()
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var k = searchText.Trim();
            query = query.Where(x =>
                (x.Code ?? "").Contains(k) ||
                (x.NameThai ?? "").Contains(k) ||
                (x.NameEng ?? "").Contains(k) ||
                (x.ManagerName ?? "").Contains(k));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(x => x.Code)
            .ThenBy(x => x.NameThai)
            .ThenBy(x => x.TerritoryId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<TerritoryEntity?> GetByIdAsync(long territoryId, CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลทีมขาย");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var t = await db.Set<TerritoryEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.TerritoryId == territoryId && (x.IsDelete ?? 0) == 0, cancellationToken);

        if (t is null) return null;

        if (t.ManagerId.HasValue && t.ManagerId.Value > 0)
        {
            t.ManagerName = await db.Employees.AsNoTracking()
                .Where(e => e.EmpId == t.ManagerId.Value && (e.IsDelete ?? 0) == 0)
                .Select(e => ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")).Trim())
                .FirstOrDefaultAsync(cancellationToken);
        }

        await LoadAuditNamesAsync(db, t, cancellationToken);
        return t;
    }

    public async Task<IReadOnlyList<TerritoryEmployeeOption>> GetManagerOptionsAsync(CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลทีมขาย");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Employees.AsNoTracking()
            .Where(e => (e.IsDelete ?? 0) == 0 && (e.IsInActive ?? 0) == 0)
            .OrderBy(e => e.EmpCode)
            .Select(e => new TerritoryEmployeeOption
            {
                Id = e.EmpId,
                EmpCode = e.EmpCode,
                Name = ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")).Trim()
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(TerritoryEntity territory, CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลทีมขาย");
        if (territory.TerritoryId == 0 && !menu.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มทีมขาย");
        if (territory.TerritoryId != 0 && !menu.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขทีมขาย");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        territory.Code = territory.Code?.Trim();
        territory.NameThai = territory.NameThai?.Trim();
        territory.NameEng = territory.NameEng?.Trim();
        territory.Remark = territory.Remark?.Trim();

        if (string.IsNullOrWhiteSpace(territory.Code))
            throw new InvalidOperationException("กรุณาระบุรหัสทีมขาย");
        if (string.IsNullOrWhiteSpace(territory.NameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อทีมขาย");
        if (!territory.ManagerId.HasValue || territory.ManagerId.Value <= 0)
            throw new InvalidOperationException("กรุณาระบุหัวหน้าทีม");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<TerritoryEntity>().AsNoTracking().AnyAsync(
                x => (x.IsDelete ?? 0) == 0 &&
                     x.TerritoryId != territory.TerritoryId &&
                     x.Code == territory.Code,
                cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสทีมขายนี้มีอยู่แล้วในระบบ");

            var managerExists = await db.Employees.AsNoTracking().AnyAsync(
                e => e.EmpId == territory.ManagerId.Value &&
                     (e.IsDelete ?? 0) == 0 &&
                     (e.IsInActive ?? 0) == 0,
                cancellationToken);

            if (!managerExists)
                throw new InvalidOperationException("ไม่พบหัวหน้าทีมที่เลือก");

            var now = DateTime.Now;
            if (territory.TerritoryId == 0)
            {
                territory.TerritoryId =
                    (await db.Set<TerritoryEntity>().MaxAsync(x => (long?)x.TerritoryId, cancellationToken) ?? 0) + 1;
                territory.CreateBy = userId;
                territory.CreateTime = now;
                territory.IsInActive ??= 0;
                territory.IsDelete = 0;
                db.Set<TerritoryEntity>().Add(territory);
            }
            else
            {
                var existing = await db.Set<TerritoryEntity>().FirstOrDefaultAsync(
                    x => x.TerritoryId == territory.TerritoryId && (x.IsDelete ?? 0) == 0,
                    cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลทีมขายที่ต้องการแก้ไข");

                existing.Code = territory.Code;
                existing.NameThai = territory.NameThai;
                existing.NameEng = territory.NameEng;
                existing.Remark = territory.Remark;
                existing.ManagerId = territory.ManagerId;
                // Legacy frmTerritory loads CommissionID but disables the control;
                // therefore retain the existing CommissionID on edit.
                existing.ModifiedBy = userId;
                existing.ModifiedTime = now;
                existing.IsInActive = territory.IsInActive ?? 0;
                territory.CreateBy = existing.CreateBy;
                territory.CreateTime = existing.CreateTime;
                territory.ModifiedBy = existing.ModifiedBy;
                territory.ModifiedTime = existing.ModifiedTime;
                territory.CommissionId = existing.CommissionId;
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return territory.TerritoryId;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(long territoryId, CancellationToken cancellationToken = default)
    {
        var menu = await _permission.GetAsync(Route);
        if (menu is null || !menu.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบทีมขาย");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var t = await db.Set<TerritoryEntity>().FirstOrDefaultAsync(
            x => x.TerritoryId == territoryId && (x.IsDelete ?? 0) == 0,
            cancellationToken);

        if (t is null) return;

        t.IsDelete = 1;
        t.ModifiedBy = await GetCurrentUserIdAsync();
        t.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static async Task LoadAuditNamesAsync(UBDbContext db, TerritoryEntity t, CancellationToken ct)
    {
        if (t.CreateBy.HasValue && t.CreateBy.Value > 0)
            t.CreateByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == t.CreateBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName).FirstOrDefaultAsync(ct);

        if (t.ModifiedBy.HasValue && t.ModifiedBy.Value > 0)
            t.ModifiedByUserName = t.ModifiedBy == t.CreateBy
                ? t.CreateByUserName
                : await db.AdminUsers.AsNoTracking()
                    .Where(x => x.UserId == t.ModifiedBy.Value && (x.IsDelete ?? 0) == 0)
                    .Select(x => x.UserName).FirstOrDefaultAsync(ct);
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _auth.GetAuthenticationStateAsync();
        var p = state.User;
        var value = p.FindFirst("UserId")?.Value ?? p.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        return long.TryParse(value, out var id) ? id : 0;
    }
}
