using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Location
{
    public long LocationId { get; set; }
    public string? IdCode { get; set; }
    public string? NameThai { get; set; }
    public string? NameEng { get; set; }
    public string? Remark { get; set; }
    public long? EmpId { get; set; }
    public string? PrivilegeBy { get; set; }
    public long? EmpGroupId { get; set; }
    public long? AddressId { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }

    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
    [NotMapped] public Address Address { get; set; } = new();
    [NotMapped] public List<LocationDetail> Details { get; set; } = [];
}