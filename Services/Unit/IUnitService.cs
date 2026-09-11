using UB.Web.Data.Entities;
using UnitEntity = UB.Web.Data.Entities.Unit;

namespace UB.Web.Services.Unit;

public interface IUnitService
{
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
