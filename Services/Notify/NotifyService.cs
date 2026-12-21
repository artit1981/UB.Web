using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Notify;

public sealed class NotifyItem
{
    public int NotifyLevel { get; set; }
    public string? System { get; set; }
    public string? MenuDisplay { get; set; }
    public DateTime? ValueDate { get; set; }
    public string? RefTable { get; set; }
    public long RefId { get; set; }
    public string? Remark { get; set; }
    public bool Close { get; set; }
}

public interface INotifyService
{
    Task<IReadOnlyList<NotifyItem>> GetMineAsync(CancellationToken ct = default);
    Task<int> CloseAsync(IEnumerable<NotifyItem> items, CancellationToken ct = default);
}

/// <summary>
/// ข้อความแจ้งเตือน (legacy frmNotify / clsNotifi): open messages of the current user from NotifiData.
/// Closing a message sets IsClose = 1 for (UserID, RefTable, RefID). Messages are created by other legacy modules (approvals); the web only reads and closes them.
/// </summary>
public sealed class NotifyService : INotifyService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public NotifyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task<long> UserIdAsync()
    {
        if (await _permission.GetAsync("/notify") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }

    public async Task<IReadOnlyList<NotifyItem>> GetMineAsync(CancellationToken ct = default)
    {
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<NotifyItem>(
            "SELECT CAST(ISNULL(NotifyLevel, 0) AS int) AS NotifyLevel, [System] AS [System], MenuDisplay, ValueDate, RefTable, CAST(ISNULL(RefID, 0) AS bigint) AS RefId, Remark, CAST(0 AS bit) AS [Close] " +
            "FROM NotifiData WHERE IsClose = 0 AND UserID = {0} ORDER BY ValueDate DESC", uid).ToListAsync(ct);
    }

    public async Task<int> CloseAsync(IEnumerable<NotifyItem> items, CancellationToken ct = default)
    {
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var n = 0;
        foreach (var i in items.Where(x => x.Close))
            n += await db.Database.ExecuteSqlRawAsync("UPDATE NotifiData SET IsClose = 1 WHERE UserID = {0} AND RefTable = {1} AND RefID = {2} AND IsClose = 0",
                new object[] { uid, i.RefTable ?? "", i.RefId }, ct);
        return n;
    }
}
