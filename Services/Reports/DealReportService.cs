using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class DealReportRow
{
    public string BillCode { get; set; } = "";
    public DateTime? BillDate { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime? OrderDate { get; set; }
    public string Customer { get; set; } = "";
    public decimal Amount { get; set; }
    public decimal Vat { get; set; }
    public decimal GrandTotal { get; set; }
}

public interface IDealReportService
{
    /// <param name="buy">false = sell side (debtors), true = buy side (creditors)</param>
    /// <param name="paid">true = documents of last year paid by a receipt this year; false = last year's documents still unpaid</param>
    Task<IReadOnlyList<DealReportRow>> GetAsync(int year, bool buy, bool paid, CancellationToken ct = default);
}

/// <summary>
/// รายงานการรับ/จ่ายชำระหนี้ (legacy frmDealReport): tax invoices (with VAT) of the previous year that were paid by a receipt dated in the
/// selected year, or that are still unpaid (RefReceiptID = 0).
/// </summary>
public sealed class DealReportService : IDealReportService
{
    private const string Route = "/report/deal";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public DealReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private sealed class Row
    {
        public string? BillCode { get; set; } public DateTime? BillDate { get; set; } public string? OrderCode { get; set; } public string? InvoiceSuplierId { get; set; }
        public decimal Total { get; set; } public decimal VatAmount { get; set; } public decimal GrandTotal { get; set; } public DateTime? OrderDate { get; set; }
        public decimal DiscountAmount { get; set; } public long TableId { get; set; } public string? Customer { get; set; }
    }

    private const string CustName = "CASE WHEN c.CompanyName <> '' THEN c.CompanyName ELSE c.Title + c.Firstname + ' ' + c.LastName END";
    private static string Dec(string col) => "CAST(ISNULL(" + col + ", 0) AS decimal(18,4))";

    public async Task<IReadOnlyList<DealReportRow>> GetAsync(int year, bool buy, bool paid, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var y = year > 2500 ? year - 543 : year;   // legacy accepts a Buddhist year
        string sql;
        if (paid)
            sql = "SELECT o.OrderCode AS BillCode, o.OrderDate AS BillDate, od.OrderCode, od.InvoiceSuplierID AS InvoiceSuplierId, " + Dec("od.Total") + " AS Total, " + Dec("od.VatAmount") + " AS VatAmount, " + Dec("od.GrandTotal") + " AS GrandTotal, od.OrderDate, " +
                  Dec("od.DiscountAmount") + " AS DiscountAmount, CAST(od.TableID AS bigint) AS TableId, " + CustName + " AS Customer " +
                  "FROM Orders o INNER JOIN OrdersDetail d ON o.OrderID = d.BillID AND d.IsDelete = 0 INNER JOIN Orders od ON od.OrderID = d.OrderID INNER JOIN Customer c ON od.CustomerID = c.CustomerID " +
                  "WHERE o.IsDelete = 0 AND YEAR(o.OrderDate) = " + y + " AND YEAR(od.OrderDate) = " + (y - 1) + " AND o.IsInActive = 0 AND od.VatAmount > 0 AND o.TableID IN (" + (buy ? 70 : 56) + ")";
        else
            sql = "SELECT o.OrderCode AS BillCode, o.OrderDate AS BillDate, o.OrderCode, o.InvoiceSuplierID AS InvoiceSuplierId, " + Dec("o.Total") + " AS Total, " + Dec("o.VatAmount") + " AS VatAmount, " + Dec("o.GrandTotal") + " AS GrandTotal, o.OrderDate, " +
                  Dec("o.DiscountAmount") + " AS DiscountAmount, CAST(o.TableID AS bigint) AS TableId, " + CustName + " AS Customer " +
                  "FROM Orders o INNER JOIN Customer c ON o.CustomerID = c.CustomerID " +
                  "WHERE o.IsDelete = 0 AND YEAR(o.OrderDate) = " + (y - 1) + " AND o.IsInActive = 0 AND o.RefReceiptID = 0 AND o.VatAmount > 0 AND o.TableID IN (" + (buy ? "58" : "39, 111, 116") + ")";
        // legacy order: sell side by receipt date, customer, document date; otherwise by customer and document date
        sql = "SELECT * FROM (" + sql + ") t ORDER BY " + (!buy && paid ? "BillDate, Customer, OrderDate" : "Customer, OrderDate");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(sql).ToListAsync(ct);
        return rows.Select(r =>
        {
            var sign = r.TableId is 55 or 62 ? -1m : 1m;   // credit notes are negative
            return new DealReportRow
            {
                BillCode = (r.BillCode ?? "").Trim(), BillDate = r.BillDate, OrderDate = r.OrderDate, Customer = (r.Customer ?? "").Trim(),
                OrderCode = string.IsNullOrWhiteSpace(r.InvoiceSuplierId) ? (r.OrderCode ?? "").Trim() : r.InvoiceSuplierId.Trim(),
                Amount = (r.Total - r.DiscountAmount) * sign, Vat = r.VatAmount * sign, GrandTotal = r.GrandTotal * sign
            };
        }).ToList();
    }
}
