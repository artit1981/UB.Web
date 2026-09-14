using UB.Web.Data.Entities;
using UnitEntity = UB.Web.Data.Entities.Unit;

namespace UB.Web.Services.Unit;

public interface IUnitService
{
    Task<(IReadOnlyList<UnitEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UnitEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<UnitEntity?> GetByIdAsync(
        long unitId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        UnitEntity unit,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long unitId,
        CancellationToken cancellationToken = default);
}
