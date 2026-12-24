using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Common;

namespace UB.Web.Services.Common;

public sealed class MenuService : IMenuService
{
    /// <summary>The program owner: manages the shared data and the members.</summary>
    // 95/96 sell history (+export; the order history report has the same data with a document-type filter), 119/120 shipping notifications (need the shipping records)
    // 3 Source, 7 IndustryType, 8 BusinessType, 23 ContactRole, 38 CompanyType: masters that only fed the customer fields removed from the screen
    // 36 price criterion (price tiers 1-6 are no longer used: standard price + the customer's agreed price)
    // 103 comparative quotation.  (111 online / 116 abbreviated tax invoice are not hidden: they stay reachable from the one tax invoice list, only their sidebar entries are hidden below)
    // 59 Asset (other expenses), 67 Claim, 68 ClaimOut, 101 ClaimResult, 102 ClaimReturn, 73 Borrow, 83 Expose, 118 ShippingRecord, 122 ShippingRec2
    public static readonly HashSet<long> HiddenMenuIds = new() { 59, 67, 68, 73, 83, 101, 102, 118, 122, 95, 96, 119, 120, 103, 3, 7, 8, 23, 38, 36 };

    public const long OwnerUserId = 1;
    public const string OwnerSystem = "ผู้ดูแลระบบ";

    /// <summary>Menus whose data has no TenantID (shared by every member): only the owner manages them.</summary>
    public static readonly HashSet<string> SharedDataTables = new(StringComparer.OrdinalIgnoreCase)
    {
        "Currency", "OpportunityStage", "VatType", "TaxType", "Bank", "Province"
    };

    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider _auth;

    public MenuService(IDbContextFactory<UBDbContext> dbFactory, Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider auth)
    {
        _dbFactory = dbFactory;
        _auth = auth;
    }

    private static MenuItemModel Virtual(long id, string name, string display, string system, string module) => new()
    {
        MenuId = id, System = system, Module = module, MenuName = name, MenuDisplay = display, IsVisible = true, IsEnable = true,
        CanAdd = true, CanEdit = true, CanDelete = true, CanPrint = true
    };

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

        var uidText = (await _auth.GetAuthenticationStateAsync()).User.FindFirst("UserId")?.Value;
        var isOwner = long.TryParse(uidText, out var uid) && uid == OwnerUserId;

        var list = rows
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

        list.RemoveAll(m => m.MenuId == 26);   // Contacts menu: companies and people share the customer screen now

        // Simplified Sellflow: modules that are rarely used are hidden (code and data stay; the page is also closed because permission comes from the menu list)
        list.RemoveAll(m => HiddenMenuIds.Contains(m.MenuId));
        foreach (var m in list.Where(m => m.MenuId == 111 || m.MenuId == 116)) m.IsVisible = false;   // one tax invoice list (menu 39) covers full / abbreviated / online

        // data without TenantID is not a member's to edit: it moves to the owner's tab and disappears for everybody else
        var shared = list.Where(m => !string.IsNullOrEmpty(m.TableName) && SharedDataTables.Contains(m.TableName!)).ToList();
        foreach (var m in shared)
        {
            if (isOwner) { m.System = OwnerSystem; m.Module = "ข้อมูลกลาง"; }
            else list.Remove(m);
        }

        if (isOwner)
        {
            list.Add(Virtual(-1, "OwnerMembers", "จัดการสมาชิก", OwnerSystem, "สมาชิก"));
            list.Add(Virtual(-2, "OwnerPayments", "อนุมัติการชำระเงิน", OwnerSystem, "สมาชิก"));
            list.Add(Virtual(-3, "OwnerPlans", "แพ็กเกจและราคา", OwnerSystem, "สมาชิก"));
        }
        else
        {
            list.Add(Virtual(-10, "MemberSubscription", "แพ็กเกจและการชำระเงิน", "Admin", "Admin"));
        }
        return list;
    }

    private static bool Has(int data, PrivilegeFlags permission)
        => (data & (int)permission) != 0;
}
