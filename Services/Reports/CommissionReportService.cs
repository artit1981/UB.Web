using UB.Web.Services.Tenancy;
using System.Data.Common;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Reports;

public sealed class CommissionReportRow
{
    public long CommissionId { get; set; }
    public string Subject { get; set; } = "";
    public long EmpId { get; set; }
    public string EmpName { get; set; } = "";
    public long TerritoryId { get; set; }
    public string TerritoryName { get; set; } = "";
    public decimal EmpTotal { get; set; }
    public decimal EmpComm { get; set; }
    public decimal GroupTotal { get; set; }
    public decimal Commission { get; set; }
}

public interface ICommissionReportService
{
    /// <summary>byTeam false = per employee (dbo.spCommission), true = per team (dbo.spCommissionGroup). Only rows with commission > 0.</summary>
    Task<IReadOnlyList<CommissionReportRow>> GetAsync(DateTime from, DateTime to, bool byTeam, CancellationToken ct = default);
}

/// <summary>
/// รายงานคอมมิชชั่น (legacy frmCommissionReport): runs the stored procedure for the period and keeps rows with Commisstion &gt; 0.
/// A non-admin user (privilege &gt; 1) only sees their own employee rows. Procedure source is not available, so columns are read by name.
/// </summary>
public sealed class CommissionReportService : ICommissionReportService
{
    private const string Route = "/commission-report";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public CommissionReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private sealed class UserRow { public long Priv { get; set; } public long Emp { get; set; } }

    public async Task<IReadOnlyList<CommissionReportRow>> GetAsync(DateTime from, DateTime to, bool byTeam, CancellationToken ct = default)
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var st = await _auth.GetAuthenticationStateAsync();
        long.TryParse(st.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? st.User.FindFirst("UserId")?.Value, out var uid);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var me = (await db.Database.SqlQueryRaw<UserRow>(
            "SELECT CAST(ISNULL(PrivilegeID, 0) AS bigint) AS Priv, CAST(ISNULL(EmpID, 0) AS bigint) AS Emp FROM Admin_User WHERE UserID = {0}", uid).ToListAsync(ct)).FirstOrDefault();
        var notAdmin = me is not null && me.Priv > 1;

        var conn = db.Database.GetDbConnection();
        await conn.OpenAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = "SET ARITHABORT OFF; EXEC " + (byTeam ? "[dbo].[spCommissionGroup]" : "[dbo].[spCommission]") + " @FromDate = @f, @ToDate = @t";
        cmd.TenantScope(db);
        Add(cmd, "@f", from.Date); Add(cmd, "@t", to.Date);
        cmd.CommandTimeout = 180;
        var rows = new List<CommissionReportRow>();
        await using var r = await cmd.ExecuteReaderAsync(ct);
        while (await r.ReadAsync(ct))
        {
            var row = new CommissionReportRow
            {
                CommissionId = (long)Dec(r, "CommissionID"), Subject = Str(r, "Subject"), EmpId = (long)Dec(r, "EmpID"), EmpName = Str(r, "EmpName"),
                TerritoryId = (long)Dec(r, "TerritoryID"), TerritoryName = Str(r, "TerritoryName"),
                EmpTotal = Dec(r, "EmpTotal"), EmpComm = Dec(r, "EmpComm"), GroupTotal = Dec(r, "GroupTotal"), Commission = Dec(r, "Commisstion")
            };
            if (row.Commission <= 0) continue;
            if (notAdmin && row.EmpId != me!.Emp) continue;
            rows.Add(row);
        }
        return rows;
    }

    private static void Add(DbCommand cmd, string name, object value)
    {
        var p = cmd.CreateParameter(); p.ParameterName = name; p.Value = value; cmd.Parameters.Add(p);
    }
    private static int Ord(DbDataReader r, string name)
    {
        for (var i = 0; i < r.FieldCount; i++) if (string.Equals(r.GetName(i), name, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }
    private static string Str(DbDataReader r, string n) { var i = Ord(r, n); return i < 0 || r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? ""; }
    private static decimal Dec(DbDataReader r, string n) { var i = Ord(r, n); return i < 0 || r.IsDBNull(i) ? 0 : Convert.ToDecimal(r.GetValue(i)); }
}
