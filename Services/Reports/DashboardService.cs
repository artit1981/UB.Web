using UB.Web.Services.Tenancy;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class DashboardData
{
    public List<(string Name, decimal Amount)> ByCategory { get; } = [];
    public List<(string Year, decimal Sale, decimal Cost, decimal Profit)> ByYear { get; } = [];
    public List<(string Bank, decimal Amount)> Banks { get; } = [];
    public List<string> BrandColumns { get; } = [];
    public List<List<string>> BrandRows { get; } = [];
    public decimal TotalSell { get; set; }
    public decimal TotalCogs { get; set; }
    public decimal TotalProfit { get; set; }
    public decimal TotalCash { get; set; }
    public decimal? OverduePay { get; set; }
}

public interface IDashboardService
{
    Task<DashboardData> GetAsync(DateTime from, DateTime to, CancellationToken ct = default);
}

/// <summary>
/// Dashboard (legacy frmDashboard): sale by category, sale / COGS / profit by year, bank balance, sale by brand and the overdue share.
/// Everything comes from the same stored procedures as the legacy form (spTotalSellByCatalog, spTotalSellByYear, spBankBalance,
/// spTotalSellByBrand, spOverdueTX); their source is not available, so columns are read by name. Amounts are shown as returned (the procedures already scale them).
/// </summary>
public sealed class DashboardService : IDashboardService
{
    private const string Route = "/dashboard";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public DashboardService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    public async Task<DashboardData> GetAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var d = new DashboardData();

        foreach (var r in await RunAsync("spTotalSellByCatalog", from, to, ct)) d.ByCategory.Add((Str(r, "ProductCategory"), Dec(r, "TotalAmount")));
        foreach (var r in await RunAsync("spTotalSellByYear", from, to, ct))
        {
            var row = (Str(r, "OrderYear"), Dec(r, "TotalAmount"), Dec(r, "Cost"), Dec(r, "Profit"));
            d.ByYear.Add(row);
            d.TotalSell += row.Item2; d.TotalCogs += row.Item3; d.TotalProfit += row.Item4;
        }
        foreach (var r in await RunAsync("spBankBalance", from, to, ct)) { var a = Dec(r, "AccountAmount"); d.Banks.Add((Str(r, "BankCode"), a)); d.TotalCash += a; }

        var brand = await RunAsync("spTotalSellByBrand", from, to, ct);
        if (brand.Count > 0)
        {
            d.BrandColumns.AddRange(brand[0].Keys);
            foreach (var r in brand) d.BrandRows.Add(d.BrandColumns.Select(c => r[c] switch { null => "", decimal m => m.ToString("N2"), double f => f.ToString("N2"), DateTime t => t.ToString("dd/MM/yyyy"), var o => Convert.ToString(o) ?? "" }).ToList());
        }

        var overdue = await RunAsync("spOverdueTX", from, to, ct);
        if (overdue.Count > 0) d.OverduePay = overdue.Sum(r => Dec(r, "PayTotal")) / 1000000;   // legacy: PayTotal summed, shown in millions
        return d;
    }

    private async Task<List<Dictionary<string, object?>>> RunAsync(string proc, DateTime from, DateTime to, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var conn = db.Database.GetDbConnection();
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SET ARITHABORT OFF; EXEC [dbo].[" + proc + "] @FromDate = @f, @ToDate = @t WITH RECOMPILE";
        cmd.TenantScope(db);
        Add(cmd, "@f", from.Date); Add(cmd, "@t", to.Date);
        cmd.CommandTimeout = 180;
        var list = new List<Dictionary<string, object?>>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var row = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < r.FieldCount; i++) row[r.GetName(i)] = r.IsDBNull(i) ? null : r.GetValue(i);
            list.Add(row);
        }
        return list;
    }

    private static void Add(DbCommand cmd, string name, object value) { var p = cmd.CreateParameter(); p.ParameterName = name; p.Value = value; cmd.Parameters.Add(p); }
    private static string Str(Dictionary<string, object?> r, string n) => r.TryGetValue(n, out var v) && v is not null ? Convert.ToString(v) ?? "" : "";
    private static decimal Dec(Dictionary<string, object?> r, string n) => r.TryGetValue(n, out var v) && v is not null ? Convert.ToDecimal(v) : 0;
}
