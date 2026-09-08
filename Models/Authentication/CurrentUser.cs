namespace UB.Web.Models.Authentication;

public sealed class CurrentUser
{
    public long UserId { get; init; }

    public string Username { get; init; } = string.Empty;

    public long? EmployeeId { get; init; }

    public string EmployeeName { get; init; } = string.Empty;

    public long? PrivilegeId { get; init; }

    public string PrivilegeCode { get; init; } = string.Empty;

    public long? CompanyId { get; init; }

    public string CompanyName { get; init; } = string.Empty;

    public long? TerritoryId { get; init; }

    public int ViewLevel { get; init; }

    public bool IsAuthenticated { get; init; }
}