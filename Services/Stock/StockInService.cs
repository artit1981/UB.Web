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

    private sealed class CountRow { public int Cnt { get; set; } }

    // legacy frmStockIn.Save + modFunction.CheckIsWaitApproveStock: no stock-in while a recalculated stock (Product_Stock_Process) is waiting for approval
    protected override async Task BeforeSaveAsync(CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var n = (await db.Database.SqlQueryRaw<CountRow>("SELECT CAST(COUNT(*) AS int) AS Cnt FROM Product_Stock_Process WHERE IsComfirm = 0").ToListAsync(ct)).First().Cnt;
        if (n > 0) throw new InvalidOperationException("ไม่สามารถทำรายการได้ เนื่องจากระบบมีการคำนวนสต๊อกใหม่ กรุณาทำการอนุมัติสต๊อก");
    }

    public StockInService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    /// <summary>legacy GetUnitNotRef: Open = nothing received, Waiting = partly received, Receive = everything received.</summary>
    protected override async Task SetSourceStatusAsync(UBDbContext db, long poId, CancellationToken ct)
        => await PurchaseFlow.UpdatePoStatusAsync(db, poId, ct);

    /// <summary>Prefill from a purchase order with the quantities that have not been received yet.</summary>
    public override async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var o = await base.BuildFromSourceAsync(sourceId, sourceTableId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var received = await PurchaseFlow.QtyAsync(db, sourceId, "StockIn", ct);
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
