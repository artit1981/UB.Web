using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using ProductBrandEntity = UB.Web.Data.Entities.ProductBrand;

namespace UB.Web.Services.ProductBrandMaster;

public sealed class ProductBrandService : IProductBrandService
{
    private const string PermissionRoute = "/master/product-brand";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public ProductBrandService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<(IReadOnlyList<ProductBrandEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลยี่ห้อสินค้า");
        page = Math.Max(1, page); pageSize = pageSize is 25 or 50 or 100 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var query = db.Set<ProductBrandEntity>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(searchText)) { var keyword = searchText.Trim(); query = query.Where(x => (x.IdCode ?? string.Empty).Contains(keyword) || (x.NameThai ?? string.Empty).Contains(keyword) || (x.NameEng ?? string.Empty).Contains(keyword)); }
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderBy(x => x.IdCode).ThenBy(x => x.NameThai).ThenBy(x => x.ProductBrandId).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        return (items, total);
    }

    public async Task<IReadOnlyList<ProductBrandEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลยี่ห้อสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var query =
            from brand in db.Set<ProductBrandEntity>().AsNoTracking()
            where (brand.IsDelete ?? 0) == 0
            select brand;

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

    public async Task<ProductBrandEntity?> GetByIdAsync(
        long productBrandId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลยี่ห้อสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var brand = await db.Set<ProductBrandEntity>()
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.ProductBrandId == productBrandId &&
                     (x.IsDelete ?? 0) == 0,
                cancellationToken);

        if (brand is null)
            return null;

        await LoadAuditNamesAsync(db, brand, cancellationToken);
        return brand;
    }

    public async Task<long> SaveAsync(
        ProductBrandEntity productBrand,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลยี่ห้อสินค้า");

        if (productBrand.ProductBrandId == 0 && !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มยี่ห้อสินค้า");

        if (productBrand.ProductBrandId != 0 && !permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขยี่ห้อสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = productBrand.IdCode?.Trim() ?? string.Empty;
        var nameThai = productBrand.NameThai?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(code))
            throw new InvalidOperationException("กรุณาระบุรหัสยี่ห้อสินค้า");

        if (string.IsNullOrWhiteSpace(nameThai))
            throw new InvalidOperationException("กรุณาระบุชื่อยี่ห้อสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var duplicate = await db.Set<ProductBrandEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => (x.IsDelete ?? 0) == 0 &&
                         x.ProductBrandId != productBrand.ProductBrandId &&
                         x.IdCode == code,
                    cancellationToken);

            if (duplicate)
                throw new InvalidOperationException("รหัสยี่ห้อสินค้านี้มีอยู่แล้วในระบบ");

            productBrand.IdCode = code;
            productBrand.NameThai = nameThai;
            productBrand.NameEng = productBrand.NameEng?.Trim();
            productBrand.Remark = productBrand.Remark?.Trim();

            var now = DateTime.Now;

            if (productBrand.ProductBrandId == 0)
            {
                var id = (await db.Set<ProductBrandEntity>()
                    .MaxAsync(x => (long?)x.ProductBrandId, cancellationToken) ?? 0) + 1;

                var entity = new ProductBrandEntity
                {
                    ProductBrandId = id,
                    IdCode = productBrand.IdCode,
                    NameThai = productBrand.NameThai,
                    NameEng = productBrand.NameEng,
                    Remark = productBrand.Remark,
                    CreateBy = currentUserId,
                    CreateTime = now,
                    IsInActive = productBrand.IsInActive ?? 0,
                    IsDelete = 0
                };

                db.Set<ProductBrandEntity>().Add(entity);
                await db.SaveChangesAsync(cancellationToken);
                productBrand.ProductBrandId = id;
            }
            else
            {
                var entity = await db.Set<ProductBrandEntity>()
                    .FirstOrDefaultAsync(
                        x => x.ProductBrandId == productBrand.ProductBrandId &&
                             (x.IsDelete ?? 0) == 0,
                        cancellationToken);

                if (entity is null)
                    throw new InvalidOperationException("ไม่พบข้อมูลยี่ห้อสินค้าที่ต้องการแก้ไข");

                entity.IdCode = productBrand.IdCode;
                entity.NameThai = productBrand.NameThai;
                entity.NameEng = productBrand.NameEng;
                entity.Remark = productBrand.Remark;
                entity.IsInActive = productBrand.IsInActive ?? 0;
                entity.ModifiedBy = currentUserId;
                entity.ModifiedTime = now;

                await db.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return productBrand.ProductBrandId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task DeleteAsync(
        long productBrandId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _menuPermissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าข้อมูลยี่ห้อสินค้า");

        if (!permission.CanDelete)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบยี่ห้อสินค้า");

        var currentUserId = await GetCurrentUserIdAsync();
        if (currentUserId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var entity = await db.Set<ProductBrandEntity>()
            .FirstOrDefaultAsync(
                x => x.ProductBrandId == productBrandId &&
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
        ProductBrandEntity brand,
        CancellationToken cancellationToken)
    {
        var ids = new[] { brand.CreateBy, brand.ModifiedBy }
            .Where(x => x.HasValue && x.Value > 0)
            .Select(x => x!.Value)
            .Distinct()
            .ToList();

        if (ids.Count == 0)
            return;

        // SQL Server 2012 compatible: do not use ids.Contains(...) here.
        // EF Core 9 can translate collection Contains to OPENJSON(), which
        // is not available on SQL Server 2012. Resolve each audit user with
        // a scalar parameterized predicate instead.
        foreach (var userId in ids)
        {
            var userName = await db.AdminUsers
                .AsNoTracking()
                .Where(x => x.UserId == userId && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);

            if (brand.CreateBy == userId)
                brand.CreateByUserName = userName;

            if (brand.ModifiedBy == userId)
                brand.ModifiedByUserName = userName;
        }

        if (brand.ModifiedBy == brand.CreateBy)
            brand.ModifiedByUserName = brand.CreateByUserName;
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
