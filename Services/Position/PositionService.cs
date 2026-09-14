using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Position;
using UB.Web.Services.Common;

using PositionEntity = UB.Web.Data.Entities.Position;

namespace UB.Web.Services.Position;

public sealed class PositionService : IPositionService
{
    private const string PermissionRoute = "/master/position";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public PositionService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<PositionEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลตำแหน่ง");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = from position in db.Set<PositionEntity>().AsNoTracking()
                    join department in db.Set<UB.Web.Data.Entities.Department>().AsNoTracking() on position.DepartmentId equals (long?)department.DepartmentId into departments
                    from department in departments.DefaultIfEmpty()
                    where (position.IsDelete ?? 0) == 0
                    select new PositionEntity { PositionId=position.PositionId, DepartmentId=position.DepartmentId, Code=position.Code, NameThai=position.NameThai, NameEng=position.NameEng, Remark=position.Remark, CreateBy=position.CreateBy, CreateTime=position.CreateTime, ModifiedBy=position.ModifiedBy, ModifiedTime=position.ModifiedTime, IsInActive=position.IsInActive, IsDelete=position.IsDelete, DepartmentName=department == null ? null : department.NameThai };
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.Code ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword) || (x.DepartmentName ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.Code).ThenBy(x => x.NameThai).ThenBy(x => x.PositionId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<PositionEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลตำแหน่ง");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from position in db.Set<PositionEntity>().AsNoTracking()
            join department in db.Set<UB.Web.Data.Entities.Department>().AsNoTracking()
                on position.DepartmentId equals (long?)department.DepartmentId into departments
            from department in departments.DefaultIfEmpty()
            where (position.IsDelete ?? 0) == 0
            select new PositionEntity
            {
                PositionId = position.PositionId,
                DepartmentId = position.DepartmentId,
                Code = position.Code,
                NameThai = position.NameThai,
                NameEng = position.NameEng,
                Remark = position.Remark,
                CreateBy = position.CreateBy,
                CreateTime = position.CreateTime,
                ModifiedBy = position.ModifiedBy,
                ModifiedTime = position.ModifiedTime,
                IsInActive = position.IsInActive,
                IsDelete = position.IsDelete,
                DepartmentName = department == null ? null : department.NameThai
            };

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.Code ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword) ||
                (x.DepartmentName ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.Code)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<PositionEntity?> GetByIdAsync(
        long positionId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลตำแหน่ง");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var position = await db.Set<PositionEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.PositionId == positionId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (position is null)
            return null;

        if (position.DepartmentId.HasValue && position.DepartmentId.Value > 0)
        {
            position.DepartmentName = await db.Set<UB.Web.Data.Entities.Department>()
                .AsNoTracking()
                .Where(x =>
                    x.DepartmentId == position.DepartmentId.Value &&
                    (x.IsDelete ?? 0) == 0)
                .Select(x => x.NameThai)
                .FirstOrDefaultAsync(cancellationToken);
        }

        await LoadAuditNamesAsync(db, position, cancellationToken);
        return position;
    }

    public async Task<IReadOnlyList<PositionDepartmentOption>> GetDepartmentOptionsAsync(
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลตำแหน่ง");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await db.Set<UB.Web.Data.Entities.Department>()
            .AsNoTracking()
            .Where(x =>
                (x.IsDelete ?? 0) == 0 &&
                (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.Code)
            .ThenBy(x => x.NameThai)
            .Select(x => new PositionDepartmentOption
            {
                Id = x.DepartmentId,
                Code = x.Code,
                Name = x.NameThai
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(
        PositionEntity position,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลตำแหน่ง");

        if (position.PositionId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มตำแหน่ง");

        if (position.PositionId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขตำแหน่ง");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = position.Code?.Trim() ?? string.Empty;
        var nameThai = position.NameThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสตำแหน่ง");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อตำแหน่ง");

        if (!position.DepartmentId.HasValue || position.DepartmentId.Value <= 0)
            throw new InvalidOperationException("กรุณาระบุแผนก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<PositionEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.PositionId != position.PositionId &&
                         x.Code == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสตำแหน่งนี้มีอยู่แล้วในระบบ");

            var departmentExists = await db.Set<UB.Web.Data.Entities.Department>()
                .AsNoTracking()
                .AnyAsync(
                    x => x.DepartmentId == position.DepartmentId.Value &&
                         (x.IsDelete ?? 0) == 0,
                    cancellationToken);

            if (!departmentExists)
                throw new InvalidOperationException("ไม่พบแผนกที่เลือก");

            position.Code = code;
            position.NameThai = nameThai;
            position.NameEng = position.NameEng?.Trim();
            position.Remark = position.Remark?.Trim();

            var now = DateTime.Now;
            PositionEntity entity;

            if (position.PositionId == 0)
            {
                // Same role as legacy GenNewID: generate a new PositionID
                // inside the transaction before INSERT.
                var id = (await db.Set<PositionEntity>()
                    .MaxAsync(x => (long?)x.PositionId, cancellationToken) ?? 0) + 1;

                entity = new PositionEntity
                {
                    PositionId = id,
                    DepartmentId = position.DepartmentId,
                    Code = position.Code,
                    NameThai = position.NameThai,
                    NameEng = position.NameEng,
                    Remark = position.Remark,
                    CreateBy = currentUserId,
                    CreateTime = now,
                    IsInActive = position.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Set<PositionEntity>().Add(entity);
                position.PositionId = id;
                position.CreateBy = entity.CreateBy;
                position.CreateTime = entity.CreateTime;
            }
            else
            {
                entity = await db.Set<PositionEntity>()
                    .FirstOrDefaultAsync(
                        x => x.PositionId == position.PositionId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken)
                    ?? throw new InvalidOperationException("ไม่พบข้อมูลตำแหน่งที่ต้องการแก้ไข");

                entity.DepartmentId = position.DepartmentId;
                entity.Code = position.Code;
                entity.NameThai = position.NameThai;
                entity.NameEng = position.NameEng;
                entity.Remark = position.Remark;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;
                entity.IsInActive = position.IsInActive ?? 0;

                position.ModifiedBy = entity.ModifiedBy;
                position.ModifiedTime = entity.ModifiedTime;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return position.PositionId;
    }

    public async Task DeleteAsync(
        long positionId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบตำแหน่ง");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Set<PositionEntity>()
            .FirstOrDefaultAsync(
                x => x.PositionId == positionId &&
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
        PositionEntity position,
        CancellationToken cancellationToken)
    {
        var ids = new List<long>();

        if (position.CreateBy.HasValue && position.CreateBy.Value > 0)
            ids.Add(position.CreateBy.Value);

        if (position.ModifiedBy.HasValue &&
            position.ModifiedBy.Value > 0 &&
            !ids.Contains(position.ModifiedBy.Value))
            ids.Add(position.ModifiedBy.Value);

        if (ids.Count == 0)
            return;

        // Parameterized scalar predicates keep this compatible with SQL Server 2012.
        foreach (var userId in ids)
        {
            var userName = await db.AdminUsers
                .AsNoTracking()
                .Where(x =>
                    x.UserId == userId &&
                    (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            if (position.CreateBy == userId)
                position.CreateByUserName = userName;

            if (position.ModifiedBy == userId)
                position.ModifiedByUserName = userName;
        }

        if (position.ModifiedBy == position.CreateBy)
            position.ModifiedByUserName = position.CreateByUserName;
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
