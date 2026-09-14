using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UnitEntity = UB.Web.Data.Entities.Unit;
using UB.Web.Services.Common;

namespace UB.Web.Services.Unit;

public sealed class UnitService : IUnitService
{
    private const string PermissionRoute = "/master/unit";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public UnitService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<UnitEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลหน่วยนับ");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Units.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.UnitCode ?? string.Empty).Contains(keyword) || (x.CodeThai ?? string.Empty).Contains(keyword) || (x.CodeEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.UnitCode).ThenBy(x => x.CodeThai).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<UnitEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลหน่วยนับ");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Units
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.UnitCode ?? string.Empty).Contains(keyword) ||
                (x.CodeThai ?? string.Empty).Contains(keyword) ||
                (x.CodeEng ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.UnitCode)
            .ThenBy(x => x.CodeThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<UnitEntity?> GetByIdAsync(
        long unitId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลหน่วยนับ");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var unit = await db.Units
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.UnitId == unitId && (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (unit is null)
            return null;

        await LoadAuditNamesAsync(db, unit, cancellationToken);
        return unit;
    }

    public async Task<long> SaveAsync(
        UnitEntity unit,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลหน่วยนับ");

        if (unit.UnitId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มหน่วยนับ");

        if (unit.UnitId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขหน่วยนับ");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = unit.UnitCode?.Trim() ?? string.Empty;
        var nameThai = unit.CodeThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสหน่วยนับ");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อหน่วยนับ");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Units
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.UnitId != unit.UnitId &&
                         x.UnitCode == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสหน่วยนับนี้มีอยู่แล้วในระบบ");

            unit.UnitCode = code;
            unit.CodeThai = nameThai;
            unit.CodeEng = unit.CodeEng?.Trim();
            unit.Remark = unit.Remark?.Trim();

            var now = DateTime.Now;

            if (unit.UnitId == 0)
            {
                var id = (await db.Units
                    .MaxAsync(x => (long?)x.UnitId, cancellationToken) ?? 0) + 1;

                var entity = new UnitEntity
                {
                    UnitId = id,
                    UnitCode = unit.UnitCode,
                    CodeThai = unit.CodeThai,
                    CodeEng = unit.CodeEng,
                    Remark = unit.Remark,
                    CreateBy = currentUserId,
                    CreateTime = now,
                    IsInActive = unit.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Units.Add(entity);
                unit.UnitId = id;
                unit.CreateBy = currentUserId;
                unit.CreateTime = now;
            }
            else
            {
                var entity = await db.Units
                    .FirstOrDefaultAsync(
                        x => x.UnitId == unit.UnitId && (x.IsDelete ?? 0) == 0,
                        cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลหน่วยนับที่ต้องการแก้ไข");

                entity.UnitCode = unit.UnitCode;
                entity.CodeThai = unit.CodeThai;
                entity.CodeEng = unit.CodeEng;
                entity.Remark = unit.Remark;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;
                entity.IsInActive = unit.IsInActive ?? 0;

                unit.ModifiedBy = currentUserId;
                unit.ModifiedTime = now;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return unit.UnitId;
    }

    public async Task DeleteAsync(
        long unitId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบหน่วยนับ");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Units
            .FirstOrDefaultAsync(
                x => x.UnitId == unitId && (x.IsDelete ?? 0) == 0,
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
        UnitEntity unit,
        CancellationToken cancellationToken)
    {
        var ids = new List<long>();

        if (unit.CreateBy.HasValue && unit.CreateBy.Value > 0)
            ids.Add(unit.CreateBy.Value);

        if (unit.ModifiedBy.HasValue &&
            unit.ModifiedBy.Value > 0 &&
            !ids.Contains(unit.ModifiedBy.Value))
            ids.Add(unit.ModifiedBy.Value);

        foreach (var userId in ids)
        {
            var userName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == userId && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            if (unit.CreateBy == userId)
                unit.CreateByUserName = userName;

            if (unit.ModifiedBy == userId)
                unit.ModifiedByUserName = userName;
        }

        if (unit.ModifiedBy == unit.CreateBy)
            unit.ModifiedByUserName = unit.CreateByUserName;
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
