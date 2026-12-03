namespace UB.Web.Models.Quotation;

/// <summary>Describes one Orders-table document type so the same pages can serve several screens.</summary>
public sealed class OrderDocKind
{
    public string Label { get; init; } = "";        // Thai name
    public string English { get; init; } = "";
    public string BaseRoute { get; init; } = "";    // e.g. /quotation
    public string RefTable { get; init; } = "";     // Note / FileAttach RefTable
    public bool IsQuotation { get; init; }
    public long TableId { get; init; }              // legacy MasterType / Orders.TableID

    public static readonly OrderDocKind Quotation = new() { Label = "ใบเสนอราคา", English = "Quotation", BaseRoute = "/quotation", RefTable = "Quotation", IsQuotation = true, TableId = 35 };
    public static readonly OrderDocKind SalesOrder = new() { Label = "ใบสั่งขาย", English = "Sales Order", BaseRoute = "/sales-order", RefTable = "SellOrders", IsQuotation = false, TableId = 34 };
    public static readonly OrderDocKind Reserve = new() { Label = "ใบสั่งจอง", English = "Reserve", BaseRoute = "/reserve", RefTable = "Reserve", IsQuotation = false, TableId = 53 };
}
