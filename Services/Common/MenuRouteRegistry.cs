namespace UB.Web.Services.Common;

public static class MenuRouteRegistry
{
    private static readonly IReadOnlyDictionary<string, string>
        Routes =
            new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase)
            {
                // ========================================
                // Master
                // ========================================

                // ตัวอย่างสำหรับหน้าจอที่จะสร้าง
                // ["<MenuName จาก Database>"] = "/master/company",

                // ========================================
                // Authentication / System
                // ========================================

                // เพิ่มเมื่อสร้างหน้าจอจริง
                // ["<MenuName>"] = "/system/users",
                // ["<MenuName>"] = "/system/privilege",
            };


    public static bool TryGetRoute(
        string? menuName,
        out string route)
    {
        route = string.Empty;

        if (string.IsNullOrWhiteSpace(menuName))
        {
            return false;
        }

        return Routes.TryGetValue(
            menuName.Trim(),
            out route!);
    }
}