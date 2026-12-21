using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class StockReportRow
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Location { get; set; } = "";
    public string Unit { get; set; } = "";
    public decimal Units { get; set; }
    public decimal Price { get; set; }
    public decimal Value => Units * Price;
}

public interface IStockReportService
{
    Task<IReadOnlyList<CustomerLookupOption>> GetTypesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetBrandsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetLocationsAsync(CancellationToken ct = default);
    /// <summary>Active products, optionally limited to the given types / brands (empty list = no limit).</summary>
    Task<IReadOnlyList<CustomerLookupOption>> GetProductsAsync(IEnumerable<long> typeIds, IEnumerable<long> brandIds, CancellationToken ct = default);
    /// <param name="useCost">true = average cost (Product_CostAVG), false = Product.Price1</param>
    Task<IReadOnlyList<StockReportRow>> GetAsync(DateTime from, bool useCost, IEnumerable<long> productIds, IEnumerable<long> locationIds, CancellationToken ct = default);
}

/// <summary>
/// รายงานมูลค่าสต๊อกคลังสินค้า (legacy frmStockReport): current stock per product / location / unit, plus the units on tax invoices dated on or after the chosen date
/// (so the figure is the stock at that date). Priced with the average cost or Price1. The query is kept exactly as the legacy one.
/// </summary>
public sealed class StockReportService : IStockReportService
{
    private const string Route = "/report/stock";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public StockReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class Row { public long ProductId { get; set; } public string? ProductCode { get; set; } public string? ProductName { get; set; } public string? Location { get; set; } public string? Unit { get; set; } public decimal Units { get; set; } public decimal Price { get; set; } }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private async Task<IReadOnlyList<CustomerLookupOption>> OptionsAsync(string sql, CancellationToken ct)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(sql).ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public Task<IReadOnlyList<CustomerLookupOption>> GetTypesAsync(CancellationToken ct = default) =>
        OptionsAsync("SELECT CAST(ProductTypeID AS bigint) AS Id, NameThai AS Text FROM ProductType WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY NameThai", ct);

    public Task<IReadOnlyList<CustomerLookupOption>> GetBrandsAsync(CancellationToken ct = default) =>
        OptionsAsync("SELECT CAST(ProductBrandID AS bigint) AS Id, NameThai AS Text FROM ProductBrand WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY NameThai", ct);

    public Task<IReadOnlyList<CustomerLookupOption>> GetLocationsAsync(CancellationToken ct = default) =>
        OptionsAsync("SELECT CAST(LocationDTLID AS bigint) AS Id, NameThai AS Text FROM Product_LocationDTL ORDER BY NameThai", ct);

    public Task<IReadOnlyList<CustomerLookupOption>> GetProductsAsync(IEnumerable<long> typeIds, IEnumerable<long> brandIds, CancellationToken ct = default)
    {
        var t = typeIds.Distinct().ToList(); var b = brandIds.Distinct().ToList();
        var sql = "SELECT CAST(ProductID AS bigint) AS Id, ProductCode + ' ' + ProductName AS Text FROM Product WHERE IsDelete = 0 AND IsInActive = 0" +
                  (t.Count > 0 ? " AND ProductTypeID IN (" + string.Join(",", t) + ")" : "") + (b.Count > 0 ? " AND ProductBrandID IN (" + string.Join(",", b) + ")" : "") + " ORDER BY ProductCode";
        return OptionsAsync(sql, ct);
    }

    public async Task<IReadOnlyList<StockReportRow>> GetAsync(DateTime from, bool useCost, IEnumerable<long> productIds, IEnumerable<long> locationIds, CancellationToken ct = default)
    {
        await RequireAsync();
        var pro = productIds.Distinct().ToList(); var loc = locationIds.Distinct().ToList();
        var sql =
            "WITH ProList AS (SELECT P.ProductID, P.LocationDTLID, P.UnitID, P.Units FROM ProductList P " +
            "INNER JOIN Orders O ON O.OrderID = P.RefID AND O.IsDelete = 0 AND O.TableID = 39 AND O.OrderDate >= {0} WHERE P.IsDelete = 0) " +
            "SELECT CAST(a.ProductID AS bigint) AS ProductId, b.ProductCode, LEFT(b.ProductName, 100) AS ProductName, c.NameThai AS Location, d.CodeThai AS Unit, " +
            "CAST(CASE WHEN SUM(P.Units) IS NULL THEN SUM(a.Units) ELSE SUM(a.Units) + SUM(P.Units) END AS decimal(18,4)) AS Units, " +
            "CAST(ISNULL(" + (useCost ? "MAX(Cost.Cost)" : "MAX(b.Price1)") + ", 0) AS decimal(18,4)) AS Price " +
            "FROM Product_Stock a LEFT OUTER JOIN Product b ON a.ProductID = b.ProductID LEFT OUTER JOIN Product_LocationDTL c ON a.LocationDTLID = c.LocationDTLID " +
            "LEFT OUTER JOIN Product_Unit d ON a.UnitID = d.UnitID LEFT OUTER JOIN Product_CostAVG Cost ON Cost.ProductID = a.ProductID AND Cost.IsDelete = 0 " +
            "LEFT OUTER JOIN ProList P ON P.ProductID = a.ProductID AND P.LocationDTLID = a.LocationDTLID AND P.UnitID = a.UnitID WHERE 1 = 1 " +
            (pro.Count > 0 ? " AND a.ProductID IN (" + string.Join(",", pro) + ")" : "") + (loc.Count > 0 ? " AND a.LocationDTLID IN (" + string.Join(",", loc) + ")" : "") +
            " GROUP BY a.ProductID, b.ProductCode, c.NameThai, d.CodeThai, b.ProductName ORDER BY b.ProductCode";
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(sql, from.Date).ToListAsync(ct);
        return rows.Select(r => new StockReportRow { ProductId = r.ProductId, ProductCode = (r.ProductCode ?? "").Trim(), ProductName = (r.ProductName ?? "").Trim(), Location = (r.Location ?? "").Trim(), Unit = (r.Unit ?? "").Trim(), Units = r.Units, Price = r.Price }).ToList();
    }
}
