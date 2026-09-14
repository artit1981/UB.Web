using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using ProductEntity = UB.Web.Data.Entities.Product;

namespace UB.Web.Services.Product;

public sealed class ProductService : IProductService
{
    private const string PermissionRoute = "/product";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;

    public ProductService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _permissionService = permissionService;
        _authStateProvider = authStateProvider;
    }

    public async Task<IReadOnlyList<ProductEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Set<ProductEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.ProductCode ?? string.Empty).Contains(keyword) ||
                (x.ProductName ?? string.Empty).Contains(keyword) ||
                (x.ProductNameEng ?? string.Empty).Contains(keyword) ||
                (x.BarCode ?? string.Empty).Contains(keyword));
        }

        return await query
            .OrderBy(x => x.ProductCode)
            .ToListAsync(cancellationToken);
    }


    public async Task<(IReadOnlyList<ProductEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 10, 200);

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query = db.Set<ProductEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0);

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var keyword = searchText.Trim();
            query = query.Where(x =>
                (x.ProductCode ?? string.Empty).Contains(keyword) ||
                (x.ProductName ?? string.Empty).Contains(keyword) ||
                (x.ProductNameEng ?? string.Empty).Contains(keyword) ||
                (x.BarCode ?? string.Empty).Contains(keyword));
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var items = await query
            .OrderBy(x => x.ProductCode)
            .ThenBy(x => x.ProductId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, totalCount);
    }

    public async Task<ProductEntity?> GetByIdAsync(
        long productId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Set<ProductEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProductId == productId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return null;

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<long> SaveAsync(
        ProductEntity item,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        if (item.ProductId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มสินค้า");

        if (item.ProductId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขสินค้า");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        item.ProductCode = item.ProductCode?.Trim();
        item.ProductName = item.ProductName?.Trim();
        item.ProductNameEng = item.ProductNameEng?.Trim();
        item.BarCode = item.BarCode?.Trim();
        item.Remark = item.Remark?.Trim();

        if (string.IsNullOrWhiteSpace(item.ProductCode))
            throw new InvalidOperationException("กรุณาระบุรหัสสินค้า");

        if (string.IsNullOrWhiteSpace(item.ProductName))
            throw new InvalidOperationException("กรุณาระบุชื่อสินค้า");

        if ((item.PriceStandard ?? 0) < 0)
            throw new InvalidOperationException("ราคามาตรฐานต้องมากกว่าหรือเท่ากับ 0");

        if (!item.UnitMainId.HasValue || item.UnitMainId.Value <= 0)
            throw new InvalidOperationException("กรุณาระบุหน่วยขายหลัก");

        if (!item.UnitMainIdBuy.HasValue || item.UnitMainIdBuy.Value <= 0)
            throw new InvalidOperationException("กรุณาระบุหน่วยซื้อหลัก");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<ProductEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.ProductCode == item.ProductCode &&
                         x.ProductId != item.ProductId,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสสินค้าซ้ำ");

            if (item.ProductId == 0)
            {
                item.ProductId =
                    (await db.Set<ProductEntity>()
                        .MaxAsync(x => (long?)x.ProductId, cancellationToken) ?? 0) + 1;

                item.IsDelete = 0;
                item.CreateBy = userId;
                item.CreateTime = DateTime.Now;

                db.Set<ProductEntity>().Add(item);
            }
            else
            {
                var existing = await db.Set<ProductEntity>()
                    .FirstOrDefaultAsync(
                        x => x.ProductId == item.ProductId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (existing is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลสินค้าที่ต้องการแก้ไข");

                CopyEditableFields(item, existing);
                existing.ModifiedBy = userId;
                existing.ModifiedTime = DateTime.Now;
            }

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return item.ProductId;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long productId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบสินค้า");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var item = await db.Set<ProductEntity>()
            .FirstOrDefaultAsync(
                x => x.ProductId == productId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (item is null)
            return;

        item.IsDelete = 1;
        item.ModifiedBy = userId;
        item.ModifiedTime = DateTime.Now;

        await db.SaveChangesAsync(cancellationToken);
    }

    private static void CopyEditableFields(ProductEntity source, ProductEntity target)
    {
        target.ProductCode = source.ProductCode;
        target.ProductName = source.ProductName;
        target.ProductNameEng = source.ProductNameEng;
        target.CostType = source.CostType;
        target.TaxType = source.TaxType;
        target.PriceStandard = source.PriceStandard;
        target.Price1 = source.Price1;
        target.Price2 = source.Price2;
        target.Price3 = source.Price3;
        target.Price4 = source.Price4;
        target.Price5 = source.Price5;
        target.Price6 = source.Price6;
        target.IsProductSet = source.IsProductSet;
        target.IsSN = source.IsSN;
        target.UnitMainId = source.UnitMainId;
        target.UnitSecondId = source.UnitSecondId;
        target.ProductBrandId = source.ProductBrandId;
        target.ProductGroupId = source.ProductGroupId;
        target.ProductTypeId = source.ProductTypeId;
        target.ProductGuaranteeId = source.ProductGuaranteeId;
        target.UnitMainIdBuy = source.UnitMainIdBuy;
        target.Weight = source.Weight;
        target.Size = source.Size;
        target.Generation = source.Generation;
        target.Color = source.Color;
        target.Sku1 = source.Sku1;
        target.Sku2 = source.Sku2;
        target.Sku3 = source.Sku3;
        target.Sku4 = source.Sku4;
        target.Sku5 = source.Sku5;
        target.BarCode = source.BarCode;
        target.Remark = source.Remark;
        target.IsInActive = source.IsInActive;
    }

    private static async Task LoadAuditNamesAsync(
        UBDbContext db,
        ProductEntity item,
        CancellationToken cancellationToken)
    {
        if (item.CreateBy.HasValue && item.CreateBy.Value > 0)
        {
            item.CreateByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == item.CreateBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (item.ModifiedBy == item.CreateBy)
        {
            item.ModifiedByUserName = item.CreateByUserName;
            return;
        }

        if (item.ModifiedBy.HasValue && item.ModifiedBy.Value > 0)
        {
            item.ModifiedByUserName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy.Value && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authStateProvider.GetAuthenticationStateAsync();
        if (state.User.Identity?.IsAuthenticated != true)
            return 0;

        var value = state.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                    ?? state.User.FindFirst("UserId")?.Value;

        return long.TryParse(value, out var id) ? id : 0;
    }
}