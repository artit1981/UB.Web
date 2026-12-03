using CreditRoleEntity = UB.Web.Data.Entities.CreditRole;

namespace UB.Web.Services.CreditRole;

public interface ICreditRoleService
{
    Task<(IReadOnlyList<CreditRoleEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CreditRoleEntity?> GetByIdAsync(long creditGroupId, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(CreditRoleEntity creditGroup, CancellationToken cancellationToken = default);
    Task DeleteAsync(long creditGroupId, CancellationToken cancellationToken = default);
}
