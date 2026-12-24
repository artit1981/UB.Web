using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Quotation;

/// <summary>
/// Product cost (table Product_CostAVG: one live row per product, the older rows are kept with IsDelete = 1).
/// The sale lines take the latest cost; goods received (stock-in, buy invoice, buy delivery note) move it.
/// Legacy formula was (old + new) / 2; Sellflow weights it by quantity:
///   new average = (stock on hand x old average + received qty x received cost) / (stock on hand + received qty).
/// </summary>
public static class ProductCost
{
    public sealed record Receipt(long ProductId, long Units, long AdjustUnit, decimal LineCost, long ProductListId);
    private sealed class CostRow { public decimal Cost { get; set; } public long CostId { get; set; } }
    private sealed class QtyRow { public long Qty { get; set; } }

    public static async Task<decimal> LatestAsync(UBDbContext db, long productId, CancellationToken ct)
    {
        var rows = await db.Database.SqlQueryRaw<CostRow>(
            "SELECT TOP 1 CAST(ISNULL(Cost, 0) AS decimal(18,4)) AS Cost, CAST(CostID AS bigint) AS CostId FROM Product_CostAVG WHERE ProductID = {0} AND IsDelete = 0 ORDER BY CostID DESC", productId).ToListAsync(ct);
        return rows.FirstOrDefault()?.Cost ?? 0;
    }

    public static async Task ApplyReceiptAsync(UBDbContext db, IReadOnlyList<Receipt> lines, CancellationToken ct)
    {
        foreach (var g in lines.Where(x => x.Units > 0).GroupBy(x => x.ProductId))
        {
            // quantity and cost per main unit (a line may be priced in another unit: cost x adjust / units)
            decimal qty = 0, value = 0;
            foreach (var l in g)
            {
                var perMain = l.AdjustUnit > 0 ? l.LineCost * l.AdjustUnit / l.Units : l.LineCost;
                qty += l.Units; value += l.Units * perMain;
            }
            if (qty <= 0 || value <= 0) continue;      // no cost entered: keep the current average (do not drag it to zero)
            var newCost = value / qty;
            var productListId = g.First().ProductListId;

            var old = (await db.Database.SqlQueryRaw<CostRow>(
                "SELECT TOP 1 CAST(ISNULL(Cost, 0) AS decimal(18,4)) AS Cost, CAST(CostID AS bigint) AS CostId FROM Product_CostAVG WHERE ProductID = {0} AND IsDelete = 0 ORDER BY CostID DESC", g.Key).ToListAsync(ct)).FirstOrDefault();

            decimal result = newCost;
            if (old is not null && old.Cost > 0)
            {
                var onHand = (await db.Database.SqlQueryRaw<QtyRow>(
                    "SELECT CAST(ISNULL(SUM(s.Units), 0) AS bigint) AS Qty FROM Product_Stock s WHERE s.ProductID = {0} AND s.IsSumStock = 0 AND s.UnitID = (SELECT p.UnitMainID FROM Product p WHERE p.ProductID = {0})", g.Key).ToListAsync(ct)).FirstOrDefault()?.Qty ?? 0;
                if (onHand > 0) result = (onHand * old.Cost + qty * newCost) / (onHand + qty);
            }
            result = Math.Round(result, 4);
            if (old is not null)
                await db.Database.ExecuteSqlRawAsync("UPDATE Product_CostAVG SET IsDelete = 1 WHERE CostID = {0}", new object[] { old.CostId }, ct);
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Product_CostAVG (ProductID, Cost, ProductListID, IsDelete) VALUES ({0}, {1}, {2}, 0)", new object[] { g.Key, result, productListId }, ct);
        }
    }
}
