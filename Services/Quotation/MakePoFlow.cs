using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Quotation;

/// <summary>
/// Reserve → purchase order tracking (legacy GetUnitNotRef / UpdateRefReserveStatus). A purchase order (48) or cancel-PO (87) line points to up to
/// five reserve lines (ProductListRefID..5) with the quantity taken from each (ProductListUnitRef1..5). Reserve.MakePOStatus:
/// Waiting = nothing ordered, Ordering = partly, Ordered = everything.
/// </summary>
internal static class MakePoFlow
{
    private const string LiveStatus = "'Open','Close','WaitApprove','Approve','Ordering','Ordered','Receive','Billed','Waiting'";

    /// <summary>Quantity already taken per reserve line (ProductListID) of the given reserve.</summary>
    public static async Task<Dictionary<long, long>> UsedAsync(UBDbContext db, long reserveId, CancellationToken ct)
    {
        var branches = Enumerable.Range(1, 5).Select(k =>
        {
            var refCol = k == 1 ? "ProductListRefID" : "ProductListRefID" + k;
            return "SELECT CAST(p." + refCol + " AS bigint) AS LineId, CAST(ISNULL(p.ProductListUnitRef" + k + ", 0) AS bigint) AS Units FROM ProductList p " +
                   "WHERE p.IsDelete = 0 AND p.IsShow = 1 AND p.RefTable IN ('PurchaseOrder', 'CancelPO') AND p." + refCol + " > 0 " +
                   "AND p." + refCol + " IN (SELECT r.ProductListID FROM ProductList r WHERE r.RefTable = 'Reserve' AND r.RefID = {0} AND r.IsDelete = 0 AND r.IsShow = 1) " +
                   "AND p.RefID IN (SELECT OrderID FROM Orders WHERE TableID IN (48, 87) AND IsDelete = 0 AND OrderStatus IN (" + LiveStatus + "))";
        });
        var rows = await db.Database.SqlQueryRaw<UsedRow>(
            "SELECT x.LineId AS LineId, SUM(x.Units) AS Units FROM (" + string.Join(" UNION ALL ", branches) + ") x GROUP BY x.LineId", reserveId).ToListAsync(ct);
        return rows.ToDictionary(r => r.LineId, r => r.Units);
    }

    public static async Task UpdateReserveStatusAsync(UBDbContext db, long reserveId, CancellationToken ct)
    {
        var from = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == reserveId && x.RefTable == "Reserve" && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1).SumAsync(x => x.Units ?? 0, ct);
        var to = (await UsedAsync(db, reserveId, ct)).Values.Sum();
        var status = to == 0 ? "Waiting" : from > to ? "Ordering" : "Ordered";
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET MakePOStatus = {0} WHERE OrderID = {1}", new object[] { status, reserveId }, ct);
    }

    /// <summary>After a purchase order / cancel-PO is saved: refresh every reserve it points to.</summary>
    public static async Task UpdateReservesOfAsync(UBDbContext db, long orderId, CancellationToken ct)
    {
        var ids = await db.Database.SqlQueryRaw<long>("SELECT DISTINCT RefReserveID AS Value FROM OrdersRef WHERE OrderID = {0} AND RefReserveID > 0 AND IsDelete = 0", orderId).ToListAsync(ct);
        foreach (var id in ids) await UpdateReserveStatusAsync(db, id, ct);
    }

    private sealed class UsedRow { public long LineId { get; set; } public long Units { get; set; } }
}
