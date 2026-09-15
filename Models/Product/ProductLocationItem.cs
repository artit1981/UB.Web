namespace UB.Web.Models.Product;

public sealed class ProductLocationItem
{
    public long Id { get; set; }
    public long Seq { get; set; }
    public long LocationId { get; set; }
    public long LocationDetailId { get; set; }
    public long KeepMin { get; set; }
    public long KeepMax { get; set; }
    public bool IsInactive { get; set; }
    public string IsMain { get; set; } = string.Empty;
    public string LocationCode { get; set; } = string.Empty;
    public string LocationName { get; set; } = string.Empty;
    public string LocationDetailCode { get; set; } = string.Empty;
    public string LocationDetailName { get; set; } = string.Empty;
}
