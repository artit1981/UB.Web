namespace UB.Web.Data.Entities;

public sealed class Department
{
    public long DepartmentId { get; set; }
    public long? ManagerId { get; set; }
    public string? Code { get; set; }
    public string? NameThai { get; set; }
    public string? NameEng { get; set; }
    public string? Remark { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CreateByUserName { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? ModifiedByUserName { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? ManagerName { get; set; }
}
