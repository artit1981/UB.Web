using UB.Web.Models.Privilege;

namespace UB.Web.Services.Privilege;

public interface IPrivilegeService
{
    Task<(IReadOnlyList<PrivilegeListItem> Items, int TotalCount)> GetPageAsync(
        string? searchText, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<(PrivilegeListItem? Item, IReadOnlyList<PrivilegeMenuRow> Menus)> GetByIdAsync(
        long privilegeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PrivilegeMenuRow>> GetMenuRowsAsync(
        long privilegeId, CancellationToken cancellationToken = default);

    Task<long> SaveAsync(
        PrivilegeListItem privilege, IReadOnlyList<PrivilegeMenuRow> menus,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(long privilegeId, CancellationToken cancellationToken = default);
}
