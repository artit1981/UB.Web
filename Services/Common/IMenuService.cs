using UB.Web.Models.Common;

namespace UB.Web.Services.Common;

public interface IMenuService
{
    Task<IReadOnlyList<MenuItemModel>> GetUserMenusAsync(
        long privilegeId);
}