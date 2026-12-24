using System.Text;
using System.Text.RegularExpressions;

namespace UB.Web.Services.Tenancy;

/// <summary>Raised when a command touches a table / view / procedure that is not tenant-aware yet (fail-closed for members other than tenant 1).</summary>
public sealed class TenantIsolationException : InvalidOperationException
{
    public TenantIsolationException(string message) : base(message) { }
}

/// <summary>
/// One-database multi-tenant isolation done at the SQL layer, so every EF query and raw SQL of the legacy code is scoped without editing each one:
///  * every read of a tenant table (FROM / JOIN) becomes (SELECT * FROM T WHERE TenantID = n) — see Database/Subscription_Phase3.sql;
///  * every command starts with SET CONTEXT_INFO = tenant, and the TenantID column default (dbo.fnTenantID()) reads it, so inserts are stamped automatically
///    (the legacy VB program never sets it, so its rows are tenant 1);
///  * "SELECT MAX(id)" without a filter stays global, because the legacy primary keys are global MAX+1 numbers;
///  * tables / views / procedures that are not listed here are refused for members other than tenant 1.
/// Tenant 0 (login, sign-up) = no scoping.
/// </summary>
public static class TenantSql
{
    /// <summary>Set from configuration (Subscription:IsolationEnabled) once Subscription_Phase3.sql has been run.</summary>
    public static bool Enabled { get; set; }

    /// <summary>Shared reference tables: the same rows for every member (not scoped).</summary>
    private static readonly HashSet<string> Shared = new(StringComparer.OrdinalIgnoreCase)
    {
        "Menu", "Province", "Currency", "Bank", "VatType", "TaxType", "OpportunityStage", "UserMenuPreference",
        "Tenant", "TenantUser", "TenantCompany", "TenantSubscription", "SubscriptionPlan", "PaymentRequest"
    };

    /// <summary>Tables that carry a TenantID column (Database/Subscription_Phase3.sql adds it).</summary>
    public static readonly string[] ScopedTables =
    [
        "Activity", "Address", "Admin_User", "ApproveTX", "ApproveUser", "ApproveUserDtl", "AttachFile", "BankAccount", "BankAccountRecord",
        "BusinessType", "CashItem", "CashRecord", "Cheque", "Commission", "CommissionDtl", "Company", "CompanyType", "CreditBalance", "CreditGroup",
        "CreditRole", "CreditRule", "CriterionPrice", "Customer", "CustomerGroup", "CustomerZone", "Department", "EmpGroup", "Employee", "History",
        "ImportLog", "IndustryType", "InformPrice", "InformPriceBuy", "Note", "NotifiData", "NotifiLog", "Orders", "OrdersDetail", "OrdersRef",
        "Position", "Prefix", "Privilege", "Product", "Product_CostAVG", "Product_Location", "Product_LocationDTL", "Product_LocationS",
        "Product_Stock", "Product_Stock_Log", "Product_Stock_Process", "Product_UOM", "Product_Unit", "ProductBrand", "ProductCategory",
        "ProductDimension", "ProductGroup", "ProductList", "ProductType", "RunningFormat", "RunningFormatSN", "SerialNumber", "ShippingRec2",
        "Source", "TaxOrder", "Territory", "ProductGuarantee", "Campaign", "CustomerList",
        "ShipingMethod", "ShipingBy", "ShipingRule", "BillMethod", "QuotationRemark"
    ];

    /// <summary>Views and stored procedures rewritten to filter by dbo.fnTenantID() themselves (Database/Subscription_Phase3b_ViewsProcs.sql).</summary>
    private static readonly HashSet<string> TenantAware = new(StringComparer.OrdinalIgnoreCase)
    {
        "vChequeBalance", "vInformPricePro", "vOrderTotal", "vOrderTotalWithCost1",
        "spBankBalance", "spCheckStock", "spCommission", "spCommissionGroup", "spOverdueTX", "spSellGrowth", "spSellTargetMonthly",
        "spTotalSellByBrand", "spTotalSellByCatalog", "spTotalSellByCusGroup", "spTotalSellByProduct", "spTotalSellByYear",
        "spTotalSellProfitByYear", "spTotalTeamSell"
    };

