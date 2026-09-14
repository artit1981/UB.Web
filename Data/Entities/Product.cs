using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Product
{
    public long ProductId { get; set; }
    public string? ProductCode { get; set; }
    public string? ProductName { get; set; }
    public string? ProductNameEng { get; set; }
    public int? CostType { get; set; }
    public int? TaxType { get; set; }
    public decimal? PriceStandard { get; set; }
    public decimal? Price1 { get; set; }
    public decimal? Price2 { get; set; }
    public decimal? Price3 { get; set; }
    public decimal? Price4 { get; set; }
    public decimal? Price5 { get; set; }
    public decimal? Price6 { get; set; }
    public int? IsProductSet { get; set; }
    public int? IsSN { get; set; }
    public long? UnitMainId { get; set; }
    public long? UnitSecondId { get; set; }
    public long? ProductBrandId { get; set; }
    public long? ProductGroupId { get; set; }
    public long? ProductTypeId { get; set; }
    public long? ProductGuaranteeId { get; set; }
    public long? UnitMainIdBuy { get; set; }
    public string? Weight { get; set; }
    public string? Size { get; set; }
    public string? Generation { get; set; }
    public string? Color { get; set; }
    public string? Sku1 { get; set; }
    public string? Sku2 { get; set; }
    public string? Sku3 { get; set; }
    public string? Sku4 { get; set; }
    public string? Sku5 { get; set; }
    public string? BarCode { get; set; }
    public string? Remark { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }

    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
}