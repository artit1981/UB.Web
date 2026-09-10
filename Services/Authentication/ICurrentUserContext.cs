namespace UB.Web.Services.Authentication;

public interface ICurrentUserContext
{
    bool IsAuthenticated { get; }

    long UserId { get; }

    string Username { get; }

    long EmployeeId { get; }

    string EmployeeName { get; }

    long PrivilegeId { get; }

    string PrivilegeCode { get; }

    long? TerritoryId { get; }

    int ViewLevel { get; }

    long? CompanyId { get; }
}