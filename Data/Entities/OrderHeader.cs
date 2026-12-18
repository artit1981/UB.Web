using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

/// <summary>Legacy table Orders. TableID separates document types (Quotation = 35).</summary>
public sealed class OrderHeader
{
    public long OrderId { get; set; }
    public long? TableId { get; set; }
    public string? OrderCode { get; set; }
    public string? PO { get; set; }
    public DateTime? OrderDate { get; set; }
    public DateTime? ShipingDate { get; set; }
    public DateTime? ExpireDate { get; set; }
    public int? QuotationDays { get; set; }
    public long? CustomerId { get; set; }
    public long? EmpId { get; set; }
    public long? SaleOwnerId { get; set; }
    public long? CreditRuleId { get; set; }
    public long? VatTypeId { get; set; }
    public long? CurrencyId { get; set; }
    public decimal? ExchangeRate { get; set; }
    public long? ShipingById { get; set; }
    public long? ShipingMethodeId { get; set; }   // legacy spelling
    public long? BillMedthodId { get; set; }      // legacy spelling
    public long? ShipingRuleId { get; set; }
    public string? PayType { get; set; }
    public string? OrderStatus { get; set; }
    public string? OrderStatus2 { get; set; }
    public int? IsCancel { get; set; }
    public string? CancelRemark { get; set; }
    public int? IsNotPass { get; set; }
    public decimal? Total { get; set; }
    public decimal? DiscountPercen { get; set; }
    public decimal? DiscountAmount { get; set; }
    public decimal? VatPercen { get; set; }
    public decimal? VatAmount { get; set; }
    public int? IsEditVat { get; set; }
    public decimal? GrandTotal { get; set; }
    public decimal? PledgeTotal { get; set; }
    public decimal? PayTotal { get; set; }
    public decimal? TaxTotal { get; set; }
    public string? Remark { get; set; }
    public string? SendBy { get; set; }
    public int? QuotationRemarkId { get; set; }
    public long? CampaignId { get; set; }
    public int? IsMass { get; set; }

    // columns the legacy INSERT always fills (kept so NOT NULL columns get a value)
    public long? RefBillId { get; set; }
    public long? RefReceiptId { get; set; }
    public long? AgencyId { get; set; }
    public string? TaxCanYes { get; set; }
    public string? TaxCondition { get; set; }
    public DateTime? TaxMonthYear { get; set; }
    public string? TaxNumber { get; set; }
    public string? TaxRemark { get; set; }
    public string? TaxSection { get; set; }
    public string? TaxType { get; set; }
    public string? InvoiceSuplierId { get; set; }
    public string? Institute { get; set; }
    public string? StockType { get; set; }
    public int? IsSumStock { get; set; }
    public int? IsMakePO { get; set; }
    public string? MakePOStatus { get; set; }
    public string? ClaimRemark { get; set; }
    public string? ClaimResult { get; set; }

    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }

    /// <summary>Source documents (legacy OrdersRef) – set when converting, e.g. Quotation → Sales order.</summary>
    [NotMapped] public List<long> RefOrderIds { get; set; } = new();
    [NotMapped] public string? RefOrderCodes { get; set; }
    [NotMapped] public List<ChequeLine> Payments { get; set; } = new();   // Receipt only
    [NotMapped] public List<BillLine> BillLines { get; set; } = new();   // Bill / Receipt only
    [NotMapped] public List<OrderLine> Lines { get; set; } = new();
    [NotMapped] public List<UB.Web.Models.Quotation.TaxOrderLine> TaxLines { get; set; } = new();   // withholding-tax lines (table TaxOrder)
    /// <summary>Reserve documents a purchase order / cancel-PO was made from (OrdersRef.RefReserveID).</summary>
    [NotMapped] public List<long> RefReserveIds { get; set; } = new();
    [NotMapped] public string? RefReserveCodes { get; set; }
    [NotMapped] public List<Note> Notes { get; set; } = new();
    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
}
