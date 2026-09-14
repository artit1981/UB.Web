using EmployeeEntity = UB.Web.Data.Entities.Employee;

namespace UB.Web.Services.Employee;

public interface IEmployeeService
{
    Task<(IReadOnlyList<EmployeeEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EmployeeEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<EmployeeEntity?> GetByIdAsync(
        long employeeId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        EmployeeEntity employee,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long employeeId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Data.Entities.Province>> GetProvincesAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPositionOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetEmpGroupOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetTerritoryOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPrefixThaiOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Models.Employee.EmployeeLookupOption>> GetPrefixEngOptionsAsync(
        CancellationToken cancellationToken = default);
}
