using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class SellHistoryRow
{
    public DateTime? OrderDate { get; set; }
    public string? OrderCode { get; set; }
    public string? MenuDisplay { get; set; }
    public string? Customer { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? Remark { get; set; }
    public decimal Units { get; set; }
    public decimal Price { get; set; }
    public int IsDelete { get; set; }
    public string? OrderStatus { get; set; }
}

public interface ISellHistoryService
{
    /// <summary>docTypes: SellOrders 34, Invoice 39, Quotation 35, Shiping 41 (legacy checkboxes). customerId / productText 0 / empty = all.</summary>
    Task<IReadOnlyList<SellHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, long customerId, string? productText, bool showDeleted, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default);
}

/// <summary>ประวัติการขาย (legacy frmSellOrderHis / OrderSellHis): sold product lines of sales documents.</summary>
public sealed class SellHistoryService : ISellHistoryService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public SellHistoryService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync("/report/sell-history") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรายงานนี้");
    }

    private sealed class Opt { public long Id { get; set; } public string? Text { get; set; } }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Opt>(
            "SELECT CAST(CustomerID AS bigint) AS Id, ISNULL(CustomerCode, '') + ' ' + " +
            "CASE WHEN ISNULL(CompanyName, '') = '' THEN ISNULL(Title, '') + ISNULL(Firstname, '') + ' ' + ISNULL(LastName, '') ELSE CompanyName END AS Text " +
            "FROM Customer WHERE IsDelete = 0 ORDER BY CustomerCode").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<IReadOnlyList<SellHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, long customerId, string? productText, bool showDeleted, CancellationToken ct = default)
    {
        await RequireAsync();
        if (docTypes.Count == 0) return [];
        var inList = string.Join(",", docTypes.Select(t => t.ToString(System.Globalization.CultureInfo.InvariantCulture)));   // our own constants
        var text = (productText ?? "").Trim();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sql =
            "SELECT o.OrderDate, o.OrderCode, m.MenuDisplay, " +
            "CASE WHEN ISNULL(c.CompanyName, '') <> '' THEN c.CompanyName ELSE ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') END AS Customer, " +
            "p.ProductCode, p.ProductName, p.Remark, CAST(ISNULL(l.Units, 0) AS decimal(18,4)) AS Units, CAST(ISNULL(l.Price, 0) AS decimal(18,4)) AS Price, " +
            "CAST(ISNULL(o.IsDelete, 0) AS int) AS IsDelete, o.OrderStatus " +
            "FROM Orders o INNER JOIN ProductList l ON o.OrderID = l.RefID INNER JOIN Product p ON p.ProductID = l.ProductID " +
            "LEFT OUTER JOIN Menu m ON o.TableID = m.MenuID LEFT OUTER JOIN Customer c ON o.CustomerID = c.CustomerID " +
            "WHERE o.OrderDate >= {0} AND o.OrderDate <= {1} AND o.TableID IN (" + inList + ") " +
            (showDeleted ? "" : "AND o.IsDelete = 0 AND o.IsCancel = 0 AND l.IsDelete = 0 ") +
            "AND l.IsShow = 1 AND ({2} = 0 OR o.CustomerID = {2}) " +
            "AND ({3} = '' OR p.ProductCode LIKE '%' + {3} + '%' OR p.ProductName LIKE '%' + {3} + '%') " +
            "ORDER BY o.OrderID, p.ProductName";
        return await db.Database.SqlQueryRaw<SellHistoryRow>(sql, from.Date, to.Date, customerId, text).ToListAsync(ct);
    }
}
