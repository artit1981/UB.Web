using UB.Web.Models.Activity;

namespace UB.Web.Services.Activity;

public interface IActivityService
{
    Task<IReadOnlyList<ActivityLogItem>> GetLogsAsync(
        DateTime fromDate,
        DateTime toDate,
        long userId,
        long menuId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ActivityUserOption>> GetUserOptionsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ActivityMenuOption>> GetMenuOptionsAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(
        string action,
        long menuId,
        long userId,
        string? computerName,
        string? remark,
        CancellationToken cancellationToken = default);
}
