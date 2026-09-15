using UB.Web.Models.Master;

namespace UB.Web.Services.Master;

public interface IBasicMasterService
{
    Task<IReadOnlyList<BasicMasterItem>> GetListAsync(
        string masterKey,
        bool onlyActive = false,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<BasicMasterItem> Items, int TotalCount)> GetPageAsync(
        string masterKey,
        string? searchText,
        int page,
        int pageSize,
        bool onlyActive = false,
        CancellationToken cancellationToken = default);

    Task<BasicMasterItem?> GetByIdAsync(
        string masterKey,
        long id,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsCodeThaiAsync(
        string masterKey,
        string codeThai,
        long excludeId = 0,
        CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        string masterKey,
        BasicMasterItem item,
        bool isNew,
        long userId,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(
        string masterKey,
        long id,
        long userId,
        CancellationToken cancellationToken = default);
}
