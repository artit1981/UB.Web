using LocationEntity = UB.Web.Data.Entities.Location;

namespace UB.Web.Services.LocationMaster;

public interface ILocationService
{
    Task<(IReadOnlyList<LocationEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LocationEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<LocationEntity?> GetByIdAsync(
        long locationId,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        LocationEntity location,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        long locationId,
        CancellationToken cancellationToken = default);
}