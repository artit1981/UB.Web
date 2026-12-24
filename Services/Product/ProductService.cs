using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Services.RunningFormat;
using System.Globalization;
using ProductEntity = UB.Web.Data.Entities.Product;
using RunningFormatEntity = UB.Web.Data.Entities.RunningFormat;
using UB.Web.Models.Product;
using LocationEntity = UB.Web.Data.Entities.Location;
using LocationDetailEntity = UB.Web.Data.Entities.LocationDetail;
using ProductLocationSEntity = UB.Web.Data.Entities.ProductLocationS;

namespace UB.Web.Services.Product;

public sealed class ProductService : IProductService
{
    private const string PermissionRoute = "/product";

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;
    private readonly UB.Web.Services.Subscription.ISubscriptionService _subscription;

    public ProductService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider,
        UB.Web.Services.Subscription.ISubscriptionService subscription)
    {
        _subscription = subscription;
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

    public async Task<string?> GetNextCodeAsync(
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null || !permission.CanAdd)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var format = await db.RunningFormats
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.MenuId == 22, cancellationToken);

        if (format is null)
            return null;

        var lastNo = 0L;
        if (format.IsReset != 1 && format.RunningCount.GetValueOrDefault() > 0)
        {
            var width = Math.Clamp(format.RunningCount!.Value, 1, 10);
            var codes = await db.Products
                .AsNoTracking()
                .Where(x => (x.IsDelete ?? 0) == 0 && x.ProductCode != null)
                .Select(x => x.ProductCode)
                .ToListAsync(cancellationToken);

            foreach (var code in codes)
            {
                if (string.IsNullOrWhiteSpace(code) || code.Length < width)
                    continue;

                var suffix = code[^width..];
                if (long.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > lastNo)
                    lastNo = value;
            }
        }

        var nextNo = lastNo + 1;
        var result = string.Empty;

        if (!string.Equals(format.FormatFront, "None", StringComparison.OrdinalIgnoreCase))
            result += format.FormatFront ?? string.Empty;

        if (!string.Equals(format.FormatDate, "None", StringComparison.OrdinalIgnoreCase))
        {
            var pattern = (format.FormatDate ?? string.Empty).Replace("mm", "MM", StringComparison.Ordinal);
            var culture = string.Equals(format.FormatYear, "TH", StringComparison.OrdinalIgnoreCase)
                ? new CultureInfo("th-TH")
                : new CultureInfo("en-US");
            result += DateTime.Now.ToString(pattern, culture);
        }

        if (!string.Equals(format.FormatMidle, "None", StringComparison.OrdinalIgnoreCase))
            result += format.FormatMidle ?? string.Empty;

        var count = Math.Clamp(format.RunningCount ?? 0, 0, 10);
        result += count > 0
            ? nextNo.ToString(new string('0', count), CultureInfo.InvariantCulture)
            : nextNo.ToString(CultureInfo.InvariantCulture);

        return result;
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

    public async Task<IReadOnlyList<ProductLocationItem>> GetProductLocationsAsync(
        long productId,
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        if (productId <= 0)
            return [];

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        return await (
            from p in db.Set<ProductLocationSEntity>().AsNoTracking()
            join l in db.Set<LocationEntity>() on p.LocationId equals l.LocationId
            join d in db.Set<LocationDetailEntity>() on p.LocationDetailId equals d.LocationDetailId
            where p.RefId == productId && p.IsDelete == 0
            orderby p.Seq, p.Id
            select new ProductLocationItem
            {
                Id = p.Id,
                Seq = p.Seq,
                LocationId = p.LocationId,
                LocationDetailId = p.LocationDetailId,
                KeepMin = p.KeepMin,
                KeepMax = p.KeepMax,
                IsInactive = p.IsInactive != 0,
                IsMain = p.IsMain ?? string.Empty,
                LocationCode = l.IdCode ?? string.Empty,
                LocationName = l.NameThai ?? string.Empty,
                LocationDetailCode = d.IdCode ?? string.Empty,
                LocationDetailName = d.NameThai ?? string.Empty
            }).ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LocationEntity>> GetLocationsAsync(
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Set<LocationEntity>()
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.IdCode).ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LocationDetailEntity>> GetLocationDetailsAsync(
        CancellationToken cancellationToken = default)
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานข้อมูลสินค้า");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        // the "sum" warehouse (sales-order running format) only shows the sellable total; products are never kept there
        var sumId = await SumLocationIdAsync(db, cancellationToken);
        return await db.Set<LocationDetailEntity>()
            .AsNoTracking()
            .Where(x => x.LocationDetailId != sumId)
            .Join(
                db.Set<LocationEntity>().AsNoTracking()
                    .Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0),
                d => d.RefId,
                l => l.LocationId,
                (d, l) => d)
            .OrderBy(x => x.IdCode).ThenBy(x => x.NameThai)
            .ToListAsync(cancellationToken);
    }

    public async Task<long> SaveAsync(
        ProductEntity item,
        bool useRunningFormat = false,
        CancellationToken cancellationToken = default,
        IReadOnlyList<ProductLocationItem>? productLocations = null)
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

        if (item.ProductId == 0)
            await _subscription.EnsureCanAddAsync("Product", 1, cancellationToken);   // plan limit (trial = 10 products)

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

        if (productLocations is null || productLocations.Count == 0)
            throw new InvalidOperationException("กรุณาระบุคลังสินค้าอย่างน้อย 1 รายการ");

        // SQL Server 2012 does not support OPENJSON. Avoid collection
        // Contains() here because newer EF Core SQL Server providers can
        // translate it to OPENJSON for parameterized collections.
        // Validate each row with scalar parameters so the existing SQL Server
        // 2012 database remains supported.
        await using var validationDb =
            await _dbFactory.CreateDbContextAsync(cancellationToken);

        foreach (var row in productLocations)
        {
            if (row.LocationId <= 0)
                throw new InvalidOperationException("กรุณาระบุคลังเก็บ");

            var validLocation = await validationDb.Set<LocationEntity>()
                .AsNoTracking()
                .AnyAsync(
                    x => x.LocationId == row.LocationId &&
                         (x.IsDelete ?? 0) == 0 &&
                         (x.IsInActive ?? 0) == 0,
                    cancellationToken);

            if (!validLocation)
                throw new InvalidOperationException("ไม่พบคลังเก็บหรือคลังถูกระงับการใช้งาน");

            if (row.LocationDetailId <= 0)
                throw new InvalidOperationException("กรุณาระบุตำแหน่งเก็บ");

            var validLocationDetail = await (
                from d in validationDb.Set<LocationDetailEntity>().AsNoTracking()
                join l in validationDb.Set<LocationEntity>().AsNoTracking()
                    on d.RefId equals l.LocationId
                where d.LocationDetailId == row.LocationDetailId
                      && l.LocationId == row.LocationId
                      && (l.IsDelete ?? 0) == 0
                      && (l.IsInActive ?? 0) == 0
                select d.LocationDetailId
            ).AnyAsync(cancellationToken);

            if (!validLocationDetail)
                throw new InvalidOperationException("ตำแหน่งเก็บไม่อยู่ภายใต้คลังที่เลือก");

            if (row.KeepMin < 0 || row.KeepMax < 0)
                throw new InvalidOperationException("จำนวนจัดเก็บต้องมากกว่าหรือเท่ากับ 0");

            if (row.KeepMax < row.KeepMin)
                throw new InvalidOperationException("จัดเก็บสูงสุดต้องมากกว่าหรือเท่ากับจัดเก็บต่ำสุด");

            if (row.IsMain != "Y")
                row.IsMain = string.Empty;
        }

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var tx = await db.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            // A generated ProductCode is only a preview until the product is saved.
            // Serialize the generation with the RunningFormat row so two users
            // cannot reserve the same running number concurrently.
            if (item.ProductId == 0 && useRunningFormat)
            {
                var format = await db.RunningFormats
                    .FirstOrDefaultAsync(x => x.MenuId == 22, cancellationToken);

                if (format is null)
                    throw new InvalidOperationException(
                        "ไม่พบรูปแบบการสร้างรหัสสินค้าสำหรับ MenuID 22");

                await LockRunningFormatAsync(db, format.MenuId, cancellationToken);
                format = await db.RunningFormats
                    .FirstOrDefaultAsync(x => x.MenuId == 22, cancellationToken);

                if (format is null)
                    throw new InvalidOperationException(
                        "ไม่พบรูปแบบการสร้างรหัสสินค้าสำหรับ MenuID 22");

                var lastNo = format.IsReset == 1
                    ? 0
                    : await GetLastProductRunningNoAsync(
                        db,
                        format.RunningCount.GetValueOrDefault(),
                        cancellationToken);

                item.ProductCode = RunningNumberFormatter.Build(format, lastNo + 1);
            }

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

                if (useRunningFormat)
                {
                    var format = await db.RunningFormats
                        .FirstOrDefaultAsync(x => x.MenuId == 22, cancellationToken);

                    if (format is not null && format.IsReset == 1)
                        format.IsReset = 0;
                }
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

            var sumLoc = await SumLocationIdAsync(db, cancellationToken);
            if (sumLoc > 0 && productLocations!.Any(x => x.LocationDetailId == sumLoc))
                throw new InvalidOperationException("ไม่สามารถเลือกคลังรวมเป็นตำแหน่งเก็บสินค้าได้ (คลังรวมใช้แสดงยอดรวมที่ขายได้) กรุณาเลือกตำแหน่งเก็บจริง");
            await SaveProductLocationsAsync(db, item.ProductId, productLocations!, cancellationToken);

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

    /// <summary>The sum warehouse = RunningFormat.LocationDTLID of the sales order (menu 34); 0 when not set.</summary>
    public static async Task<long> SumLocationIdAsync(UBDbContext db, CancellationToken ct)
        => (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(ISNULL(LocationDTLID, 0) AS bigint) AS Value FROM RunningFormat WHERE MenuID = 34").ToListAsync(ct)).FirstOrDefault();

    private static async Task SaveProductLocationsAsync(
        UBDbContext db,
        long productId,
        IReadOnlyList<ProductLocationItem> rows,
        CancellationToken cancellationToken)
    {
        var existingRows = await db.Set<ProductLocationSEntity>()
            .Where(x => x.RefId == productId && x.IsDelete == 0)
            .ToListAsync(cancellationToken);

        var incomingIds = rows.Where(x => x.Id > 0).Select(x => x.Id).ToHashSet();

        foreach (var existing in existingRows)
        {
            if (!incomingIds.Contains(existing.Id))
                existing.IsDelete = 1;
        }

        var nextId = (await db.Set<ProductLocationSEntity>()
            .MaxAsync(x => (long?)x.Id, cancellationToken) ?? 0) + 1;

        var seq = 1L;
        foreach (var row in rows)
        {
            if (row.Id > 0)
            {
                var existing = existingRows.FirstOrDefault(x => x.Id == row.Id);
                if (existing is null)
                    throw new InvalidOperationException("ไม่พบรายการคลังสินค้าที่ต้องการแก้ไข");

                existing.Seq = seq++;
                existing.LocationId = row.LocationId;
                existing.LocationDetailId = row.LocationDetailId;
                existing.KeepMin = row.KeepMin;
                existing.KeepMax = row.KeepMax;
                existing.IsInactive = row.IsInactive ? 1 : 0;
                existing.IsMain = row.IsMain == "Y" ? "Y" : string.Empty;
            }
            else
            {
                db.Set<ProductLocationSEntity>().Add(new ProductLocationSEntity
                {
                    Id = nextId++,
                    Seq = seq++,
                    RefId = productId,
                    LocationId = row.LocationId,
                    LocationDetailId = row.LocationDetailId,
                    KeepMin = row.KeepMin,
                    KeepMax = row.KeepMax,
                    IsDelete = 0,
                    IsInactive = row.IsInactive ? 1 : 0,
                    IsMain = row.IsMain == "Y" ? "Y" : string.Empty
                });
            }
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
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var item = await db.Set<ProductEntity>()
                .FirstOrDefaultAsync(
                    x => x.ProductId == productId &&
                         (x.IsDelete ?? 0) == 0,
                    cancellationToken);

            if (item is null)
            {
                await tx.CommitAsync(cancellationToken);
                return;
            }

            item.IsDelete = 1;
            item.ModifiedBy = userId;
            item.ModifiedTime = DateTime.Now;

            var productLocations = await db.Set<ProductLocationSEntity>()
                .Where(x => x.RefId == productId && x.IsDelete == 0)
                .ToListAsync(cancellationToken);

            foreach (var row in productLocations)
                row.IsDelete = 1;

            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task LockRunningFormatAsync(
        UBDbContext db,
        long menuId,
        CancellationToken cancellationToken)
    {
        var provider = db.Database.ProviderName ?? string.Empty;

        if (provider.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT MenuID FROM RunningFormat WITH (UPDLOCK, HOLDLOCK) WHERE MenuID = {0}",
                [menuId],
                cancellationToken);
            return;
        }

        if (provider.Contains("MySql", StringComparison.OrdinalIgnoreCase) ||
            provider.Contains("Maria", StringComparison.OrdinalIgnoreCase))
        {
            await db.Database.ExecuteSqlRawAsync(
                "SELECT MenuID FROM RunningFormat WHERE MenuID = {0} FOR UPDATE",
                [menuId],
                cancellationToken);
            return;
        }

        // Serializable is the fallback for providers without a provider-specific
        // row-lock syntax.
        await db.RunningFormats
            .Where(x => x.MenuId == menuId)
            .Select(x => x.MenuId)
            .SingleOrDefaultAsync(cancellationToken);
    }

    private static async Task<long> GetLastProductRunningNoAsync(
        UBDbContext db,
        int runningCount,
        CancellationToken cancellationToken)
    {
        if (runningCount <= 0)
            return 0;

        var width = Math.Clamp(runningCount, 1, 10);
        var codes = await db.Products
            .AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0 && x.ProductCode != null)
            .Select(x => x.ProductCode)
            .ToListAsync(cancellationToken);

        var max = 0L;
        foreach (var code in codes)
        {
            if (string.IsNullOrWhiteSpace(code) || code.Length < width)
                continue;

            var suffix = code[^width..];
            if (long.TryParse(
                    suffix,
                    NumberStyles.None,
                    CultureInfo.InvariantCulture,
                    out var value) && value > max)
            {
                max = value;
            }
        }

        return max;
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