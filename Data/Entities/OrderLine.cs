using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

/// <summary>Legacy table ProductList (RefID = OrderID, RefTable = document type name).</summary>
public sealed class OrderLine
{
    public long ProductListId { get; set; }
    public int? Seq { get; set; }
    public long? RefId { get; set; }
    public string? RefTable { get; set; }
    public long? ProductId { get; set; }
    public string? ProductName { get; set; }
    public string? ProductNameExt { get; set; }
    public long? UnitId { get; set; }
    public long? UnitMainId { get; set; }
    public decimal? RateUnit { get; set; }
    public long? AdjustUnit { get; set; }
    public long? Units { get; set; }
    public long? KeepMin { get; set; }
    public decimal? Price { get; set; }
    public decimal? PriceMain { get; set; }
    public decimal? RealPrice { get; set; }
    public decimal? Cost { get; set; }
    public decimal? Discount { get; set; }
    public decimal? Total { get; set; }
    public string? Remark { get; set; }
    public long? LocationDtlId { get; set; }
    public int? IsShow { get; set; }
    public int? IsMerge { get; set; }
    public int? IsConfirm { get; set; }
    public int? IsDelete { get; set; }
    public long? ProductListRefId { get; set; }
    public long? ProductListRefId2 { get; set; }
    public long? ProductListRefId3 { get; set; }
    public long? ProductListRefId4 { get; set; }
    public long? ProductListRefId5 { get; set; }
    public long? ProductListUnitRef1 { get; set; }
    public long? ProductListUnitRef2 { get; set; }
    public long? ProductListUnitRef3 { get; set; }
    public long? ProductListUnitRef4 { get; set; }
    public long? ProductListUnitRef5 { get; set; }
    public string? ClaimRemark { get; set; }
    public string? ClaimResult { get; set; }

    [NotMapped] public string? ProductCode { get; set; }
    /// <summary>Product uses serial numbers (Product.IsSN = 1).</summary>
    [NotMapped] public bool IsSn { get; set; }
    /// <summary>Serial numbers of this line, one per line of text (table SerialNumber).</summary>
    [NotMapped] public string? SerialText { get; set; }
}
