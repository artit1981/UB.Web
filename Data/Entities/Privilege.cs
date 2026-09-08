namespace UB.Web.Data.Entities;

public sealed class Privilege
{
    public long PrivilegeId { get; set; }

    public long MenuId { get; set; }

    public int PrivilegeData { get; set; }

    public string? PrivilegeCode { get; set; }

    public string? Remark { get; set; }

    public int? IsInActive { get; set; }

    public int? IsDelete { get; set; }

    public long? CreateBy { get; set; }

    public DateTime? CreateTime { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? ModifiedTime { get; set; }

    public Menu? Menu { get; set; }
}