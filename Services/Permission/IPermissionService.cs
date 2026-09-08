using UB.Web.Models.Common;

namespace UB.Web.Services.Permission;

public interface IPermissionService
{
    Task<long?> GetPrivilegeDataAsync(
        long privilegeId,
        long menuId);

    Task<bool> HasPermissionAsync(
        long privilegeId,
        long menuId,
        PrivilegeFlags permission);

    bool HasPermission(
        long privilegeData,
        PrivilegeFlags permission);
}