using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class DebtAnalystRow
{
    public string EmpCode { get; set; } = "";
    public string Employee { get; set; } = "";
    public string CustomerCode { get; set; } = "";
    public string Customer { get; set; } = "";
    public string OrderCode { get; set; } = "";
    public string OrderType { get; set; } = "";
    public DateTime? OrderDate { get; set; }
    public DateTime? ExpireDate { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal NotDue { get; set; }
    public decimal Overdue { get; set; }
    public decimal Month1 { get; set; }
    public decimal Month2 { get; set; }
    public decimal Month3 { get; set; }
    public decimal Month4 { get; set; }
    public decimal Over4 { get; set; }
    public long? DaysOverdue { get; set; }
}

public interface IDebtAnalystReportService
{
    Task<IReadOnlyList<CustomerLookupOption>> GetPartyOptionsAsync(bool buy, CancellationToken ct = default);
    /// <param name="tables">legacy report document choices: Invoice, InvoiceOnline, InvoiceAbb, Shiping, AddCredit, ReduceCredit, Borrow (sell) — mapped to the buy tables when buy = true</param>
    Task<IReadOnlyList<DebtAnalystRow>> GetAsync(bool buy, DateTime asOf, DateTime from, DateTime to, IEnumerable<string> docs, IEnumerable<long> partyIds, CancellationToken ct = default);
}

/// <summary>
/// รายงานวิเคราะห์อายุลูกหนี้/เจ้าหนี้ (legacy frmDebtAnalystReport): documents in the period that are not fully paid, bucketed by days past due at the "as of" date.
/// A document with a receipt is paid when the receipt's payments (Cheque.ChequePay) reach the receipt total; otherwise the open amount is GrandTotal − payments.
/// </summary>
public sealed class DebtAnalystReportService : IDebtAnalystReportService
{
    private const string Route = "/report/debt-analyst";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public DebtAnalystReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class Row
    {
        public long OrderId { get; set; } public string? OrderCode { get; set; } public DateTime? OrderDate { get; set; } public DateTime? ExpireDate { get; set; } public decimal GrandTotal { get; set; }
        public string? OrderType { get; set; } public string? CustomerCode { get; set; } public string? Customer { get; set; } public string? EmpCode { get; set; } public string? Employee { get; set; } public long ReceiptId { get; set; }
    }
    private sealed class PayRow { public decimal Pay { get; set; } public decimal ReceiptTotal { get; set; } public int Cnt { get; set; } }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetPartyOptionsAsync(bool buy, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(CustomerID AS bigint) AS Id, CompanyName AS Text FROM Customer WHERE IsDelete = 0 AND IsInActive = 0 AND CustomerType = {0} ORDER BY CompanyName", buy ? "Agency" : "Accounts").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    private static IEnumerable<long> TableIds(bool buy, IEnumerable<string> docs)
    {
        foreach (var d in docs)
            switch (d)
            {
                case "Invoice": yield return buy ? 58 : 39; break;
                case "InvoiceOnline" when !buy: yield return 111; break;
                case "InvoiceAbb" when !buy: yield return 116; break;
                case "Shiping": yield return buy ? 74 : 41; break;
                case "AddCredit": yield return buy ? 61 : 54; break;
                case "ReduceCredit": yield return buy ? 62 : 55; break;
                case "Borrow" when !buy: yield return 73; break;
            }
    }

    public async Task<IReadOnlyList<DebtAnalystRow>> GetAsync(bool buy, DateTime asOf, DateTime from, DateTime to, IEnumerable<string> docs, IEnumerable<long> partyIds, CancellationToken ct = default)
    {
        await RequireAsync();
        var tables = TableIds(buy, docs).Distinct().ToList();
        var parties = partyIds.Distinct().ToList();
        if (tables.Count == 0 || parties.Count == 0) return [];
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sql =
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, o.OrderCode, o.OrderDate, o.ExpireDate, CAST(ISNULL(o.GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, " +
            "CASE WHEN o.TableID IN (39, 58) THEN N'ใบกำกับภาษี' WHEN o.TableID IN (41, 74) THEN N'ใบส่งของ' WHEN o.TableID IN (73) THEN N'ใบยืมสินค้า' WHEN o.TableID IN (54, 61) THEN N'ใบเพิ่มหนี้' WHEN o.TableID IN (55, 62) THEN N'ใบลดหนี้' ELSE '' END AS OrderType, " +
            "c.CustomerCode, CASE WHEN c.CompanyName <> '' THEN c.CompanyName ELSE c.Title + c.Firstname + ' ' + c.LastName END AS Customer, " +
            "e.EmpCode, e.Title + e.Firstname + ' ' + e.LastName AS Employee, CAST(ISNULL(o.RefReceiptID, 0) AS bigint) AS ReceiptId " +
            "FROM Orders o LEFT OUTER JOIN Customer c ON o.CustomerID = c.CustomerID LEFT OUTER JOIN Employee e ON o.EmpID = e.EmpID " +
            "WHERE o.IsDelete = 0 AND o.IsCancel = 0 AND o.TableID IN (" + string.Join(",", tables) + ") AND o.OrderStatus IN ('Approve', 'Open', 'Billed', 'Close') " +
            "AND o.OrderDate BETWEEN {0} AND {1} AND o.CustomerID IN (" + string.Join(",", parties) + ") ORDER BY c.CustomerCode, o.OrderDate";
        var rows = await db.Database.SqlQueryRaw<Row>(sql, from.Date, to.Date).ToListAsync(ct);

        var result = new List<DebtAnalystRow>();
        foreach (var r in rows)
        {
            decimal notPay;
            if (r.ReceiptId > 0)
            {
                // legacy CalcPayAmount: sum of the receipt's payment lines; paid when the sum reaches the receipt grand total
                var p = (await db.Database.SqlQueryRaw<PayRow>(
                    "SELECT CAST(ISNULL(SUM(ISNULL(c.ChequePay, 0)), 0) AS decimal(18,4)) AS Pay, CAST(ISNULL(MAX(ISNULL(o.GrandTotal, 0)), 0) AS decimal(18,4)) AS ReceiptTotal, CAST(COUNT(*) AS int) AS Cnt " +
                    "FROM Cheque c LEFT OUTER JOIN Orders o ON o.OrderID = c.RefOrderID AND o.IsDelete = 0 WHERE c.IsDelete = 0 AND c.RefOrderID = {0}", r.ReceiptId).ToListAsync(ct)).First();
                var isPay = p.Cnt > 0 && p.Pay >= p.ReceiptTotal;
                notPay = isPay || r.GrandTotal <= p.Pay ? 0 : r.GrandTotal - p.Pay;
            }
            else notPay = r.GrandTotal;
            if (notPay <= 0) continue;

            var expire = (r.ExpireDate ?? r.OrderDate ?? asOf).Date;
            var days = (long)(expire - asOf.Date).TotalDays;   // legacy DateDiff(day, asOf, expire): negative = overdue
            result.Add(new DebtAnalystRow
            {
                EmpCode = (r.EmpCode ?? "").Trim(), Employee = (r.Employee ?? "").Trim(), CustomerCode = (r.CustomerCode ?? "").Trim(), Customer = (r.Customer ?? "").Trim(),
                OrderCode = (r.OrderCode ?? "").Trim(), OrderType = r.OrderType ?? "", OrderDate = r.OrderDate, ExpireDate = r.ExpireDate, GrandTotal = r.GrandTotal,
                NotDue = days > 0 ? r.GrandTotal : 0,   // legacy: not-yet-due column shows the full document total
                Overdue = days < 0 ? notPay : 0,
                Month1 = days < 0 && days >= -30 ? notPay : 0, Month2 = days < -30 && days >= -60 ? notPay : 0, Month3 = days < -60 && days >= -90 ? notPay : 0,
                Month4 = days < -90 && days >= -120 ? notPay : 0, Over4 = days < -120 ? notPay : 0, DaysOverdue = days < 0 ? Math.Abs(days) : null
            });
        }
        return result;
    }
}
