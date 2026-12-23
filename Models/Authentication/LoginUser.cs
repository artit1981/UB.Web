namespace UB.Web.Models.Authentication;

public sealed class LoginUser
{
    public long UserId { get; set; }

    public string Username { get; set; } = string.Empty;

    public long EmployeeId { get; set; }

    public string EmployeeName { get; set; } = string.Empty;

    public long PrivilegeId { get; set; }

    public string PrivilegeCode { get; set; } = string.Empty;

    public long? TerritoryId { get; set; }

    public int ViewLevel { get; set; }

    public int TenantId { get; set; } = 1;

    public bool IsAuthenticated { get; set; }
}