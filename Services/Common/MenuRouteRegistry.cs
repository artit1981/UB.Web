namespace UB.Web.Services.Common;

public static class MenuRouteRegistry
{
    private static readonly IReadOnlyDictionary<string, string> Routes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // ========================================
            // Main / Dashboard
            // ========================================
            ["Dashboard"] = "/main",
            ["Main"] = "/main",

            // ========================================
            // Master
            // ========================================
            ["Company"] = "/company",
            ["บริษัท"] = "/company",

            // ========================================
            // เพิ่ม Route ของ Master/Transaction
            // เมื่อสร้างหน้าจอจริง
            // ========================================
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

        return Routes.TryGetValue(menuName.Trim(), out route!);
    }
}
