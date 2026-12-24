using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.InformPrice;

/// <summary>One product row of the price-setting grid (legacy view vInformPricePro).</summary>
public sealed class ProductPriceRow
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public long CostId { get; set; }
    public decimal Cost { get; set; }
    public decimal PriceStandard { get; set; }
    public decimal Price1 { get; set; }
    public decimal Price2 { get; set; }
    public decimal Price3 { get; set; }
    public decimal Price4 { get; set; }
    public decimal Price5 { get; set; }
    public decimal Price6 { get; set; }
    public string? Remark { get; set; }
    public bool Selected { get; set; }
}

public interface IInformPriceProService
{
    Task<IReadOnlyList<ProductPriceRow>> GetRowsAsync(long groupId, string? search, CancellationToken ct = default);
    Task<int> SaveAsync(IReadOnlyList<ProductPriceRow> rows, CancellationToken ct = default);
}

/// <summary>
/// กำหนดราคาสินค้า (legacy frmInformPricePro / InformPriceProDAO): sets the standard selling price of products (Product.PriceStandard; Price1..6 are no longer shown or changed)
/// and the average cost (Product_CostAVG). Only ticked rows are saved, exactly like legacy.
/// </summary>
public sealed class InformPriceProService : IInformPriceProService
{
    private const string Route = "/inform-price-pro";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public InformPriceProService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private sealed class Row
    {
        public long ProductId { get; set; }
        public string? ProductCode { get; set; }
        public string? ProductName { get; set; }
        public long CostId { get; set; }
        public decimal Cost { get; set; }
        public decimal PriceStandard { get; set; }
        public decimal Price1 { get; set; }
        public decimal Price2 { get; set; }
        public decimal Price3 { get; set; }
        public decimal Price4 { get; set; }
        public decimal Price5 { get; set; }
        public decimal Price6 { get; set; }
        public string? Remark { get; set; }
    }

    public async Task<IReadOnlyList<ProductPriceRow>> GetRowsAsync(long groupId, string? search, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        // cost = latest non-deleted Product_CostAVG row of the product (legacy ProductCostDAO)
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(p.ProductID AS bigint) AS ProductId, p.ProductCode, p.ProductName, " +
            "CAST(ISNULL(c.CostID, 0) AS bigint) AS CostId, CAST(ISNULL(c.Cost, 0) AS decimal(18,4)) AS Cost, " +
            "CAST(ISNULL(p.PriceStandard, 0) AS decimal(18,4)) AS PriceStandard, CAST(ISNULL(p.Price1, 0) AS decimal(18,4)) AS Price1, " +
            "CAST(ISNULL(p.Price2, 0) AS decimal(18,4)) AS Price2, CAST(ISNULL(p.Price3, 0) AS decimal(18,4)) AS Price3, " +
            "CAST(ISNULL(p.Price4, 0) AS decimal(18,4)) AS Price4, CAST(ISNULL(p.Price5, 0) AS decimal(18,4)) AS Price5, " +
            "CAST(ISNULL(p.Price6, 0) AS decimal(18,4)) AS Price6, p.Remark " +
            "FROM Product p LEFT OUTER JOIN Product_CostAVG c ON c.CostID = " +
            "(SELECT MAX(x.CostID) FROM Product_CostAVG x WHERE x.ProductID = p.ProductID AND x.IsDelete = 0) " +
            "WHERE p.IsDelete = 0 AND ({0} = 0 OR p.ProductGroupID = {0}) ORDER BY p.ProductName", groupId).ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.ProductCode ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.ProductName ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new ProductPriceRow
            {
                ProductId = r.ProductId, ProductCode = r.ProductCode ?? "", ProductName = r.ProductName ?? "", CostId = r.CostId, Cost = r.Cost,
                PriceStandard = r.PriceStandard, Price1 = r.Price1, Price2 = r.Price2, Price3 = r.Price3, Price4 = r.Price4, Price5 = r.Price5, Price6 = r.Price6, Remark = r.Remark
            }).ToList();
    }

    public async Task<int> SaveAsync(IReadOnlyList<ProductPriceRow> rows, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        if (!p.IsVisible || !p.IsEnable) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");   // menu 89 carries no add/edit flags, like the legacy form
        var chosen = rows.Where(r => r.Selected && r.ProductId > 0).ToList();
        if (chosen.Count == 0) return 0;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in chosen)
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Product SET PriceStandard = {0} WHERE ProductID = {1}",   // price tiers 1-6 are no longer edited here; their values stay as they are
                new object[] { r.PriceStandard, r.ProductId }, ct);
            if (r.CostId > 0)
                await db.Database.ExecuteSqlRawAsync("UPDATE Product_CostAVG SET Cost = {0}, ProductListID = 0 WHERE CostID = {1}", new object[] { r.Cost, r.CostId }, ct);
            else
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Product_CostAVG (ProductID, Cost, ProductListID, IsDelete) VALUES ({0}, {1}, 0, 0)", new object[] { r.ProductId, r.Cost }, ct);
        }
        await tx.CommitAsync(ct);
        return chosen.Count;
    }
}
