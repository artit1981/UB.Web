using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Services.Common;
using VatTypeEntity = UB.Web.Data.Entities.VatType;

namespace UB.Web.Services.VatType;

public sealed class VatTypeService : IVatTypeService
{
    private const string PermissionRoute = "/master/vat-type";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public VatTypeService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService menuPermissionService, AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<VatTypeEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.VatTypes.AsNoTracking().Where(x => x.IsDelete == 0);
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x => (x.VatTypeCode ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword));
        }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.VatTypeCode).ThenBy(x => x.NameThai).ThenBy(x => x.VatTypeId)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        foreach (var item in items) await LoadAuditNamesAsync(db, item, cancellationToken);
        return (items, total);
    }

    public async Task<VatTypeEntity?> GetByIdAsync(long vatTypeId, CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var item = await db.VatTypes.AsNoTracking().FirstOrDefaultAsync(x => x.VatTypeId == vatTypeId && x.IsDelete == 0, cancellationToken);
        if (item is null) return null;
        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(VatTypeEntity vatType, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (vatType.VatTypeId == 0 && !permission.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มรูปแบบภาษี");
        if (vatType.VatTypeId != 0 && !permission.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขรูปแบบภาษี");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = vatType.VatTypeCode?.Trim() ?? string.Empty;
        var nameThai = vatType.NameThai?.Trim() ?? string.Empty;
        var type = (vatType.Type ?? "E").Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(code)) throw new InvalidOperationException("กรุณาระบุรหัสภาษี");
        if (string.IsNullOrWhiteSpace(nameThai)) throw new InvalidOperationException("กรุณาระบุชื่อรูปแบบภาษี");
        if (type is not ("E" or "I" or "N")) throw new InvalidOperationException("ประเภทภาษีไม่ถูกต้อง");
        if (vatType.VatRate < 0 || vatType.VatRate > 100) throw new InvalidOperationException("ข้อมูลต้องมีค่าระหว่าง 0 - 100");
        if (type == "N") vatType.VatRate = 0;

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var duplicate = await db.VatTypes.AsNoTracking().AnyAsync(x => x.IsDelete == 0 && x.VatTypeId != vatType.VatTypeId && x.VatTypeCode == code, cancellationToken);
            if (duplicate) throw new InvalidOperationException("รหัสภาษีนี้มีอยู่แล้วในระบบ");

            vatType.VatTypeCode = code;
            vatType.NameThai = nameThai;
            vatType.NameEng = vatType.NameEng?.Trim();
            vatType.Remark = vatType.Remark?.Trim();
            vatType.Type = type;

            var now = DateTime.Now;
            if (vatType.VatTypeId == 0)
            {
                var id = (await db.VatTypes.MaxAsync(x => (long?)x.VatTypeId, cancellationToken) ?? 0) + 1;
                db.VatTypes.Add(new VatTypeEntity {
                    VatTypeId = id, Type = type, VatRate = vatType.VatRate, VatTypeCode = code,
                    NameThai = nameThai, NameEng = vatType.NameEng, Remark = vatType.Remark,
                    IsInActive = vatType.IsInActive, IsDelete = 0, CreateBy = currentUserId, CreateTime = now
                });
                await db.SaveChangesAsync(cancellationToken);
                vatType.VatTypeId = id;
            }
            else
            {
                var entity = await db.VatTypes.FirstOrDefaultAsync(x => x.VatTypeId == vatType.VatTypeId && x.IsDelete == 0, cancellationToken);
                if (entity is null) throw new InvalidOperationException("ไม่พบข้อมูลรูปแบบภาษีที่ต้องการแก้ไข");
                entity.Type = type; entity.VatRate = vatType.VatRate; entity.VatTypeCode = code;
                entity.NameThai = nameThai; entity.NameEng = vatType.NameEng; entity.Remark = vatType.Remark;
                entity.IsInActive = vatType.IsInActive; entity.ModifiedBy = currentUserId; entity.ModifiedTime = now;
                await db.SaveChangesAsync(cancellationToken);
            }
            await transaction.CommitAsync(cancellationToken);
            return vatType.VatTypeId;
        }
        catch { await transaction.RollbackAsync(cancellationToken); throw; }
    }

    public async Task DeleteAsync(long vatTypeId, CancellationToken cancellationToken = default)
    {
        var permission = await GetPermissionAsync();
        if (!permission.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบรูปแบบภาษี");
        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.VatTypes.FirstOrDefaultAsync(x => x.VatTypeId == vatTypeId && x.IsDelete == 0, cancellationToken);
        if (entity is null) return;
        entity.IsDelete = 1; entity.ModifiedBy = currentUserId; entity.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task LoadAuditNamesAsync(UBDbContext db, VatTypeEntity item, CancellationToken cancellationToken)
    {
        if (item.CreateBy.HasValue && item.CreateBy.Value > 0)
            item.CreateByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == item.CreateBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0)
            item.ModifiedByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0).Select(x => x.UserName).FirstOrDefaultAsync(cancellationToken);
        if (item.ModifiedBy == item.CreateBy) item.ModifiedByUserName = item.CreateByUserName;
    }

    private async Task<MenuItemModel> GetPermissionAsync()
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลรูปแบบภาษี");
        return permission;
    }
    private async Task EnsurePermissionAsync() => _ = await GetPermissionAsync();

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true) return 0;
        var value = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? state.User.FindFirst("UserId")?.Value;
        return long.TryParse(value, out var userId) ? userId : 0;
    }
}
