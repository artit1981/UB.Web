using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Models.Privilege;
using UB.Web.Services.Common;

namespace UB.Web.Services.Privilege;

public sealed class PrivilegeService : IPrivilegeService
{
    private const string PermissionRoute = "/master/privilege";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public PrivilegeService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<PrivilegeListItem> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        // Privilege stores one row per MenuID, so the list must be grouped by
        // PrivilegeID only. Grouping by all columns can still return duplicate
        // groups when historical rows contain different audit/metadata values.
        var query = db.Privileges.AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0)
            .GroupBy(x => x.PrivilegeId)
            .Select(g => new PrivilegeListItem
            {
                PrivilegeId = g.Key,
                PrivilegeCode = g.Max(x => x.PrivilegeCode),
                Remark = g.Max(x => x.Remark),
                IsInActive = g.Max(x => x.IsInActive) ?? 0,
                CreateBy = g.Min(x => x.CreateBy),
                CreateTime = g.Min(x => x.CreateTime),
                ModifiedBy = g.Max(x => x.ModifiedBy),
                ModifiedTime = g.Max(x => x.ModifiedTime)
            });

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.PrivilegeCode ?? string.Empty).Contains(keyword) ||
                (x.Remark ?? string.Empty).Contains(keyword));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(x => x.PrivilegeCode)
            .ThenBy(x => x.PrivilegeId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        foreach (var item in items)
            await LoadAuditNamesAsync(db, item, cancellationToken);

        return (items, total);
    }

    public async Task<(PrivilegeListItem? Item, IReadOnlyList<PrivilegeMenuRow> Menus)> GetByIdAsync(
        long privilegeId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        // Legacy InitailData reads the first Privilege row for the group.
        // Keep that behavior instead of grouping by every column, because audit
        // values can differ across MenuID rows and must not create duplicate groups.
        var item = await db.Privileges.AsNoTracking()
            .Where(x => x.PrivilegeId == privilegeId && (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.MenuId)
            .Select(x => new PrivilegeListItem
            {
                PrivilegeId = x.PrivilegeId,
                PrivilegeCode = x.PrivilegeCode,
                Remark = x.Remark,
                IsInActive = x.IsInActive ?? 0,
                CreateBy = x.CreateBy,
                CreateTime = x.CreateTime,
                ModifiedBy = x.ModifiedBy,
                ModifiedTime = x.ModifiedTime
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is not null)
            await LoadAuditNamesAsync(db, item, cancellationToken);

        var menus = await GetMenuRowsInternalAsync(db, privilegeId, cancellationToken);
        return (item, menus);
    }

    public async Task<IReadOnlyList<PrivilegeMenuRow>> GetMenuRowsAsync(
        long privilegeId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await GetMenuRowsInternalAsync(db, privilegeId, cancellationToken);
    }

    private static async Task<List<PrivilegeMenuRow>> GetMenuRowsInternalAsync(
        UBDbContext db, long privilegeId, CancellationToken cancellationToken)
    {
        var existing = privilegeId > 0
            ? await db.Privileges.AsNoTracking()
                .Where(x => x.PrivilegeId == privilegeId && (x.IsDelete ?? 0) == 0)
                .ToDictionaryAsync(x => x.MenuId, x => x, cancellationToken)
            : new Dictionary<long, UB.Web.Data.Entities.Privilege>();

        var menus = await db.Menus.AsNoTracking()
            .OrderBy(x => x.System)
            .ThenBy(x => x.Module)
            .ThenBy(x => x.MenuDisplay)
            .Select(x => new
            {
                x.MenuId, x.ShowMode, x.System, x.Module, x.MenuDisplay,
                x.IsVisible, x.IsEnable, x.IsAdd, x.IsEdit, x.IsDelete,
                x.IsPrint, x.IsImport, x.IsCreateQuick, x.IsCopy, x.IsAssign, x.IsConvert
            })
            .ToListAsync(cancellationToken);

        return menus.Select(menu =>
        {
            existing.TryGetValue(menu.MenuId, out var saved);
            return new PrivilegeMenuRow
            {
                MenuId = menu.MenuId,
                ShowMode = menu.ShowMode,
                System = menu.System,
                Module = menu.Module,
                MenuDisplay = menu.MenuDisplay,
                IsVisible = menu.IsVisible ?? false,
                IsEnable = menu.IsEnable ?? false,
                IsAdd = menu.IsAdd ?? false,
                IsEdit = menu.IsEdit ?? false,
                IsDelete = menu.IsDelete ?? false,
                IsPrint = menu.IsPrint ?? false,
                IsImport = menu.IsImport ?? false,
                IsCreateQuick = menu.IsCreateQuick ?? false,
                IsCopy = menu.IsCopy ?? false,
                IsAssign = menu.IsAssign ?? false,
                IsConvert = menu.IsConvert ?? false,
                PrivilegeData = saved?.PrivilegeData ?? 0,
                IsNew = saved is null
            };
        }).ToList();
    }

    public async Task<long> SaveAsync(
        PrivilegeListItem privilege,
        IReadOnlyList<PrivilegeMenuRow> menus,
        CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (privilege.PrivilegeId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มกลุ่มสิทธิ");
        if (privilege.PrivilegeId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขกลุ่มสิทธิ");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = privilege.PrivilegeCode?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุชื่อกลุ่มสิทธิ");

        if (menus.Count == 0)
            throw new InvalidOperationException("ไม่พบรายการเมนูสำหรับกำหนดสิทธิ");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Privileges.AsNoTracking()
                .AnyAsync(x => (x.IsDelete ?? 0) == 0 &&
                               x.PrivilegeCode == code &&
                               x.PrivilegeId != privilege.PrivilegeId,
                    cancellationToken);
            if (duplicate)
                throw new InvalidOperationException("ชื่อกลุ่มสิทธินี้มีอยู่แล้วในระบบ");

            var now = DateTime.Now;
            var id = privilege.PrivilegeId;

            if (id == 0)
                id = (await db.Privileges.MaxAsync(x => (long?)x.PrivilegeId, cancellationToken) ?? 0) + 1;

            var existing = await db.Privileges
                .Where(x => x.PrivilegeId == id && (x.IsDelete ?? 0) == 0)
                .ToDictionaryAsync(x => x.MenuId, x => x, cancellationToken);

            foreach (var row in menus)
            {
                if (existing.TryGetValue(row.MenuId, out var entity))
                {
                    entity.PrivilegeCode = code;
                    entity.Remark = privilege.Remark?.Trim();
                    entity.PrivilegeData = row.PrivilegeData;
                    entity.IsInActive = privilege.IsInActive;
                    entity.ModifiedBy = currentUserId;
                    entity.ModifiedTime = now;
                }
                else
                {
                    db.Privileges.Add(new UB.Web.Data.Entities.Privilege
                    {
                        PrivilegeId = id,
                        MenuId = row.MenuId,
                        PrivilegeCode = code,
                        Remark = privilege.Remark?.Trim(),
                        PrivilegeData = row.PrivilegeData,
                        IsInActive = privilege.IsInActive,
                        IsDelete = 0,
                        CreateBy = currentUserId,
                        CreateTime = now
                    });
                }
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return id;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(long privilegeId, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (!permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบกลุ่มสิทธิ");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var entities = await db.Privileges
                .Where(x => x.PrivilegeId == privilegeId && (x.IsDelete ?? 0) == 0)
                .ToListAsync(cancellationToken);

            if (entities.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                return;
            }

            var now = DateTime.Now;
            foreach (var entity in entities)
            {
                entity.IsDelete = 1;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<MenuItemModel> GetPermissionAsync()
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้ากลุ่มสิทธิ");
        return permission;
    }

    private async Task EnsurePermissionAsync() => _ = await GetPermissionAsync();

    private static async Task LoadAuditNamesAsync(
        UBDbContext db, PrivilegeListItem item, CancellationToken cancellationToken)
    {
        if (item.CreateBy is > 0)
            item.CreateByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.CreateBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);

        if (item.ModifiedBy is > 0)
            item.ModifiedByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);

        if (item.ModifiedBy == item.CreateBy)
            item.ModifiedByUserName = item.CreateByUserName;
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        var user = state.User;
        if (user.Identity?.IsAuthenticated != true)
            return 0;

        var value = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? user.FindFirst("UserId")?.Value;
        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
