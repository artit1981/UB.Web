using RunningFormatEntity = UB.Web.Data.Entities.RunningFormat;

namespace UB.Web.Services.RunningFormat;

public interface IRunningFormatService
{
    Task<IReadOnlyList<RunningFormatEntity>> GetListAsync(
        string? searchText = null,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<RunningFormatEntity> Items, int TotalCount)> GetPageAsync(
        string? searchText,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<RunningFormatEntity?> GetByMenuIdAsync(
        long menuId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UB.Web.Data.Entities.LocationDetail>> GetLocationDetailsAsync(
        long? locationId,
        CancellationToken cancellationToken = default);

    Task<string> PreviewCodeAsync(
        RunningFormatEntity format,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        RunningFormatEntity format,
        CancellationToken cancellationToken = default);
}
