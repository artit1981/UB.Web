namespace UB.Web.Data.Entities;

public sealed class LocationDetail
{
    public long LocationDetailId { get; set; }
    public long RefId { get; set; }
    public string? IdCode { get; set; }
    public string? NameThai { get; set; }
    public string? Remark { get; set; }
}