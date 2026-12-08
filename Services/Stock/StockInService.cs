using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Stock;

/// <summary>
/// Stock in / นำสินค้าเข้าระบบ (legacy MasterType.StockIn = 40, CheckIsUseStock = 4): adds the quantities to the line
/// location and to the sum-stock location. Usually created from a purchase order, whose status follows the received quantities
/// (Open → Waiting → Receive).
/// </summary>
public sealed class StockInService : QuotationService, IStockInService
{
    protected override long TableId => 40;
    protected override string RefTable => "StockIn";
    protected override string Route => "/stock-in";
    protected override string Label => "นำสินค้าเข้าระบบ";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 4;
    protected override bool HasParty => false;

    public StockInService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    /// <summary>Quantity already received by stock-in documents for each product of a purchase order (main unit).</summary>
    private static async Task<Dictionary<long, long>> ReceivedAsync(UBDbContext db, long poId, CancellationToken ct)
    {
        var rows = await db.Database.SqlQueryRaw<ReceivedRow>(
            "SELECT l.ProductID AS ProductId, CAST(SUM(l.Units) AS bigint) AS Units FROM ProductList l " +
            "INNER JOIN Orders s ON s.OrderID = l.RefID AND l.RefTable = 'StockIn' " +
            "INNER JOIN OrdersRef r ON r.OrderID = s.OrderID AND r.IsDelete = 0 " +
            "WHERE r.RefOrderID = {0} AND s.IsDelete = 0 AND s.IsCancel = 0 AND l.IsDelete = 0 AND l.IsShow = 1 GROUP BY l.ProductID", poId).ToListAsync(ct);
        return rows.ToDictionary(x => x.ProductId, x => x.Units);
    }

    /// <summary>legacy GetUnitNotRef: Open = nothing received, Waiting = partly received, Receive = everything received.</summary>
    protected override async Task SetSourceStatusAsync(UBDbContext db, long poId, CancellationToken ct)
    {
        var ordered = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == poId && x.RefTable == "PurchaseOrder" && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .GroupBy(x => x.ProductId).Select(g => new { Product = g.Key ?? 0, Units = g.Sum(x => x.Units ?? 0) }).ToListAsync(ct);
        var received = await ReceivedAsync(db, poId, ct);
        var any = received.Values.Any(v => v > 0);
        var all = ordered.Count > 0 && ordered.All(o => received.GetValueOrDefault(o.Product) >= o.Units);
        var status = !any ? "Open" : all ? "Receive" : "Waiting";
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = {0} WHERE OrderID = {1} AND IsCancel = 0", new object[] { status, poId }, ct);
    }

    /// <summary>Prefill from a purchase order with the quantities that have not been received yet.</summary>
    public override async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var o = await base.BuildFromSourceAsync(sourceId, sourceTableId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var received = await ReceivedAsync(db, sourceId, ct);
        foreach (var l in o.Lines.ToList())
        {
            var done = received.GetValueOrDefault(l.ProductId ?? 0);
            var consumed = Math.Min(done, l.Units ?? 0);          // received quantity is consumed line by line
            received[l.ProductId ?? 0] = done - consumed;
            var rest = (l.Units ?? 0) - consumed;
            if (rest <= 0) { o.Lines.Remove(l); continue; }
            l.Units = rest; l.Price = 0; l.Discount = 0; l.Total = 0;
        }
        o.CustomerId = 0;
        return o;
    }
}

internal sealed class ReceivedRow { public long ProductId { get; set; } public long Units { get; set; } }
