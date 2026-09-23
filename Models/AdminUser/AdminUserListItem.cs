namespace UB.Web.Models.AdminUser;

public sealed class AdminUserListItem
{
    public long UserId { get; set; }
    public string? UserName { get; set; }
    public long? EmpId { get; set; }
    public string? EmployeeName { get; set; }
    public long? PrivilegeId { get; set; }
    public string? PrivilegeCode { get; set; }
    public string? Remark { get; set; }
    public int IsInActive { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public string? CreateByUserName { get; set; }
    public string? ModifiedByUserName { get; set; }
}
