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

/// <summary>Borrow / ยืมสินค้า (legacy MasterType.Borrow = 73): stock mode 2 like the invoice; the invoice can be made from it.</summary>
public sealed class BorrowService : QuotationService, IBorrowService
{
    protected override long TableId => 73;
    protected override string RefTable => "Borrow";
    protected override string Route => "/borrow";
    protected override string Label => "ยืมสินค้า (ขาย)";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 2;

    public BorrowService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Online tax invoice (legacy MasterType.InvoiceOnline = 111): same behaviour as the invoice.</summary>
public sealed class InvoiceOnlineService : QuotationService, IInvoiceOnlineService
{
    protected override long TableId => 111;
    protected override string RefTable => "InvoiceOnline";
    protected override string Route => "/invoice-online";
    protected override string Label => "ใบกำกับภาษีออนไลน์";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 2;

    public InvoiceOnlineService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Abbreviated tax invoice (legacy MasterType.InvoiceAbb = 116): same behaviour as the invoice.</summary>
public sealed class InvoiceAbbService : QuotationService, IInvoiceAbbService
{
    protected override long TableId => 116;
    protected override string RefTable => "InvoiceAbb";
    protected override string Route => "/invoice-abb";
    protected override string Label => "ใบกำกับภาษีอย่างย่อ";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 2;

    public InvoiceAbbService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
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

/// <summary>Debit note (legacy MasterType.AddCredit = 54): credit/debit note with product lines; StockType N/O/I (legacy mode 3).</summary>
public sealed class AddCreditService : QuotationService, IAddCreditService
{
    protected override long TableId => 54;
    protected override string RefTable => "AddCredit";
    protected override string Route => "/add-credit";
    protected override string Label => "บันทึกเพิ่มหนี้";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 3;
    protected override bool ClosesSource => false;

    public AddCreditService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Credit note (legacy MasterType.ReduceCredit = 55): credit/debit note with product lines; StockType N/O/I (legacy mode 3).</summary>
public sealed class ReduceCreditService : QuotationService, IReduceCreditService
{
    protected override long TableId => 55;
    protected override string RefTable => "ReduceCredit";
    protected override string Route => "/reduce-credit";
    protected override string Label => "บันทึกลดหนี้";
    protected override bool UsesQuotationDays => false;
    protected override int StockMode => 3;
    protected override bool ClosesSource => false;

    public ReduceCreditService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Purchase order (legacy MasterType.PurchaseOrder = 48): same Orders / ProductList tables, the party is an Agency.</summary>
public sealed class PurchaseOrderService : QuotationService, IPurchaseOrderService
{
    protected override long TableId => 48;
    protected override string RefTable => "PurchaseOrder";
    protected override string Route => "/purchase-order";
    protected override string Label => "ใบสั่งซื้อ";
    protected override bool UsesQuotationDays => false;
    protected override bool UpdatesReserve => true;

    public PurchaseOrderService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Cancel purchase / ยกเลิกการสั่งซื้อ (legacy CancelPO = 87): made from reserve lines like a purchase order, but it only "uses up" the quantity so the reserve is treated as ordered.</summary>
public sealed class CancelPoService : QuotationService, ICancelPoService
{
    protected override long TableId => 87;
    protected override string RefTable => "CancelPO";
    protected override string Route => "/cancel-po";
    protected override string Label => "ยกเลิกการสั่งซื้อ";
    protected override bool UsesQuotationDays => false;
    protected override bool UpdatesReserve => true;

    public CancelPoService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Comparison quotation / ใบเสนอราคาคู่เทียบ (legacy MasterType.Quotation2 = 103): same form and lines as the quotation, stored as its own document type.</summary>
public sealed class Quotation2Service : QuotationService, IQuotation2Service
{
    protected override long TableId => 103;
    protected override string RefTable => "Quotation2";
    protected override string Route => "/quotation2";
    protected override string Label => "ใบเสนอราคาคู่เทียบ";

    public Quotation2Service(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}
