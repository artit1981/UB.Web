using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.ProductStock;

public sealed class UpdateStockRow
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public long LocationId { get; set; }
    public string Location { get; set; } = "";
    public long UnitId { get; set; }
    public string Unit { get; set; } = "";
    public long Units { get; set; }
    public int IsSn { get; set; }
}

public sealed class UpdateStockLogRow
{
    public string Location { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Units { get; set; }
    public string OrderBy { get; set; } = "";
    public DateTime? LogTime { get; set; }
}

public interface IUpdateStockService
{
    Task<IReadOnlyList<UpdateStockRow>> GetRowsAsync(long categoryId, long typeId, long groupId, long brandId, string? search = null, CancellationToken ct = default);
    Task<IReadOnlyList<UpdateStockLogRow>> GetLogAsync(long productId, long unitId, long locationId, CancellationToken ct = default);
    /// <summary>Add (+) or remove (−) <paramref name="units"/> of the row's unit at its location; optionally also on the sum-stock location.</summary>
    Task AdjustAsync(long productId, long unitId, long locationId, long units, bool alsoSumStock, string? serialText = null, CancellationToken ct = default);
}

/// <summary>
/// Update stock / ปรับสต๊อก (legacy frmUpdateStock + frmUpdateStockDTL): manual +/- adjustment of Product_Stock for one
/// product / unit / location, logged in Product_Stock_Log with OrderCode 'UpdateStock'. Serial-number products take one S/N per piece.
/// </summary>
public sealed class UpdateStockService : IUpdateStockService
{
    private const string Route = "/update-stock";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider _auth;

    public UpdateStockService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    public async Task<IReadOnlyList<UpdateStockRow>> GetRowsAsync(long categoryId, long typeId, long groupId, long brandId, string? search = null, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าปรับสต๊อก");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<UpdateStockRow>(
            "SELECT CAST(a.ProductID AS bigint) AS ProductId, ISNULL(b.ProductCode, '') AS ProductCode, ISNULL(b.ProductName, '') AS ProductName, " +
            "CAST(a.LocationDTLID AS bigint) AS LocationId, ISNULL(c.NameThai, '') AS Location, CAST(a.UnitID AS bigint) AS UnitId, ISNULL(d.CodeThai, '') AS Unit, " +
            "CAST(a.Units AS bigint) AS Units, CAST(ISNULL(b.IsSN, 0) AS int) AS IsSn " +
            "FROM Product_Stock a LEFT JOIN Product b ON a.ProductID = b.ProductID " +
            "LEFT JOIN Product_LocationDTL c ON a.LocationDTLID = c.LocationDTLID LEFT JOIN Product_Unit d ON a.UnitID = d.UnitID " +
            "WHERE ({0} = 0 OR b.ProductCategoryID = {0}) AND ({1} = 0 OR b.ProductTypeID = {1}) AND ({2} = 0 OR b.ProductGroupID = {2}) AND ({3} = 0 OR b.ProductBrandID = {3}) " +
            "AND ({4} = '' OR b.ProductCode LIKE '%' + {4} + '%' OR b.ProductName LIKE '%' + {4} + '%' OR b.BarCode LIKE '%' + {4} + '%') " +
            "ORDER BY b.ProductCode, b.ProductName, c.NameThai, d.CodeThai", categoryId, typeId, groupId, brandId, (search ?? "").Trim()).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<UpdateStockLogRow>> GetLogAsync(long productId, long unitId, long locationId, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าปรับสต๊อก");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<UpdateStockLogRow>(
            "SELECT ISNULL(l.IDCode, '') AS Location, ISNULL(u.CodeThai, '') AS UnitName, CAST(g.Units AS bigint) AS Units, ISNULL(g.OrderBy, '') AS OrderBy, g.LogTime AS LogTime " +
            "FROM Product_Stock_Log g INNER JOIN Product_LocationDTL l ON l.LocationDTLID = g.LocationDTLID LEFT JOIN Product_Unit u ON u.UnitID = g.UnitID " +
            "WHERE g.OrderCode = 'UpdateStock' AND g.ProductID = {0} AND ({1} = 0 OR g.UnitID = {1}) AND ({2} = 0 OR g.LocationDTLID = {2}) ORDER BY g.LogTime DESC",
            productId, unitId, locationId).ToListAsync(ct);
    }

