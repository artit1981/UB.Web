namespace UB.Web.Models.Quotation;

/// <summary>Describes one Orders-table document type so the same pages can serve several screens.</summary>
public sealed class OrderDocKind
{
    public string Label { get; init; } = "";        // Thai name
    public string English { get; init; } = "";
    public string BaseRoute { get; init; } = "";    // e.g. /quotation
    public string RefTable { get; init; } = "";     // Note / FileAttach RefTable
    public bool IsQuotation { get; init; }
    public bool CanPrint { get; init; } = true;
    public bool UsesLocation { get; init; }          // lines carry a stock location (invoice / shipping)
    public long TableId { get; init; }              // legacy MasterType / Orders.TableID

    public static readonly OrderDocKind Quotation = new() { Label = "ใบเสนอราคา", English = "Quotation", BaseRoute = "/quotation", RefTable = "Quotation", IsQuotation = true, TableId = 35 };
    public static readonly OrderDocKind SalesOrder = new() { Label = "ใบสั่งขาย", English = "Sales Order", BaseRoute = "/sales-order", RefTable = "SellOrders", IsQuotation = false, TableId = 34 };
    public static readonly OrderDocKind Reserve = new() { Label = "ใบสั่งจอง", English = "Reserve", BaseRoute = "/reserve", RefTable = "Reserve", IsQuotation = false, TableId = 53 };
    public static readonly OrderDocKind Bill = new() { Label = "ใบวางบิล", English = "Bill", BaseRoute = "/bill", RefTable = "Bill", IsQuotation = false, CanPrint = false, TableId = 44 };
    public static readonly OrderDocKind Receipt = new() { Label = "ใบเสร็จรับเงิน", English = "Receipt", BaseRoute = "/receipt", RefTable = "Receipt", IsQuotation = false, CanPrint = false, TableId = 56 };
    public static readonly OrderDocKind Invoice = new() { Label = "ใบกำกับภาษี (ขาย)", English = "Invoice", BaseRoute = "/invoice", RefTable = "Invoice", IsQuotation = false, UsesLocation = true, TableId = 39 };
    public static readonly OrderDocKind Shiping = new() { Label = "ใบส่งของ", English = "Shipping", BaseRoute = "/shipping", RefTable = "Shiping", IsQuotation = false, UsesLocation = true, TableId = 41 };
}
