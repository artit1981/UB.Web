using UB.Web.Services.Tenancy;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class DashboardCommissionData
{
    public decimal PersonalCommissionK { get; set; }
    public decimal TeamCommissionK { get; set; }
    public decimal TotalSellK { get; set; }
    public decimal TargetK { get; set; }
    public decimal SaleLastYearK { get; set; }
    public decimal TeamSellK { get; set; }
    public List<(DateTime Month, decimal Sale, decimal Target)> Monthly { get; } = [];
    public List<(DateTime Month, decimal Growth)> Growth { get; } = [];
    public List<(string Name, decimal Amount)> TopProducts { get; } = [];
    public List<(string Name, decimal Amount)> TopChannels { get; } = [];
    public List<string> OverdueColumns { get; } = [];
    public List<List<string>> OverdueRows { get; } = [];
    public decimal? Achieve => TotalSellK > 0 && TargetK > 0 ? Math.Round(TotalSellK / TargetK * 100, 2) : null;
    public decimal? TeamPercent => TotalSellK > 0 && TeamSellK > 0 ? TotalSellK / TeamSellK * 100 : null;
}

public interface IDashboardCommissionService
{
    Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetTeamOptionsAsync(CancellationToken ct = default);
    Task<DashboardCommissionData> GetAsync(int year, IEnumerable<int> months, IEnumerable<long> empIds, long territoryId, CancellationToken ct = default);
}

/// <summary>
/// Dashboard Commission (legacy frmDashboardComm): sales vs target, commission (personal / team), growth, top 5 by product and channel, overdue list.
/// Same stored procedures as the legacy form (spCommission, spCommissionGroup, spSellTargetMonthly, spSellGrowth, spTotalSellByProduct, spTotalSellByCusGroup,
/// spOverdueTX, spTotalTeamSell); their source is not available, so columns are read by name. Non-admin users (privilege &gt; 1) can only pick themselves.
/// </summary>
public sealed class DashboardCommissionService : IDashboardCommissionService
{
    private const string Route = "/dashboard-commission";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider _auth;

