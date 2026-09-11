using TerritoryEntity = UB.Web.Data.Entities.Territory;
using UB.Web.Models.Territory;

namespace UB.Web.Services.Territory;

public interface ITerritoryService
{
    Task<IReadOnlyList<TerritoryEntity>> GetListAsync(string? searchText = null, CancellationToken cancellationToken = default);
    Task<TerritoryEntity?> GetByIdAsync(long territoryId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<TerritoryEmployeeOption>> GetManagerOptionsAsync(CancellationToken cancellationToken = default);
    Task<long> SaveAsync(TerritoryEntity territory, CancellationToken cancellationToken = default);
    Task DeleteAsync(long territoryId, CancellationToken cancellationToken = default);
}
