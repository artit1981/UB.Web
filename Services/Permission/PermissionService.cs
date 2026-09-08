using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;

namespace UB.Web.Services.Permission;

public sealed class PermissionService
    : IPermissionService
{
    private readonly IDbContextFactory<UBDbContext>
        _dbFactory;

    public PermissionService(
        IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<long?> GetPrivilegeDataAsync(
        long privilegeId,
        long menuId)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync();

        return await db.Privileges
            .AsNoTracking()
            .Where(x =>
                x.PrivilegeId == privilegeId &&
                x.MenuId == menuId &&
                (x.IsDelete ?? 0) == 0 &&
                (x.IsInActive ?? 0) == 0)
            .Select(x => (long?)x.PrivilegeData)
            .FirstOrDefaultAsync();
    }

    public async Task<bool> HasPermissionAsync(
        long privilegeId,
        long menuId,
        PrivilegeFlags permission)
    {
        var privilegeData =
            await GetPrivilegeDataAsync(
                privilegeId,
                menuId);

        if (!privilegeData.HasValue)
        {
            return false;
        }

        return HasPermission(
            privilegeData.Value,
            permission);
    }

    public bool HasPermission(
        long privilegeData,
        PrivilegeFlags permission)
    {
        return
            (privilegeData &
             (long)permission) != 0;
    }
}