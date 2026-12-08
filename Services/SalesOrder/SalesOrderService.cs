using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.SalesOrder;

/// <summary>
/// Sales order (legacy MasterType.SellOrders = 34) – same Orders/ProductList tables as the quotation.
/// NOTE: stock movement (legacy UpdateStock mode 1 / SN) is NOT done yet; it comes with the stock module.
/// </summary>
public sealed class SalesOrderService : QuotationService, ISalesOrderService
{
    protected override long TableId => 34;
    protected override string RefTable => "SellOrders";
    protected override string Route => "/sales-order";
    protected override string Label => "ใบสั่งขาย";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 1;   // legacy CheckIsUseStock = 1 (sum stock)

    public SalesOrderService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Reserve (legacy MasterType.Reserve = 53). Does not touch stock in the legacy system either.</summary>
public sealed class ReserveService : QuotationService, IReserveService
{
    protected override long TableId => 53;
    protected override string RefTable => "Reserve";
    protected override string Route => "/reserve";
    protected override string Label => "ใบสั่งจอง";
    protected override bool UsesQuotationDays => false;
    protected override string NewMakePoStatus => "Waiting";

    public ReserveService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Invoice (legacy MasterType.Invoice = 39): takes stock from the location chosen on each line (legacy mode 2).</summary>
public sealed class InvoiceService : QuotationService, IInvoiceService
{
    protected override long TableId => 39;
    protected override string RefTable => "Invoice";
    protected override string Route => "/invoice";
    protected override string Label => "ใบกำกับภาษี (ขาย)";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 2;

    public InvoiceService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Delivery note (legacy MasterType.Shiping = 41): same stock behaviour as the invoice.</summary>
public sealed class ShipingService : QuotationService, IShipingService
{
    protected override long TableId => 41;
    protected override string RefTable => "Shiping";
    protected override string Route => "/shipping";
    protected override string Label => "ใบส่งของ";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 2;

    public ShipingService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}
