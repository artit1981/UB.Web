using LocationEntity = UB.Web.Data.Entities.Location;

namespace UB.Web.Services.LocationMaster;

public interface ILocationService
{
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