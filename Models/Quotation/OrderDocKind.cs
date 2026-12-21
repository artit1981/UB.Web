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
    public bool NoPricing { get; init; }             // stock-in: no party, price or VAT
    public bool IsPurchase { get; init; }            // buy side: the party is an Agency (เจ้าหนี้) instead of a customer
    public bool PartyBoth { get; init; }             // expense document: the party may be a customer or a supplier
    public string Party => PartyBoth ? "ลูกค้า/เจ้าหนี้" : IsPurchase ? "เจ้าหนี้" : "ลูกค้า";
    public bool HasClaim { get; init; }              // claim documents: symptom / result on header, "claim shipping" wording, return-date label
    public string ClaimLineColumn { get; init; } = "";   // "remark" = symptom per line, "result" = claim result per line
    public bool HasReserveRef { get; init; }         // purchase order / cancel-PO: shows the reserve documents it was made from
    public bool FromAnyStatus { get; init; }         // may be made from a source in any status (claim, expose: the source status is not changed)
    public bool HasTax { get; init; }                // withholding-tax tab (table TaxOrder): expense document
    public bool HasSn { get; init; }                 // lines of serial-number products carry S/N (sales order, stock in, credit / debit note)
    public bool HasSupplierRef { get; init; }        // buy invoice / delivery note: supplier document number
    public bool HasStockType { get; init; }          // credit / debit note: N = no stock, O = stock out, I = stock back
    public bool UsesLocation { get; init; }          // lines carry a stock location (invoice / shipping)
    public long TableId { get; init; }              // legacy MasterType / Orders.TableID

    public static readonly OrderDocKind Quotation = new() { Label = "ใบเสนอราคา", English = "Quotation", BaseRoute = "/quotation", RefTable = "Quotation", IsQuotation = true, TableId = 35 };
    public static readonly OrderDocKind Quotation2 = new() { Label = "ใบเสนอราคาคู่เทียบ", English = "Comparison quotation", BaseRoute = "/quotation2", RefTable = "Quotation2", IsQuotation = true, TableId = 103 };
    public static readonly OrderDocKind SalesOrder = new() { Label = "ใบสั่งขาย", English = "Sales Order", BaseRoute = "/sales-order", RefTable = "SellOrders", IsQuotation = false, HasSn = true, TableId = 34 };
    public static readonly OrderDocKind Reserve = new() { Label = "ใบสั่งจอง", English = "Reserve", BaseRoute = "/reserve", RefTable = "Reserve", IsQuotation = false, TableId = 53 };
    public static readonly OrderDocKind Bill = new() { Label = "ใบวางบิล", English = "Bill", BaseRoute = "/bill", RefTable = "Bill", IsQuotation = false, TableId = 44 };
    public static readonly OrderDocKind Receipt = new() { Label = "ใบเสร็จรับเงิน", English = "Receipt", BaseRoute = "/receipt", RefTable = "Receipt", IsQuotation = false, TableId = 56 };
    public static readonly OrderDocKind AddCredit = new() { Label = "บันทึกเพิ่มหนี้", English = "Debit note", BaseRoute = "/add-credit", RefTable = "AddCredit", IsQuotation = false, HasSn = true, UsesLocation = true, HasStockType = true, TableId = 54 };
    public static readonly OrderDocKind ReduceCredit = new() { Label = "บันทึกลดหนี้", English = "Credit note", BaseRoute = "/reduce-credit", RefTable = "ReduceCredit", IsQuotation = false, HasSn = true, UsesLocation = true, HasStockType = true, TableId = 55 };
    public static readonly OrderDocKind PurchaseOrder = new() { Label = "ใบสั่งซื้อ", English = "Purchase order", BaseRoute = "/purchase-order", RefTable = "PurchaseOrder", IsQuotation = false, IsPurchase = true, HasReserveRef = true, TableId = 48 };
    public static readonly OrderDocKind CancelPO = new() { Label = "ยกเลิกการสั่งซื้อ", English = "Cancel purchase", BaseRoute = "/cancel-po", RefTable = "CancelPO", IsQuotation = false, IsPurchase = true, HasReserveRef = true, TableId = 87 };
    public static readonly OrderDocKind ReceiptCut = new() { Label = "ตัดรับชำระ", English = "Receipt cut", BaseRoute = "/receipt-cut", RefTable = "ReceiptCut", IsQuotation = false, TableId = 77 };
    public static readonly OrderDocKind ReceiptBuy = new() { Label = "ใบเสร็จรับเงิน/ชำระเงิน(ซื้อ)", English = "Purchase receipt", BaseRoute = "/receipt-buy", RefTable = "ReceiptBuy", IsQuotation = false, IsPurchase = true, TableId = 70 };
    public static readonly OrderDocKind AddCreditBuy = new() { Label = "ตั้งลูกหนี้(ซื้อ)", English = "Purchase debit note", BaseRoute = "/add-credit-buy", RefTable = "AddCreditBuy", IsQuotation = false, IsPurchase = true, UsesLocation = true, HasStockType = true, TableId = 61 };
    public static readonly OrderDocKind ReduceCreditBuy = new() { Label = "บันทึกลดหนี้(ซื้อ)", English = "Purchase credit note", BaseRoute = "/reduce-credit-buy", RefTable = "ReduceCreditBuy", IsQuotation = false, IsPurchase = true, UsesLocation = true, HasStockType = true, TableId = 62 };
    public static readonly OrderDocKind Claim = new() { Label = "รับแจ้งเคลม", English = "Claim", BaseRoute = "/claim", RefTable = "Claim", IsQuotation = false, HasClaim = true, FromAnyStatus = true, ClaimLineColumn = "remark", TableId = 67 };
    public static readonly OrderDocKind Expose = new() { Label = "ทำรายการเบิก", English = "Expose", BaseRoute = "/expose", RefTable = "Expose", IsQuotation = false, HasClaim = true, FromAnyStatus = true, TableId = 83 };
    public static readonly OrderDocKind ClaimOut = new() { Label = "แจ้งเคลม Supplier", English = "Claim to supplier", BaseRoute = "/claim-out", RefTable = "ClaimOut", IsQuotation = false, IsPurchase = true, HasClaim = true, ClaimLineColumn = "remark", TableId = 68 };
    public static readonly OrderDocKind ClaimResult = new() { Label = "ผลการเคลม Supplier", English = "Supplier claim result", BaseRoute = "/claim-result", RefTable = "ClaimResult", IsQuotation = false, IsPurchase = true, HasClaim = true, ClaimLineColumn = "result", TableId = 101 };
    public static readonly OrderDocKind ClaimReturn = new() { Label = "เคลม(ส่งคืน)", English = "Claim return", BaseRoute = "/claim-return", RefTable = "ClaimReturn", IsQuotation = false, HasClaim = true, ClaimLineColumn = "result", UsesLocation = true, HasStockType = true, TableId = 102 };
    public static readonly OrderDocKind Asset = new() { Label = "บันทึกค่าใช้จ่ายอื่นๆ", English = "Other expenses", BaseRoute = "/asset", RefTable = "Asset", IsQuotation = false, IsPurchase = true, HasSupplierRef = true, PartyBoth = true, HasTax = true, TableId = 59 };
    public static readonly OrderDocKind InvoiceBuy = new() { Label = "ใบกำกับภาษี(ซื้อ)", English = "Purchase invoice", BaseRoute = "/invoice-buy", RefTable = "InvoiceBuy", IsQuotation = false, IsPurchase = true, HasSupplierRef = true, TableId = 58 };
    public static readonly OrderDocKind Borrow = new() { Label = "ยืมสินค้า (ขาย)", English = "Borrow", BaseRoute = "/borrow", RefTable = "Borrow", IsQuotation = false, UsesLocation = true, TableId = 73 };
    public static readonly OrderDocKind InvoiceOnline = new() { Label = "ใบกำกับภาษีออนไลน์", English = "Online invoice", BaseRoute = "/invoice-online", RefTable = "InvoiceOnline", IsQuotation = false, UsesLocation = true, TableId = 111 };
    public static readonly OrderDocKind InvoiceAbb = new() { Label = "ใบกำกับภาษีอย่างย่อ", English = "Abbreviated invoice", BaseRoute = "/invoice-abb", RefTable = "InvoiceAbb", IsQuotation = false, UsesLocation = true, TableId = 116 };
    public static readonly OrderDocKind ShipingBuy = new() { Label = "ใบส่งของ(ซื้อ)", English = "Purchase delivery note", BaseRoute = "/shipping-buy", RefTable = "ShipingBuy", IsQuotation = false, IsPurchase = true, HasSupplierRef = true, TableId = 74 };
    public static readonly OrderDocKind StockIn = new() { Label = "นำสินค้าเข้าระบบ", English = "Stock in", BaseRoute = "/stock-in", RefTable = "StockIn", IsQuotation = false, HasSn = true, IsPurchase = true, NoPricing = true, UsesLocation = true, TableId = 40 };
    public static readonly OrderDocKind Invoice = new() { Label = "ใบกำกับภาษี (ขาย)", English = "Invoice", BaseRoute = "/invoice", RefTable = "Invoice", IsQuotation = false, UsesLocation = true, TableId = 39 };
    public static readonly OrderDocKind Shiping = new() { Label = "ใบส่งของ", English = "Shipping", BaseRoute = "/shipping", RefTable = "Shiping", IsQuotation = false, UsesLocation = true, TableId = 41 };
}