    public async Task AdjustAsync(long productId, long unitId, long locationId, long units, bool alsoSumStock, string? serialText = null, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route);
        if (p is null || !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ปรับสต๊อก");
        if (units == 0) throw new InvalidOperationException("กรุณาระบุจำนวนหน่วยที่ต้องการปรับเพิ่มขึ้น หรือลดลง");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var product = await db.Products.AsNoTracking().Where(x => x.ProductId == productId)
            .Select(x => new { x.UnitMainId, x.IsSN, x.CostType }).FirstOrDefaultAsync(ct) ?? throw new InvalidOperationException("ข้อมูลสินค้าผิดพลาด");

        var sumLoc = await db.RunningFormats.AsNoTracking().Where(x => x.MenuId == 34).Select(x => x.LocationDTLID).FirstOrDefaultAsync(ct) ?? 0;
        if (alsoSumStock && sumLoc <= 0) throw new InvalidOperationException("กรุณาระบุคลังรวม (หน้า running format)");
        var mainUnit = product.UnitMainId ?? unitId;
        decimal rate = 1;
        if (mainUnit != unitId)
        {
            var r = await db.Database.SqlQueryRaw<decimal>(
                "SELECT TOP 1 CAST(Rate AS decimal(18,4)) AS Value FROM Product_UOM WHERE RefID = {0} AND UnitID = {1} AND IsDelete = 0 AND BuyOrSell = 1 ORDER BY SEQ", productId, unitId).ToListAsync(ct);
            if (r.Count > 0 && r[0] > 0) rate = r[0];
        }
        var uid = 0L;
        var user = (await _auth.GetAuthenticationStateAsync()).User;
        var claim = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("UserId")?.Value;
        long.TryParse(claim, out uid);
        var userName = uid > 0 ? await db.AdminUsers.AsNoTracking().Where(x => x.UserId == uid).Select(x => x.UserName).FirstOrDefaultAsync(ct) ?? "" : "";

        var changes = new List<(long Unit, long Loc, int Sum, long Qty)>();
        void Add(long unit, long qty)
        {
            changes.Add((unit, locationId, locationId == sumLoc ? 1 : 0, qty));
            if (alsoSumStock) changes.Add((unit, sumLoc, 1, qty));
        }
        Add(unitId, units);
        if (mainUnit != unitId) Add(mainUnit, (long)Math.Round(units * rate));

        // serial-number products: one S/N per main-unit piece (legacy frmUpdateStockDTL.Verify)
        var serials = (product.IsSN ?? 0) == 1 ? SerialNumberStore.Parse(serialText) : [];
        if ((product.IsSN ?? 0) == 1)
        {
            var mainQty = mainUnit != unitId ? (long)Math.Round(units * rate) : units;
            if (serials.Count != Math.Abs(mainQty)) throw new InvalidOperationException("Serial number ไม่ถูกต้อง: จำนวน S/N ต้องเท่ากับจำนวนที่ปรับ");
            var dup = serials.GroupBy(x => x).FirstOrDefault(g => g.Count() > 1);
            if (dup is not null) throw new InvalidOperationException($"Serial number ซ้ำ : {dup.Key}");
        }

        await using var tr = await db.Database.BeginTransactionAsync(ct);
        foreach (var sn in serials)
        {
            if (units > 0)
            {
                if (await SerialNumberStore.ExistsAsync(db, productId, sn, false, ct)) throw new InvalidOperationException($"Serial number ซ้ำ : {sn}");
                await SerialNumberStore.InsertAsync(db, sn, 0, productId, 0, "New", ct);
            }
            else
            {
                if (!await SerialNumberStore.ExistsAsync(db, productId, sn, true, ct)) throw new InvalidOperationException($"ไม่พบ Serial number : {sn}");
                await SerialNumberStore.SetStatusAsync(db, productId, sn, "None", ct);
            }
        }
        foreach (var (unit, loc, sum, qty) in changes)
        {
            var updated = await db.Database.ExecuteSqlRawAsync(
                "UPDATE Product_Stock SET Units = Units + {0} WHERE ProductID = {1} AND UnitID = {2} AND LocationDTLID = {3} AND IsSumStock = {4}",
                new object[] { qty, productId, unit, loc, sum }, ct);
            if (updated == 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Product_Stock (ProductID, UnitID, LocationDTLID, Units, CostType, Lot, Cost, IsSumStock) VALUES ({0}, {1}, {2}, {3}, {4}, 1, 0, {5})",
                    new object[] { productId, unit, loc, qty, product.CostType ?? 0, sum }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Product_Stock_Log (ProductID, UnitID, LocationDTLID, Units, CostType, Lot, Cost, IsSumStock, OrderID, OrderCode, OrderBy) VALUES ({0}, {1}, {2}, {3}, {4}, 1, 0, {5}, 0, 'UpdateStock', {6})",
                new object[] { productId, unit, loc, qty, product.CostType ?? 0, sum, userName }, ct);
        }
        await tr.CommitAsync(ct);
    }
}
