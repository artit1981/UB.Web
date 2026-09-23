using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using ActivityEntity = UB.Web.Data.Entities.Activity;
using AdminUserEntity = UB.Web.Data.Entities.AdminUser;
using MenuEntity = UB.Web.Data.Entities.Menu;
using UB.Web.Models.Activity;
using UB.Web.Services.Common;

namespace UB.Web.Services.Activity;

public sealed class ActivityService : IActivityService
{
    private const string PermissionRoute = "/admin/activity";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;
    private readonly AuthenticationStateProvider _authenticationStateProvider;

    public ActivityService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService,
        AuthenticationStateProvider authenticationStateProvider)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
        _authenticationStateProvider = authenticationStateProvider;
    }

    public async Task<IReadOnlyList<ActivityLogItem>> GetLogsAsync(
        DateTime fromDate,
        DateTime toDate,
        long userId,
        long menuId,
        CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();

        if (toDate < fromDate)
            throw new InvalidOperationException("วันสิ้นสุดต้องไม่น้อยกว่าวันเริ่มต้น");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        // Legacy filters ActivityDate between the selected dates. For a web date-only
        // picker, make the end date inclusive through the end of that day.
        var fromDateValue = fromDate.Date;
        var toExclusive = toDate.Date.AddDays(1);

        // Apply filters to Activity before projection to keep SQL translation simple.
        var baseQuery =
            from activity in db.Activities.AsNoTracking()
            join menu in db.Menus.AsNoTracking()
                on activity.MenuId equals menu.MenuId into menus
            from menu in menus.DefaultIfEmpty()
            join user in db.AdminUsers.AsNoTracking()
                on activity.UserId equals user.UserId into users
            from user in users.DefaultIfEmpty()
            where activity.ActivityDate >= fromDateValue && activity.ActivityDate < toExclusive
            select new { activity, menu, user };

        if (userId > 0)
            baseQuery = baseQuery.Where(x => x.activity.UserId == userId);
        if (menuId > 0)
            baseQuery = baseQuery.Where(x => x.activity.MenuId == menuId);

        return await baseQuery
            .OrderBy(x => x.activity.ActivityDate)
            .ThenBy(x => x.activity.Action)
            .ThenBy(x => x.menu!.MenuDisplay)
            .ThenBy(x => x.user!.UserName)
            .Select(x => new ActivityLogItem
            {
                ActivityDate = x.activity.ActivityDate,
                Action = x.activity.Action,
                MenuDisplay = x.menu == null ? null : x.menu.MenuDisplay,
                UserName = x.user == null ? null : x.user.UserName,
                ComputerName = x.activity.ComputerName,
                Remark = x.activity.Remark
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ActivityUserOption>> GetUserOptionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.AdminUsers.AsNoTracking()
            .Where(x => (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.UserName)
            .Select(x => new ActivityUserOption { UserId = x.UserId, UserName = x.UserName ?? string.Empty })
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ActivityMenuOption>> GetMenuOptionsAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        return await db.Menus.AsNoTracking()
            .OrderBy(x => x.MenuDisplay)
            .ThenBy(x => x.MenuId)
            .Select(x => new ActivityMenuOption { MenuId = x.MenuId, MenuDisplay = x.MenuDisplay ?? string.Empty })
            .ToListAsync(cancellationToken);
    }

    public async Task SaveAsync(
        string action,
        long menuId,
        long userId,
        string? computerName,
        string? remark,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(action))
            throw new InvalidOperationException("กรุณาระบุการใช้งาน");
        if (menuId <= 0)
            throw new InvalidOperationException("กรุณาระบุเมนู");
        if (userId <= 0)
            userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new InvalidOperationException("ไม่พบผู้ใช้งานปัจจุบัน");

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var activityDate = DateTime.Now;
            var machine = string.IsNullOrWhiteSpace(computerName) ? Environment.MachineName : computerName.Trim();
            await db.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO Activity (ActivityDate, MenuID, UserID, Action, ComputerName, Remark) VALUES ({activityDate}, {menuId}, {userId}, {action.Trim()}, {machine}, {remark?.Trim()})", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task EnsurePermissionAsync()
    {
        if (await _menuPermissionService.GetAsync(PermissionRoute) is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าการใช้งานระบบ");
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authenticationStateProvider.GetAuthenticationStateAsync();
        var principal = state.User;
        if (principal.Identity?.IsAuthenticated != true)
            return 0;
        var value = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? principal.FindFirst("UserId")?.Value;
        return long.TryParse(value, out var id) ? id : 0;
    }
}
