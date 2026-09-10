using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;

namespace UB.Web.Services.Common;

public sealed class MenuService : IMenuService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    public MenuService(IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<MenuItemModel>> GetUserMenusAsync(long privilegeId)
    {
        if (privilegeId <= 0)
            return Array.Empty<MenuItemModel>();

        await using var db = await _dbFactory.CreateDbContextAsync();

        var rows = await (
            from menu in db.Menus.AsNoTracking()
            join privilege in db.Privileges.AsNoTracking()
                on menu.MenuId equals privilege.MenuId
            where privilege.PrivilegeId == privilegeId
                && (privilege.IsDelete ?? 0) == 0
                && (privilege.IsInActive ?? 0) == 0
            orderby menu.System, menu.Module, menu.MenuName, menu.MenuDisplay
            select new
            {
                menu.MenuId,
                menu.ShowMode,
                menu.System,
                menu.Module,
                menu.MenuName,
                menu.MenuDisplay,
                menu.TableName,
                menu.IsVisible,
                menu.IsEnable,
                menu.IsAdd,
                menu.IsEdit,
                menu.IsDelete,
                menu.IsPrint,
                menu.IsImport,
                menu.IsCreateQuick,
                menu.IsCopy,
                menu.IsAssign,
                menu.IsConvert,
                privilege.PrivilegeData
            }).ToListAsync();

        return rows
            .Where(x => x.IsVisible == true && Has(x.PrivilegeData, PrivilegeFlags.Visible))
            .Select(x => new MenuItemModel
            {
                MenuId = x.MenuId,
                ShowMode = x.ShowMode,
                System = x.System,
                Module = x.Module,
                MenuName = x.MenuName,
                MenuDisplay = x.MenuDisplay,
                TableName = x.TableName,
                IsVisible = true,
                IsEnable = x.IsEnable == true && Has(x.PrivilegeData, PrivilegeFlags.Enable),
                CanAdd = x.IsAdd == true && Has(x.PrivilegeData, PrivilegeFlags.Add),
                CanEdit = x.IsEdit == true && Has(x.PrivilegeData, PrivilegeFlags.Edit),
                CanDelete = x.IsDelete == true && Has(x.PrivilegeData, PrivilegeFlags.Delete),
                CanPrint = x.IsPrint == true && Has(x.PrivilegeData, PrivilegeFlags.Print),
                CanImport = x.IsImport == true && Has(x.PrivilegeData, PrivilegeFlags.Import),
                CanQuick = x.IsCreateQuick == true && Has(x.PrivilegeData, PrivilegeFlags.Quick),
                CanCopy = x.IsCopy == true && Has(x.PrivilegeData, PrivilegeFlags.Copy),
                CanAssign = x.IsAssign == true && Has(x.PrivilegeData, PrivilegeFlags.Assign),
                CanConvert = x.IsConvert == true && Has(x.PrivilegeData, PrivilegeFlags.Convert)
            }).ToList();
    }

    private static bool Has(int data, PrivilegeFlags permission)
        => (data & (int)permission) != 0;
}
