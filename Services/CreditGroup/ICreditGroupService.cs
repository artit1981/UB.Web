using CreditGroupEntity = UB.Web.Data.Entities.CreditGroup;

namespace UB.Web.Services.CreditGroup;

public interface ICreditGroupService
{
    Task<(IReadOnlyList<CreditGroupEntity> Items, int TotalCount)> GetPageAsync(string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<CreditGroupEntity?> GetByIdAsync(long creditGroupId, CancellationToken cancellationToken = default);
    Task<long> SaveAsync(CreditGroupEntity creditGroup, CancellationToken cancellationToken = default);
    Task DeleteAsync(long creditGroupId, CancellationToken cancellationToken = default);
}
