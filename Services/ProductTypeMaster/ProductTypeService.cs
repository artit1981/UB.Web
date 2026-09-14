using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using ProductTypeEntity = UB.Web.Data.Entities.ProductType;

namespace UB.Web.Services.ProductTypeMaster;

public sealed class ProductTypeService : IProductTypeService
{
    private const string PermissionRoute = "/master/product-type";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public ProductTypeService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<ProductTypeEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลประเภทสินค้า");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<ProductTypeEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.IdCode ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.IdCode).ThenBy(x => x.NameThai).ThenBy(x => x.ProductTypeId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ProductTypeEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลประเภทสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Set<ProductTypeEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.IdCode ?? string.Empty).Contains(keyword) ||
                (x.NameThai ?? string.Empty).Contains(keyword) ||
                (x.NameEng ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.IdCode)
            .ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<ProductTypeEntity?> GetByIdAsync(
        long productTypeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลประเภทสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Set<ProductTypeEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProductTypeId == productTypeId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return null;

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(
        ProductTypeEntity productType,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลประเภทสินค้า");

        if (productType.ProductTypeId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มประเภทสินค้า");

        if (productType.ProductTypeId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขประเภทสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = productType.IdCode?.Trim() ?? string.Empty;
        var nameThai = productType.NameThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสประเภทสินค้า");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อประเภทสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<ProductTypeEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.ProductTypeId != productType.ProductTypeId &&
                         x.IdCode == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสประเภทสินค้านี้มีอยู่แล้วในระบบ");

            productType.IdCode = code;
            productType.NameThai = nameThai;
            productType.NameEng = productType.NameEng?.Trim();
            productType.Remark = productType.Remark?.Trim();

            var now = DateTime.Now;

            if (productType.ProductTypeId == 0)
            {
                var id = (await db.Set<ProductTypeEntity>()
                    .MaxAsync(x => (long?)x.ProductTypeId, cancellationToken) ?? 0) + 1;

                var entity = new ProductTypeEntity
                {
                    ProductTypeId = id,
                    IdCode = productType.IdCode,
                    NameThai = productType.NameThai,
                    NameEng = productType.NameEng,
                    Remark = productType.Remark,
                    CreateBy = currentUserId,
                    CreateTime = now,
                    IsInActive = productType.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Set<ProductTypeEntity>().Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                productType.ProductTypeId = id;
            }
            else
            {
                var entity = await db.Set<ProductTypeEntity>()
                    .FirstOrDefaultAsync(
                        x => x.ProductTypeId == productType.ProductTypeId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลประเภทสินค้าที่ต้องการแก้ไข");

                entity.IdCode = productType.IdCode;
                entity.NameThai = productType.NameThai;
                entity.NameEng = productType.NameEng;
                entity.Remark = productType.Remark;
                entity.IsInActive = productType.IsInActive ?? 0;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return productType.ProductTypeId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long productTypeId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลประเภทสินค้า");

        if (!permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบประเภทสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var entity = await db.Set<ProductTypeEntity>()
            .FirstOrDefaultAsync(
                x => x.ProductTypeId == productTypeId &&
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
        ProductTypeEntity item,
        CancellationToken cancellationToken)
    {
        var ids = new[] { item.CreateBy, item.ModifiedBy }
            .Where(x => x.HasValue && x.Value > 0)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        foreach (var userId in ids)
        {
            var userName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == userId && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            if (item.CreateBy == userId)
                item.CreateByUserName = userName;
            if (item.ModifiedBy == userId)
                item.ModifiedByUserName = userName;
        }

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
