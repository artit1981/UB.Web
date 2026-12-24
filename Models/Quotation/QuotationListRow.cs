namespace UB.Web.Models.Quotation;

public sealed class QuotationListRow
{
    public long OrderId { get; set; }
    public string? OrderCode { get; set; }
    public DateTime? OrderDate { get; set; }
    public DateTime? ExpireDate { get; set; }
    public string? CustomerName { get; set; }
    public string? OrderStatus { get; set; }
    public decimal GrandTotal { get; set; }
    public bool IsCancel { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public string? MakePoStatus { get; set; }     // reserve only (legacy column "สร้างใบสั่งซื้อ")
    public string? PoCode { get; set; }           // reserve only: latest PO / cancel-PO made from it
}

public sealed class QuotationProductOption
{
    public long ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public long UnitId { get; set; }
    public decimal Price { get; set; }
    /// <summary>Latest average cost of the product (Product_CostAVG), 0 when none.</summary>
    public decimal Cost { get; set; }
    public long LocationId { get; set; }
    public bool IsSn { get; set; }
}
