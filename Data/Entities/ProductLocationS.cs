namespace UB.Web.Data.Entities;

public sealed class ProductLocationS
{
    public long Id { get; set; }
    public long Seq { get; set; }
    public long RefId { get; set; }
    public long LocationId { get; set; }
    public long LocationDetailId { get; set; }
    public long KeepMin { get; set; }
    public long KeepMax { get; set; }
    public int IsDelete { get; set; }
    public int IsInactive { get; set; }
    public string? IsMain { get; set; }
}
