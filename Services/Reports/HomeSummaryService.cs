using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class HomeTotalRow { public decimal Total { get; set; } public int Cnt { get; set; } }
public sealed class HomeTodoRow
{
    public DateTime? OrderDate { get; set; }
    public long TableId { get; set; }
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public string OrderStatus { get; set; } = "";
    public string Customer { get; set; } = "";
}

public sealed class HomeSummary
{
    public bool CanSales, CanQuotation, CanSalesOrder, CanOverdue;
    public decimal SalesToday, SalesYesterday; public int SalesTodayCount;
    public decimal QuoTotal; public int QuoCount, QuoExpiring;
    public decimal SoTotal; public int SoCount;
    public decimal OverdueTotal; public int OverdueCount;
    public int WaitApprove;
    public List<HomeTodoRow> Todo { get; } = [];
}

public interface IHomeSummaryService { Task<HomeSummary> GetAsync(CancellationToken ct = default); }

/// <summary>Real figures for the start page. All queries go through the tenant filter like every other SQL of the app.</summary>
public sealed class HomeSummaryService : IHomeSummaryService
{
    private const string Open = "('Open', 'WaitApprove', 'Approve')";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly IOverdueService _overdue;

    public HomeSummaryService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, IOverdueService overdue)
    { _dbFactory = dbFactory; _permission = permission; _overdue = overdue; }

    public async Task<HomeSummary> GetAsync(CancellationToken ct = default)
    {
        var s = new HomeSummary
        {
            CanSales = await _permission.GetAsync("/invoice") is not null,
            CanQuotation = await _permission.GetAsync("/quotation") is not null,
            CanSalesOrder = await _permission.GetAsync("/sales-order") is not null,
            CanOverdue = await _permission.GetAsync("/overdue") is not null,
        };
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var today = DateTime.Today; var tomorrow = today.AddDays(1);

        async Task<HomeTotalRow> One(string sql, params object[] p)
            => (await db.Database.SqlQueryRaw<HomeTotalRow>(sql, p).ToListAsync(ct)).FirstOrDefault() ?? new HomeTotalRow();
        const string head = "SELECT CAST(ISNULL(SUM(GrandTotal), 0) AS decimal(18, 2)) AS Total, CAST(COUNT(*) AS int) AS Cnt FROM Orders WHERE IsDelete = 0 AND ISNULL(IsCancel, 0) = 0 AND ";

        if (s.CanSales)
        {
            // sales = tax invoices: full (39), online (111), abbreviated (116) + delivery notes (41). A sales order becomes an invoice OR a delivery note, and a delivery note is never converted into an invoice, so nothing is counted twice.
            var t = await One(head + "TableID IN (39, 111, 116, 41) AND OrderDate >= {0} AND OrderDate < {1}", today, tomorrow);
            s.SalesToday = t.Total; s.SalesTodayCount = t.Cnt;
            s.SalesYesterday = (await One(head + "TableID IN (39, 111, 116, 41) AND OrderDate >= {0} AND OrderDate < {1}", today.AddDays(-1), today)).Total;
        }
        if (s.CanQuotation)
        {
            var q = await One(head + "TableID = 35 AND OrderStatus IN " + Open);
            s.QuoTotal = q.Total; s.QuoCount = q.Cnt;
            s.QuoExpiring = (await One(head + "TableID = 35 AND OrderStatus IN " + Open + " AND ExpireDate >= {0} AND ExpireDate < {1}", today, today.AddDays(8))).Cnt;
        }
        if (s.CanSalesOrder)
        {
            var o = await One(head + "TableID = 34 AND OrderStatus IN " + Open);
            s.SoTotal = o.Total; s.SoCount = o.Cnt;
        }
        s.WaitApprove = (await One(head + "TableID IN (34, 35, 48) AND OrderStatus = 'WaitApprove'")).Cnt;

        if (s.CanQuotation || s.CanSalesOrder)
        {
            var ids = s.CanQuotation && s.CanSalesOrder ? "35, 34" : s.CanQuotation ? "35" : "34";
            s.Todo.AddRange(await db.Database.SqlQueryRaw<HomeTodoRow>(
                "SELECT TOP 8 o.OrderDate AS OrderDate, CAST(o.TableID AS bigint) AS TableId, CAST(o.OrderID AS bigint) AS OrderId, ISNULL(o.OrderCode, '') AS OrderCode, ISNULL(o.OrderStatus, '') AS OrderStatus, " +
                "CASE WHEN ISNULL(c.CompanyName, '') <> '' THEN c.CompanyName ELSE ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') END AS Customer " +
                "FROM Orders o LEFT JOIN Customer c ON c.CustomerID = o.CustomerID " +
                "WHERE o.IsDelete = 0 AND ISNULL(o.IsCancel, 0) = 0 AND o.TableID IN (" + ids + ") AND o.OrderStatus IN " + Open + " " +
                "ORDER BY o.OrderDate DESC, o.OrderID DESC").ToListAsync(ct));
        }

        if (s.CanOverdue)
        {
            try { var rows = await _overdue.GetAsync(ct); s.OverdueCount = rows.Count; s.OverdueTotal = rows.Sum(x => x.PayTotal); }
            catch { s.CanOverdue = false; }   // procedure missing / not allowed: the card is simply not shown
        }
        return s;
    }
}