    public DashboardCommissionService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, Microsoft.AspNetCore.Components.Authorization.AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class UserRow { public long Priv { get; set; } public long Emp { get; set; } }
    private sealed class Row : Dictionary<string, object?> { public Row() : base(StringComparer.OrdinalIgnoreCase) { } }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private async Task<UserRow?> MeAsync(UBDbContext db, CancellationToken ct)
    {
        var st = await _auth.GetAuthenticationStateAsync();
        long.TryParse(st.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? st.User.FindFirst("UserId")?.Value, out var uid);
        return (await db.Database.SqlQueryRaw<UserRow>("SELECT CAST(ISNULL(PrivilegeID, 0) AS bigint) AS Priv, CAST(ISNULL(EmpID, 0) AS bigint) AS Emp FROM Admin_User WHERE UserID = {0}", uid).ToListAsync(ct)).FirstOrDefault();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var me = await MeAsync(db, ct);
        var own = me is not null && me.Priv > 1 ? " AND EmpID = " + me.Emp : "";   // legacy: gPrivilegeID > 1 sees only themselves
        var rows = await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(EmpID AS bigint) AS Id, Title + Firstname + ' ' + LastName AS Text FROM Employee WHERE IsDelete = 0 AND IsInActive = 0" + own + " ORDER BY Firstname").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetTeamOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(TerritoryID AS bigint) AS Id, NameThai AS Text FROM Territory WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY NameThai").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<DashboardCommissionData> GetAsync(int year, IEnumerable<int> months, IEnumerable<long> empIds, long territoryId, CancellationToken ct = default)
    {
        await RequireAsync();
        var ms = months.Where(m => m is >= 1 and <= 12).OrderBy(m => m).ToList();
        var emps = empIds.Distinct().ToList();
        var d = new DashboardCommissionData();
        if (ms.Count == 0 || emps.Count == 0) return d;
        var y = year > 2500 ? year - 543 : year;
        var from = new DateTime(y, ms[0], 1);
        var to = new DateTime(y, ms[^1], DateTime.DaysInMonth(y, ms[^1]));
        var empList = string.Join(",", emps);
        var empSet = emps.ToHashSet();

        // commission: personal rows for the chosen employees, team = first row of the chosen team
        var comm = await RunAsync("spCommission", from, to, null, ct);
        d.PersonalCommissionK = comm.Where(r => Dec(r, "Commisstion") > 0 && empSet.Contains((long)Dec(r, "EmpID"))).Sum(r => Dec(r, "Commisstion")) / 1000;
        var grp = await RunAsync("spCommissionGroup", from, to, null, ct);
        d.TeamCommissionK = (grp.FirstOrDefault(r => Dec(r, "Commisstion") > 0 && (long)Dec(r, "TerritoryID") == territoryId) is { } g ? Dec(g, "Commisstion") : 0) / 1000;

        foreach (var r in await RunAsync("spSellTargetMonthly", from, to, empList, ct))
        {
            var m = new DateTime((int)Dec(r, "OrderYear"), (int)Dec(r, "Ordermonth"), 1);
            var sale = Dec(r, "TotalAmount"); var target = Dec(r, "TargetPerMonth");
            d.Monthly.Add((m, sale, target)); d.TotalSellK += sale; d.TargetK += target;
        }
        foreach (var r in await RunAsync("spSellGrowth", from, to, empList, ct)) d.Growth.Add((new DateTime((int)Dec(r, "OrderYear"), (int)Dec(r, "Ordermonth"), 1), Dec(r, "GrowthRate")));
        foreach (var r in await RunAsync("spTotalSellByProduct", from, to, empList, ct)) d.TopProducts.Add((Str(r, "ProductName"), Dec(r, "TotalAmount")));
        foreach (var r in await RunAsync("spTotalSellByCusGroup", from, to, empList, ct)) d.TopChannels.Add((Str(r, "CustomerGroup"), Dec(r, "TotalAmount")));

        var over = (await RunAsync("spOverdueTX", from, to, null, ct)).Where(r => empSet.Contains((long)Dec(r, "EmpID")) && Dec(r, "OverDays") > 0).ToList();
        if (over.Count > 0)
        {
            d.OverdueColumns.AddRange(over[0].Keys);
            foreach (var r in over) d.OverdueRows.Add(d.OverdueColumns.Select(c => r[c] switch { null => "", decimal m => m.ToString("N2"), double f => f.ToString("N2"), DateTime t => t.ToString("dd/MM/yyyy"), var o => Convert.ToString(o) ?? "" }).ToList());
        }

        // legacy: the whole previous year (Jan 1 .. Dec 31 of year-1)
        d.SaleLastYearK = (await RunAsync("spSellTargetMonthly", new DateTime(from.Year - 1, 1, 1), new DateTime(to.Year - 1, 12, 31), empList, ct)).Sum(r => Dec(r, "TotalAmount"));
        d.TeamSellK = (await RunAsync("spTotalTeamSell", from, to, null, ct)).Where(r => (long)Dec(r, "TerritoryID") == territoryId).Sum(r => Dec(r, "TotalAmount"));
        return d;
    }

    private async Task<List<Row>> RunAsync(string proc, DateTime from, DateTime to, string? empList, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var conn = db.Database.GetDbConnection();
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SET ARITHABORT OFF; EXEC [dbo].[" + proc + "] @FromDate = @f, @ToDate = @t" + (empList is null ? "" : ", @EmpID = @e") + " WITH RECOMPILE";
        cmd.TenantScope(db);
        Add(cmd, "@f", from.Date); Add(cmd, "@t", to.Date);
        if (empList is not null) Add(cmd, "@e", empList);
        cmd.CommandTimeout = 180;
        var list = new List<Row>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var row = new Row();
            for (var i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            list.Add(row);
        }
        return list;
    }

    private static void Add(DbCommand cmd, string name, object value) { var p = cmd.CreateParameter(); p.ParameterName = name; p.Value = value; cmd.Parameters.Add(p); }
    private static string Str(Row r, string n) => r.TryGetValue(n, out var v) && v is not null ? Convert.ToString(v) ?? "" : "";
    private static decimal Dec(Row r, string n) => r.TryGetValue(n, out var v) && v is not null ? Convert.ToDecimal(v) : 0;
}
