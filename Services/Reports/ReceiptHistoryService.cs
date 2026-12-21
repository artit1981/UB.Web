using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

/// <summary>One billed document with the receipt (and payment) that settled it (legacy frmOrderHis2 grid).</summary>
public sealed class ReceiptHistoryRow
{
    public long OrderId { get; set; }
    public string? OrderCode { get; set; }
    public DateTime? OrderDate { get; set; }
    public string? Customer { get; set; }
    public decimal ReceiptTotal { get; set; }       // bill grand total
    public decimal DiscountAmount { get; set; }     // discount + withholding tax of the receipt
    public DateTime? ChequeDateReceive { get; set; }
    public decimal OrderTotal { get; set; }         // amount paid
    public string? BankAccountCode { get; set; }
    public string? BankDocType { get; set; }
    public string? ChequeNo { get; set; }
    public string? ReceiptCode { get; set; }
    public DateTime? ReceiptDate { get; set; }
    public DateTime? CreateTime { get; set; }
    public int IsDelete { get; set; }
}

public interface IReceiptHistoryService
{
    /// <summary>docTypes: legacy checkboxes — Invoice 39, InvoiceBuy 58, ReceiptCut 77, ReduceCredit 55, ReduceCreditBuy 62, Shiping 41, ShipingBuy 74.</summary>
    Task<IReadOnlyList<ReceiptHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default);
}

/// <summary>ประวัติการรับชำระ (legacy frmOrderHis2 / ReceiptHis).</summary>
public sealed class ReceiptHistoryService : IReceiptHistoryService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public ReceiptHistoryService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    public async Task<IReadOnlyList<ReceiptHistoryRow>> GetAsync(DateTime from, DateTime to, IReadOnlyCollection<long> docTypes, bool showDeleted, CancellationToken ct = default)
    {
        if (await _permission.GetAsync("/report/receipt-history") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรายงานนี้");
        if (docTypes.Count == 0) return [];
        // doc types are our own numeric constants, never user text (SQL Server 2012: no OPENJSON / STRING_SPLIT)
        var inList = string.Join(",", docTypes.Select(t => t.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sql =
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, o.OrderCode, o.OrderDate, " +
            "CASE WHEN ISNULL(c.CompanyName, '') <> '' THEN c.CompanyName ELSE ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') END AS Customer, " +
            "CAST(ISNULL(o.GrandTotal, 0) AS decimal(18,4)) AS ReceiptTotal, " +
            "CAST(ISNULL(o.DiscountAmount, 0) + ISNULL(t.TaxAmount, 0) AS decimal(18,4)) AS DiscountAmount, " +
            "ch.ChequeDateReceive, CAST(ISNULL(ch.ChequePay, 0) AS decimal(18,4)) AS OrderTotal, ba.BankAccountCode, ch.BankDocType, ch.ChequeNo, " +
            "r.OrderCode AS ReceiptCode, r.OrderDate AS ReceiptDate, " +
            "CASE WHEN r.ModifiedTime IS NOT NULL THEN r.ModifiedTime ELSE r.CreateTime END AS CreateTime, CAST(ISNULL(o.IsDelete, 0) AS int) AS IsDelete " +
            "FROM Orders o INNER JOIN Customer c ON o.CustomerID = c.CustomerID " +
            "LEFT OUTER JOIN Orders r ON o.RefReceiptID = r.OrderID AND r.IsDelete = 0 " +
            "LEFT OUTER JOIN Cheque ch ON ch.RefOrderID = r.OrderID " +
            "LEFT OUTER JOIN TaxOrder t ON t.RefOrderID = r.OrderID " +
            "LEFT OUTER JOIN BankAccount ba ON ba.BankAccountID = ch.BankAccountID " +
            "WHERE o.OrderDate >= {0} AND o.OrderDate <= {1} AND o.TableID IN (" + inList + ") " +
            (showDeleted ? "" : "AND o.IsDelete = 0 AND o.IsCancel = 0 ") +
            "ORDER BY o.OrderID, o.OrderDate";
        return await db.Database.SqlQueryRaw<ReceiptHistoryRow>(sql, from.Date, to.Date).ToListAsync(ct);
    }
}
