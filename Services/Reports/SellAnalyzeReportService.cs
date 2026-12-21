using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class SellAnalyzeRow
{
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime? OrderDate { get; set; }
    public string Po { get; set; } = "";
    public string Customer { get; set; } = "";
    public string EmployeeName { get; set; } = "";
    public long TableId { get; set; }
    public decimal Total { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal VatAmount { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal CommissionRate { get; set; }
    public decimal CommissionAmount { get; set; }
    public string Group { get; set; } = "";
}

public interface ISellAnalyzeReportService
{
    Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default);
    /// <param name="byEmployee">false = group by customer (report type 1), true = by sales owner with commission (type 2)</param>
    Task<IReadOnlyList<SellAnalyzeRow>> GetAsync(DateTime from, DateTime to, bool byEmployee, bool excludeVat, IEnumerable<long> tableIds, IEnumerable<long> partyIds, CancellationToken ct = default);
}

/// <summary>
/// รายงานวิเคราะห์ยอดขาย (legacy frmCommReport): sales documents (Invoice 39, InvoiceOnline 111, InvoiceAbb 116, Shiping 41, AddCredit 54,
/// ReduceCredit 55) in a period, grouped by customer or by sales owner. By employee the commission = (GrandTotal − Vat when excluding Vat) × Employee.Commission %.
/// </summary>
public sealed class SellAnalyzeReportService : ISellAnalyzeReportService
{
    private const string Route = "/report/sell-analyze";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public SellAnalyzeReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class Row
    {
        public long OrderId { get; set; } public string? OrderCode { get; set; } public DateTime? OrderDate { get; set; } public string? InvoiceSuplierId { get; set; } public string? Po { get; set; }
        public string? Customer { get; set; } public decimal Total { get; set; } public decimal DiscountAmount { get; set; } public decimal VatAmount { get; set; } public decimal GrandTotal { get; set; }
        public long TableId { get; set; } public string? EmployeeName { get; set; } public decimal Commission { get; set; }
    }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(CustomerID AS bigint) AS Id, CASE WHEN CompanyName <> '' THEN CompanyName ELSE Title + Firstname + ' ' + LastName END AS Text " +
            "FROM Customer WHERE IsDelete = 0 AND IsInActive = 0 AND CustomerType = 'Accounts' ORDER BY 2").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(EmpID AS bigint) AS Id, Title + Firstname + ' ' + LastName AS Text FROM Employee WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY Firstname").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<IReadOnlyList<SellAnalyzeRow>> GetAsync(DateTime from, DateTime to, bool byEmployee, bool excludeVat, IEnumerable<long> tableIds, IEnumerable<long> partyIds, CancellationToken ct = default)
    {
        await RequireAsync();
        var tables = tableIds.Where(x => x is 39 or 111 or 116 or 41 or 54 or 55).Distinct().ToList();
        var parties = partyIds.Distinct().ToList();
        if (tables.Count == 0 || parties.Count == 0) return [];
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        // ids are numbers from our own lists, so they are written inline (SQL Server 2012: no Contains(list) translation)
        var sql =
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, o.OrderCode, o.OrderDate, o.InvoiceSuplierID AS InvoiceSuplierId, o.PO AS Po, " +
            "CASE WHEN c.CompanyName <> '' THEN c.CompanyName ELSE c.Title + c.Firstname + ' ' + c.LastName END AS Customer, " +
            "CAST(CASE WHEN o.TableID = 55 THEN ISNULL(o.Total, 0) * -1 ELSE ISNULL(o.Total, 0) END AS decimal(18,4)) AS Total, " +
            "CAST(CASE WHEN o.TableID = 55 THEN ISNULL(o.DiscountAmount, 0) * -1 ELSE ISNULL(o.DiscountAmount, 0) END AS decimal(18,4)) AS DiscountAmount, " +
            "CAST(CASE WHEN o.TableID = 55 THEN ISNULL(o.VatAmount, 0) * -1 ELSE ISNULL(o.VatAmount, 0) END AS decimal(18,4)) AS VatAmount, " +
            "CAST(CASE WHEN o.TableID = 55 THEN ISNULL(o.GrandTotal, 0) * -1 ELSE ISNULL(o.GrandTotal, 0) END AS decimal(18,4)) AS GrandTotal, " +
            "CAST(o.TableID AS bigint) AS TableId, e.Title + e.Firstname + ' ' + e.LastName AS EmployeeName, CAST(ISNULL(e.Commission, 0) AS decimal(18,4)) AS Commission " +
            "FROM Orders o INNER JOIN Customer c ON o.CustomerID = c.CustomerID LEFT OUTER JOIN Employee e ON o.SaleOwnerID = e.EmpID " +
            "WHERE o.IsDelete = 0 AND o.IsInActive = 0 AND o.OrderDate BETWEEN {0} AND {1} AND o.TableID IN (" + string.Join(",", tables) + ") AND " +
            (byEmployee ? "o.SaleOwnerID" : "c.CustomerID") + " IN (" + string.Join(",", parties) + ") " +
            "ORDER BY " + (byEmployee ? "e.Title, e.Firstname" : "c.Title, c.Firstname") + ", o.OrderDate, o.OrderCode";
        var rows = await db.Database.SqlQueryRaw<Row>(sql, from.Date, to.Date).ToListAsync(ct);
        return rows.Select(r =>
        {
            var comm = excludeVat ? (r.GrandTotal - r.VatAmount) * (r.Commission / 100) : r.GrandTotal * (r.Commission / 100);
            return new SellAnalyzeRow
            {
                OrderId = r.OrderId, OrderCode = string.IsNullOrWhiteSpace(r.InvoiceSuplierId) ? (r.OrderCode ?? "").Trim() : r.InvoiceSuplierId.Trim(),   // legacy: supplier invoice no. wins
                OrderDate = r.OrderDate, Po = (r.Po ?? "").Trim(), Customer = (r.Customer ?? "").Trim(), EmployeeName = (r.EmployeeName ?? "").Trim(), TableId = r.TableId,
                Total = r.Total, DiscountAmount = r.DiscountAmount, VatAmount = r.VatAmount, GrandTotal = r.GrandTotal, CommissionRate = r.Commission, CommissionAmount = comm,
                Group = byEmployee ? (r.EmployeeName ?? "").Trim() : (r.Customer ?? "").Trim()
            };
        }).ToList();
    }
}
