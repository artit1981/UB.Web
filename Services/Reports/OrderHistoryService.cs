using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class OrderHistoryRow
{
    public long OrderId { get; set; }
    public DateTime? OrderDate { get; set; }
    public string? OrderCode { get; set; }
    public string? MenuDisplay { get; set; }
    public string? Customer { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? Remark { get; set; }
    public decimal Units { get; set; }
    public decimal Price { get; set; }
    public string? Location { get; set; }
    public string? UnitName { get; set; }
    public int IsDelete { get; set; }
    public string? OrderStatus { get; set; }
}

public interface IOrderHistoryService
{
    /// <summary>Number of documents in range (legacy asks for confirmation above 1000).</summary>
    Task<int> CountAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default);
    Task<IReadOnlyList<OrderHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default);
}

/// <summary>ประวัติการซื้อ-ขายสินค้า (legacy frmOrderHis / OrderHis): product lines of every order-type document.</summary>
public sealed class OrderHistoryService : IOrderHistoryService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public OrderHistoryService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync("/report/order-history") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรายงานนี้");
    }

    private static string InList(IReadOnlyCollection<long> ids)
        => string.Join(",", ids.Select(t => t.ToString(System.Globalization.CultureInfo.InvariantCulture)));   // our own numeric constants

    private sealed class CountRow { public int Value { get; set; } }

    public async Task<int> CountAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default)
    {
        await RequireAsync();
        if (docTypes.Count == 0) return 0;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sql = "SELECT COUNT(*) AS Value FROM Orders o WHERE o.OrderDate >= {0} AND o.OrderDate <= {1} AND o.TableID IN (" + InList(docTypes) + ") " +
                  (showDeleted ? "" : "AND o.IsDelete = 0 AND o.IsCancel = 0");
        return await db.Database.SqlQueryRaw<int>(sql, from.Date, to.Date).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<OrderHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default)
    {
        await RequireAsync();
        if (docTypes.Count == 0) return [];
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sql =
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, o.OrderDate, o.OrderCode, m.MenuDisplay, " +
            "CASE WHEN ISNULL(c.CompanyName, '') <> '' THEN c.CompanyName ELSE ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') END AS Customer, " +
            "p.ProductCode, p.ProductName, p.Remark, CAST(ISNULL(l.AdjustUnit, 0) AS decimal(18,4)) AS Units, CAST(ISNULL(l.Price, 0) AS decimal(18,4)) AS Price, " +
            "loc.IDCode AS Location, u.CodeThai AS UnitName, CAST(ISNULL(o.IsDelete, 0) AS int) AS IsDelete, o.OrderStatus " +
            "FROM Orders o INNER JOIN ProductList l ON o.OrderID = l.RefID INNER JOIN Product p ON p.ProductID = l.ProductID " +
            "LEFT OUTER JOIN Menu m ON o.TableID = m.MenuID " +
            "LEFT OUTER JOIN Product_LocationDTL loc ON loc.LocationDTLID = l.LocationDTLID " +
            "LEFT OUTER JOIN Customer c ON o.CustomerID = c.CustomerID LEFT OUTER JOIN Product_Unit u ON u.UnitID = l.UnitID " +
            "WHERE o.OrderDate >= {0} AND o.OrderDate <= {1} AND o.TableID IN (" + InList(docTypes) + ") AND l.IsShow = 1 " +
            (showDeleted ? "" : "AND o.IsDelete = 0 AND o.IsCancel = 0 AND l.IsDelete = 0 ") +
            "ORDER BY o.OrderID, p.ProductName";
        return await db.Database.SqlQueryRaw<OrderHistoryRow>(sql, from.Date, to.Date).ToListAsync(ct);
    }
}
