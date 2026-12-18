using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Stock;

/// <summary>
/// Buy-side documents created from a purchase order: buy invoice (ใบกำกับภาษีซื้อ, 58) and buy delivery note (ใบส่งของซื้อ, 74).
/// They do not move stock (stock-in does); they only follow the PO's quantities and status.
/// </summary>
public abstract class BuyDocService : QuotationService
{
    protected override bool UsesQuotationDays => false;
    protected override bool HasSupplierRef => true;

    protected BuyDocService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    protected override async Task SetSourceStatusAsync(UBDbContext db, long poId, CancellationToken ct)
        => await PurchaseFlow.UpdatePoStatusAsync(db, poId, ct);

    /// <summary>Prefill from a purchase order with the quantities not yet covered by earlier documents of this type.</summary>
    public override async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var o = await base.BuildFromSourceAsync(sourceId, sourceTableId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var done = await PurchaseFlow.QtyAsync(db, sourceId, RefTable, ct);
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

public sealed class InvoiceBuyService : BuyDocService, IInvoiceBuyService
{
    protected override long TableId => 58;
    protected override string RefTable => "InvoiceBuy";
    protected override string Route => "/invoice-buy";
    protected override string Label => "ใบกำกับภาษี(ซื้อ)";
    protected override bool CloseWhenCash => true;

    public InvoiceBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>
/// Other expenses / บันทึกค่าใช้จ่ายอื่นๆ (legacy MasterType.Asset = 59): created from a purchase order or on its own; no stock movement,
/// and the source status is not changed (legacy "Not change ref status"). The party can be a customer or a supplier.
/// </summary>
public sealed class AssetService : QuotationService, IAssetService
{
    protected override long TableId => 59;
    protected override bool HasTaxLines => true;
    protected override string RefTable => "Asset";
    protected override string Route => "/asset";
    protected override string Label => "บันทึกค่าใช้จ่ายอื่นๆ";
    protected override bool UsesQuotationDays => false;
    protected override bool HasSupplierRef => true;
    protected override bool ClosesSource => false;

    public AssetService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Buy-side debit note / ตั้งลูกหนี้ (legacy AddCreditBuy = 61): stock mode 3 like the sales credit/debit notes, party is the supplier.</summary>
public sealed class AddCreditBuyService : QuotationService, IAddCreditBuyService
{
    protected override long TableId => 61;
    protected override string RefTable => "AddCreditBuy";
    protected override string Route => "/add-credit-buy";
    protected override string Label => "ตั้งลูกหนี้(ซื้อ)";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 3;
    protected override bool ClosesSource => false;

    public AddCreditBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Buy-side credit note / บันทึกลดหนี้(ซื้อ) (legacy ReduceCreditBuy = 62): stock type "O" (goods returned to the supplier) checks stock.</summary>
public sealed class ReduceCreditBuyService : QuotationService, IReduceCreditBuyService
{
    protected override long TableId => 62;
    protected override string RefTable => "ReduceCreditBuy";
    protected override string Route => "/reduce-credit-buy";
    protected override string Label => "บันทึกลดหนี้(ซื้อ)";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 3;
    protected override bool ClosesSource => false;

    public ReduceCreditBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

public sealed class ShipingBuyService : BuyDocService, IShipingBuyService
{
    protected override long TableId => 74;
    protected override string RefTable => "ShipingBuy";
    protected override string Route => "/shipping-buy";
    protected override string Label => "ใบส่งของ(ซื้อ)";

    public ShipingBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}