    private static readonly HashSet<string> Scoped = new(ScopedTables, StringComparer.OrdinalIgnoreCase);

    /// <summary>Shared master data (no TenantID): written by the program owner (tenant 1) only.</summary>
    private static readonly HashSet<string> SharedMasters = new(StringComparer.OrdinalIgnoreCase)
    {
        "Bank", "Currency", "VatType", "TaxType", "Province", "OpportunityStage", "Menu"
    };

    private static readonly HashSet<string> NotAlias = new(StringComparer.OrdinalIgnoreCase)
    {
        "WHERE", "INNER", "LEFT", "RIGHT", "FULL", "CROSS", "OUTER", "JOIN", "ON", "GROUP", "ORDER", "HAVING", "UNION", "WITH", "SET", "VALUES",
        "OPTION", "FOR", "SELECT", "AND", "OR", "USING", "WHEN", "THEN", "ELSE", "END", "EXCEPT", "INTERSECT", "OUTPUT", "APPLY", "PIVOT", "UNPIVOT",
        "TABLESAMPLE", "OFFSET", "AS", "NOT", "IN", "IS", "LIKE", "BETWEEN"
    };

    private static readonly Regex Literal = new(@"'(?:[^']|'')*'", RegexOptions.Compiled);
    private static readonly Regex Cte = new(@"(?:\bWITH|,)\s*(\w+)\s+AS\s*\(", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex Ref = new(
        @"\b(?<kw>FROM|JOIN|INTO|UPDATE|EXEC(?:UTE)?)\s+(?<name>(?:\[?\w+\]?\.)?\[?[#@]?\w+\]?)(?<fn>\s*\()?",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex AliasAt = new(@"\G\s+(?:AS\s+)?(?<alias>\[?\w+\]?)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex CommaAt = new(@"\G\s*,\s*(?<name>(?:\[?\w+\]?\.)?\[?\w+\]?)(?!\s*\()", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex HintAt = new(@"\G\s+WITH\s*\([^)]*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex UpdateFrom = new(@"\bUPDATE\s+\S+\s+SET\b[\s\S]*\bFROM\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex HasFilter = new(@"\b(WHERE|JOIN|GROUP\s+BY|UNION)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex HasMax = new(@"\bMAX\s*\(\s*(?:\[?\w+\]?\.)?\[?\w*ID\]?\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static string Bare(string name)
    {
        var parts = name.Split('.');
        return parts[^1].Trim('[', ']');
    }

    private static bool OtherSchema(string name)
    {
        var parts = name.Split('.');
        return parts.Length > 1 && !parts[^2].Trim('[', ']').Equals("dbo", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns the command text to run for the member <paramref name="tenantId"/> (0 = unscoped).</summary>
    public static string Prepare(string sql, int tenantId)
    {
        if (!Enabled || tenantId <= 0 || string.IsNullOrWhiteSpace(sql)) return sql;
        var prefix = "SET CONTEXT_INFO 0x" + tenantId.ToString("X8") + "; ";

        var masked = Literal.Replace(sql, m => new string('_', m.Length));

        // global id generators: SELECT MAX(id)+1 FROM T  (no filter at all)
        if (HasMax.IsMatch(masked) && !HasFilter.IsMatch(masked)) return prefix + sql;
        if (UpdateFrom.IsMatch(masked)) return prefix + sql;

        var ctes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match c in Cte.Matches(masked)) ctes.Add(c.Groups[1].Value);

        var sb = new StringBuilder(prefix.Length + sql.Length + 64);
        sb.Append(prefix);
        var pos = 0;
        foreach (Match m in Ref.Matches(masked))
        {
            if (m.Index < pos) continue;
            var kw = m.Groups["kw"].Value.ToUpperInvariant();
            var name = m.Groups["name"].Value;
            var bare = Bare(name);
            if (bare.StartsWith('#') || bare.StartsWith('@') || ctes.Contains(bare) || OtherSchema(name)) continue;

            if (kw.StartsWith("EXEC"))
            {
                if (bare.StartsWith("sp_", StringComparison.OrdinalIgnoreCase) || TenantAware.Contains(bare)) continue;      // system / tenant-aware procedures
                if (tenantId != 1) throw new TenantIsolationException($"ฟังก์ชันนี้ ({bare}) ยังไม่รองรับสมาชิกใหม่");
                continue;
            }
            if (m.Groups["fn"].Success && (kw == "FROM" || kw == "JOIN")) continue;                                                // function call, not a table

            if (tenantId != 1 && SharedMasters.Contains(bare) && (kw == "INTO" || kw == "UPDATE" ||
                (kw == "FROM" && masked[..m.Index].TrimEnd().EndsWith("DELETE", StringComparison.OrdinalIgnoreCase))))
                throw new TenantIsolationException($"ข้อมูลกลาง ({bare}) แก้ไขได้เฉพาะผู้ดูแลระบบ");
            if (Shared.Contains(bare) || TenantAware.Contains(bare)) continue;
            if (!Scoped.Contains(bare))
            {
                if (tenantId != 1) throw new TenantIsolationException($"ตาราง/มุมมอง {bare} ยังไม่รองรับการแยกข้อมูลสมาชิก");
                continue;
            }

            if (kw != "FROM" && kw != "JOIN") continue;                                          // INTO / UPDATE targets: id based, stamped by default
            var before = masked[..m.Index].TrimEnd();
            if (kw == "FROM" && before.EndsWith("DELETE", StringComparison.OrdinalIgnoreCase)) continue;

            // FROM a x, b y  : the table list may continue after commas
            var itemKw = m.Groups["kw"];
            var itemName = name;
            var itemBare = bare;
            var itemStart = m.Index + m.Length;
            sb.Append(sql, pos, itemKw.Index + itemKw.Length - pos);
            while (true)
            {
                var end = itemStart;
                string? alias = null;
                var am = AliasAt.Match(masked, end);
                if (am.Success && !NotAlias.Contains(am.Groups["alias"].Value.Trim('[', ']')))
                {
                    alias = am.Groups["alias"].Value;
                    end = am.Index + am.Length;
                }
                var hint = "";
                var hm = HintAt.Match(masked, end);
                if (hm.Success)
                {
                    hint = sql.Substring(hm.Index, hm.Length);
                    end = hm.Index + hm.Length;
                }
                sb.Append(" (SELECT * FROM ").Append(itemName).Append(hint).Append(" WHERE [TenantID] = ").Append(tenantId).Append(") AS ").Append(alias ?? itemBare);
                pos = end;

                var cm = CommaAt.Match(masked, end);
                if (!cm.Success) break;
                var nextName = cm.Groups["name"].Value;
                var nextBare = Bare(nextName);
                if (OtherSchema(nextName) || ctes.Contains(nextBare) || Shared.Contains(nextBare) || TenantAware.Contains(nextBare)) break;
                if (!Scoped.Contains(nextBare))
                {
                    if (tenantId != 1) throw new TenantIsolationException($"ตาราง/มุมมอง {nextBare} ยังไม่รองรับการแยกข้อมูลสมาชิก");
                    break;
                }
                sb.Append(sql, end, cm.Groups["name"].Index - end);
                pos = cm.Index + cm.Length;
                itemName = nextName; itemBare = nextBare; itemStart = pos;
            }
        }
        sb.Append(sql, pos, sql.Length - pos);
        return sb.ToString();
    }
}
