using DepartmentEntity = UB.Web.Data.Entities.Department;
using UB.Web.Models.Department;

namespace UB.Web.Services.Department;

public interface IDepartmentService
{
    Task<IReadOnlyList<DepartmentEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<DepartmentEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<DepartmentEntity?> GetByIdAsync(
        long departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DepartmentManagerOption>> GetManagerOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        DepartmentEntity department,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long departmentId,
        CancellationToken cancellationToken = default);
}
