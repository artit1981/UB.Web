using UB.Web.Services.Tenancy;
using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class OverdueRow
{
    public string MenuDisplay { get; set; } = "";
    public string OrderCode { get; set; } = "";
    public decimal PayTotal { get; set; }
    public DateTime? ExpireDate { get; set; }
    public string Customer { get; set; } = "";
    public string EmpName { get; set; } = "";
}

public interface IOverdueService
{
    Task<IReadOnlyList<OverdueRow>> GetAsync(CancellationToken ct = default);
}

/// <summary>Overdue Bill (legacy clsNotifi.LoadExpireOrder): runs dbo.spOverdueTX for the last two years up to today.</summary>
public sealed class OverdueService : IOverdueService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public OverdueService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    public async Task<IReadOnlyList<OverdueRow>> GetAsync(CancellationToken ct = default)
    {
        if (await _permission.GetAsync("/overdue") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var conn = db.Database.GetDbConnection();
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SET ARITHABORT OFF; EXEC dbo.spOverdueTX @FromDate = @f, @ToDate = @t";
        cmd.TenantScope(db);
        AddParam(cmd, "@f", DateTime.Today.AddYears(-2));
        AddParam(cmd, "@t", DateTime.Today);
        cmd.CommandTimeout = 120;
        var rows = new List<OverdueRow>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            rows.Add(new OverdueRow
            {
                MenuDisplay = Str(r, "MenuDisplay"), OrderCode = Str(r, "OrderCode"), Customer = Str(r, "Customer"), EmpName = Str(r, "EMPNAME"),
                PayTotal = Dec(r, "PayTotal"), ExpireDate = Date(r, "ExpireDate")
            });
        }
        return rows;
    }

    private static void AddParam(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter(); p.ParameterName = name; p.Value = value; cmd.Parameters.Add(p);
    }

    // the procedure source is not available: read the legacy grid columns by name and tolerate missing ones
    private static int Ord(DbDataReader r, string name)
    {
        for (var i = 0; i < r.FieldCount; i++) if (string.Equals(r.GetName(i), name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
    private static string Str(DbDataReader r, string n) { var i = Ord(r, n); return i < 0 || r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? ""; }
    private static decimal Dec(DbDataReader r, string n) { var i = Ord(r, n); return i < 0 || r.IsDBNull(i) ? 0 : Convert.ToDecimal(r.GetValue(i)); }
    private static DateTime? Date(DbDataReader r, string n) { var i = Ord(r, n); return i < 0 || r.IsDBNull(i) ? null : Convert.ToDateTime(r.GetValue(i)); }
}
