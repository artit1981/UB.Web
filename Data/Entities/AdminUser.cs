namespace UB.Web.Data.Entities;

public sealed class AdminUser
{
    public long UserId { get; set; }

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public long? EmpId { get; set; }

    public long? PrivilegeId { get; set; }

    public string? Remark { get; set; }

    public long? CreateBy { get; set; }

    public DateTime? CreateTime { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? ModifiedTime { get; set; }

    public int? IsInActive { get; set; }

    public int? IsDelete { get; set; }

    public Employee? Employee { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CreateByUserName { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? ModifiedByUserName { get; set; }
}
