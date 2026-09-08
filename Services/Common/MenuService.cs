using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;

namespace UB.Web.Services.Common;

public sealed class MenuService : IMenuService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;

    public MenuService(
        IDbContextFactory<UBDbContext> dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<IReadOnlyList<MenuItemModel>> GetUserMenusAsync(
        long privilegeId)
    {
        await using var db =
            await _dbFactory.CreateDbContextAsync();

        var rows = await (
            from menu in db.Menus.AsNoTracking()

            join privilege in db.Privileges.AsNoTracking()
                on menu.MenuId equals privilege.MenuId

            where
                privilege.PrivilegeId == privilegeId &&
                (privilege.IsDelete ?? 0) == 0 &&
                (privilege.IsInActive ?? 0) == 0

            orderby
                menu.System,
                menu.Module,
                menu.MenuName,
                menu.MenuDisplay

            select new
            {
                Menu = menu,
                PrivilegeData =
                    (long)privilege.PrivilegeData
            })
            .ToListAsync();

        return rows
            .Where(x =>
                x.Menu.IsVisible == true &&
                Has(
                    x.PrivilegeData,
                    PrivilegeFlags.Visible))
            .Select(x => new MenuItemModel
            {
                MenuId = x.Menu.MenuId,

                ShowMode = x.Menu.ShowMode,

                System = x.Menu.System,

                Module = x.Menu.Module,

                MenuName = x.Menu.MenuName,

                MenuDisplay = x.Menu.MenuDisplay,

                TableName = x.Menu.TableName,

                IsVisible = true,

                IsEnable =
                    x.Menu.IsEnable == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Enable),

                CanAdd =
                    x.Menu.IsAdd == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Add),

                CanEdit =
                    x.Menu.IsEdit == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Edit),

                CanDelete =
                    x.Menu.IsDelete == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Delete),

                CanPrint =
                    x.Menu.IsPrint == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Print),

                CanImport =
                    x.Menu.IsImport == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Import),

                CanQuick =
                    x.Menu.IsCreateQuick == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Quick),

                CanCopy =
                    x.Menu.IsCopy == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Copy),

                CanAssign =
                    x.Menu.IsAssign == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Assign),

                CanConvert =
                    x.Menu.IsConvert == true &&
                    Has(
                        x.PrivilegeData,
                        PrivilegeFlags.Convert)
            })
            .ToList();
    }

    private static bool Has(
        long data,
        PrivilegeFlags permission)
    {
        return (data & (long)permission) != 0;
    }
}