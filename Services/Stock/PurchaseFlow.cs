using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Stock;

/// <summary>Shared purchase-order progress rules for the documents created from a PO (stock-in, buy invoice, buy delivery note).</summary>
internal static class PurchaseFlow
{
    /// <summary>Quantity (main unit) per product already carried by documents of <paramref name="refTable"/> linked to the PO.</summary>
    public static async Task<Dictionary<long, long>> QtyAsync(UBDbContext db, long poId, string refTable, CancellationToken ct)
    {
        var rows = await db.Database.SqlQueryRaw<QtyRow>(
            "SELECT l.ProductID AS ProductId, CAST(SUM(l.Units) AS bigint) AS Units FROM ProductList l " +
            "INNER JOIN Orders s ON s.OrderID = l.RefID AND l.RefTable = {1} " +
            "INNER JOIN OrdersRef r ON r.OrderID = s.OrderID AND r.IsDelete = 0 " +
            "WHERE r.RefOrderID = {0} AND s.IsDelete = 0 AND s.IsCancel = 0 AND l.IsDelete = 0 AND l.IsShow = 1 GROUP BY l.ProductID", poId, refTable).ToListAsync(ct);
        return rows.ToDictionary(x => x.ProductId, x => x.Units);
    }

    /// <summary>Open = nothing done, Waiting = partly, Receive = all received, Close = all invoiced.</summary>
    public static async Task UpdatePoStatusAsync(UBDbContext db, long poId, CancellationToken ct)
    {
        var ordered = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == poId && x.RefTable == "PurchaseOrder" && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .GroupBy(x => x.ProductId).Select(g => new { Product = g.Key ?? 0, Units = g.Sum(x => x.Units ?? 0) }).ToListAsync(ct);
        var received = await QtyAsync(db, poId, "StockIn", ct);
        var invoiced = await QtyAsync(db, poId, "InvoiceBuy", ct);
        var shipped = await QtyAsync(db, poId, "ShipingBuy", ct);
        bool All(Dictionary<long, long> d) => ordered.Count > 0 && ordered.All(o => d.GetValueOrDefault(o.Product) >= o.Units);
        bool Any(params Dictionary<long, long>[] ds) => ds.Any(d => d.Values.Any(v => v > 0));
        var status = All(invoiced) ? "Close" : All(received) ? "Receive" : Any(received, invoiced, shipped) ? "Waiting" : "Open";
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = {0} WHERE OrderID = {1} AND IsCancel = 0", new object[] { status, poId }, ct);
    }
}

internal sealed class QtyRow { public long ProductId { get; set; } public long Units { get; set; } }
