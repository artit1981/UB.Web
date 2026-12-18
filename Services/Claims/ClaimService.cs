using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;
using UB.Web.Services.Stock;

namespace UB.Web.Services.Claims;

/// <summary>
/// Claim chain (legacy): Invoice / Shipping → Claim (67) → Claim to supplier (68) → Supplier claim result (101) → Claim return (102);
/// Claim → Expose (83). Only the claim return moves stock (stock type N / O / I like a credit note); the others are paper documents.
/// </summary>
internal static class ClaimFlow
{
    /// <summary>Open = nothing converted, Waiting = partly (by quantity per product), Close = everything converted (legacy GetUnitNotRef).</summary>
    public static async Task UpdateStatusAsync(UBDbContext db, long sourceId, string sourceRef, string[] childRefs, CancellationToken ct)
    {
        var ordered = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == sourceId && x.RefTable == sourceRef && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .GroupBy(x => x.ProductId).Select(g => new { Product = g.Key ?? 0, Units = g.Sum(x => x.Units ?? 0) }).ToListAsync(ct);
        var done = await DoneAsync(db, sourceId, childRefs, ct);
        var any = done.Values.Any(v => v > 0);
        var all = ordered.Count > 0 && ordered.All(o => done.GetValueOrDefault(o.Product) >= o.Units);
        var status = all ? "Close" : any ? "Waiting" : "Open";
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = {0} WHERE OrderID = {1} AND IsCancel = 0", new object[] { status, sourceId }, ct);
    }

    public static async Task<Dictionary<long, long>> DoneAsync(UBDbContext db, long sourceId, string[] childRefs, CancellationToken ct)
    {
        var total = new Dictionary<long, long>();
        foreach (var r in childRefs)
            foreach (var kv in await PurchaseFlow.QtyAsync(db, sourceId, r, ct))
                total[kv.Key] = total.GetValueOrDefault(kv.Key) + kv.Value;
        return total;
    }

    /// <summary>Keeps only the quantities of the source not yet carried by earlier documents.</summary>
    public static async Task<OrderHeader> RemainingAsync(UBDbContext db, OrderHeader o, long sourceId, string[] childRefs, CancellationToken ct)
    {
        var done = await DoneAsync(db, sourceId, childRefs, ct);
        foreach (var l in o.Lines.ToList())
        {
            var had = done.GetValueOrDefault(l.ProductId ?? 0);
            var consumed = Math.Min(had, l.Units ?? 0);
            done[l.ProductId ?? 0] = had - consumed;
            var rest = (l.Units ?? 0) - consumed;
            if (rest <= 0) { o.Lines.Remove(l); continue; }
            if (rest != l.Units) { var f = (decimal)rest / (l.Units ?? 1); l.Total = Math.Round((l.Total ?? 0) * f, 2); l.Units = rest; }
        }
        return o;
    }
}

/// <summary>Claim received from a customer (67), made from an invoice or delivery note. The source status is not changed.</summary>
public sealed class ClaimService : QuotationService, IClaimService
{
    protected override long TableId => 67;
    protected override string RefTable => "Claim";
    protected override string Route => "/claim";
    protected override string Label => "รับแจ้งเคลม";
    protected override bool UsesQuotationDays => false;
    protected override bool HasClaim => true;
    protected override bool ClosesSource => false;
    protected override bool AllowClosedSource => true;

    public ClaimService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Expose / ทำรายการเบิก (83), made from a claim. The source status is not changed.</summary>
public sealed class ExposeService : QuotationService, IExposeService
{
    protected override long TableId => 83;
    protected override string RefTable => "Expose";
    protected override string Route => "/expose";
    protected override string Label => "ทำรายการเบิก";
    protected override bool UsesQuotationDays => false;
    protected override bool HasClaim => true;
    protected override bool ClosesSource => false;
    protected override bool AllowClosedSource => true;

    public ExposeService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Claim sent to the supplier (68), made from a claim; the claim is closed once converted (re-opened when this is deleted).</summary>
public sealed class ClaimOutService : QuotationService, IClaimOutService
{
    protected override long TableId => 68;
    protected override string RefTable => "ClaimOut";
    protected override string Route => "/claim-out";
    protected override string Label => "แจ้งเคลม Supplier";
    protected override bool UsesQuotationDays => false;
    protected override bool HasClaim => true;

    public ClaimOutService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Supplier claim result (101), made from a claim to the supplier; the source follows the converted quantities.</summary>
public sealed class ClaimResultService : QuotationService, IClaimResultService
{
    protected override long TableId => 101;
    protected override string RefTable => "ClaimResult";
    protected override string Route => "/claim-result";
    protected override string Label => "ผลการเคลม Supplier";
    protected override bool UsesQuotationDays => false;
    protected override bool HasClaim => true;

    public ClaimResultService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    protected override Task SetSourceStatusAsync(UBDbContext db, long sourceId, CancellationToken ct)
        => ClaimFlow.UpdateStatusAsync(db, sourceId, "ClaimOut", ["ClaimResult"], ct);

    public override async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var o = await base.BuildFromSourceAsync(sourceId, sourceTableId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await ClaimFlow.RemainingAsync(db, o, sourceId, ["ClaimResult"], ct);
    }
}

/// <summary>Claim return to the customer (102), made from a supplier claim result; stock type N / O / I like a credit note.</summary>
public sealed class ClaimReturnService : QuotationService, IClaimReturnService
{
    protected override long TableId => 102;
    protected override string RefTable => "ClaimReturn";
    protected override string Route => "/claim-return";
    protected override string Label => "เคลม(ส่งคืน)";
    protected override bool UsesQuotationDays => false;
    protected override bool HasClaim => true;
    protected override int StockMode => 3;

    public ClaimReturnService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    protected override Task SetSourceStatusAsync(UBDbContext db, long sourceId, CancellationToken ct)
        => ClaimFlow.UpdateStatusAsync(db, sourceId, "ClaimResult", ["ClaimReturn"], ct);

    public override async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var o = await base.BuildFromSourceAsync(sourceId, sourceTableId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await ClaimFlow.RemainingAsync(db, o, sourceId, ["ClaimReturn"], ct);
    }
}
