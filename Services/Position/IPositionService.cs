using PositionEntity = UB.Web.Data.Entities.Position;
using UB.Web.Models.Position;

namespace UB.Web.Services.Position;

public interface IPositionService
{
    Task<(IReadOnlyList<PositionEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PositionEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<PositionEntity?> GetByIdAsync(
        long positionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PositionDepartmentOption>> GetDepartmentOptionsAsync(
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        PositionEntity position,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long positionId,
        CancellationToken cancellationToken = default);
}
