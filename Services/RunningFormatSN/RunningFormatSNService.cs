using UB.Web.Services.Tenancy;
using System.Data.Common;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Models.Common;
using RunningFormatSNEntity = UB.Web.Data.Entities.RunningFormatSN;

namespace UB.Web.Services.RunningFormatSN;

public sealed class RunningFormatSNService : IRunningFormatSNService
{
    private const string PermissionRoute = "/running-format-sn";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permissionService;
    private readonly AuthenticationStateProvider _authStateProvider;

    public RunningFormatSNService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService permissionService,
        AuthenticationStateProvider authStateProvider)
    {
        _dbFactory = dbFactory;
        _permissionService = permissionService;
        _authStateProvider = authStateProvider;
    }

    public async Task<RunningFormatSNEntity?> GetAsync(CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        var item = await db.Set<RunningFormatSNEntity>()
            .FromSqlRaw(@"SELECT
    FormatFront,
    FormatDate,
    FormatMidle,
    RunningCount,
    FormatYear,
    CreateBy,
    CreateTime,
    ModifiedBy,
    ModifiedTime
FROM RunningFormatSN")
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken);

        // a member created before this table was seeded has no row yet: show the defaults (saving creates the row)
        if (item is null)
            return new RunningFormatSNEntity { FormatFront = "", FormatDate = "None", FormatMidle = "None", RunningCount = 5, FormatYear = "EN" };

        await LoadAuditNamesAsync(db, item, cancellationToken);
        return item;
    }

    public async Task<string> PreviewAsync(
        RunningFormatSNEntity format,
        CancellationToken cancellationToken = default)
    {
        await RequirePermissionAsync();
        var count = Math.Clamp(format.RunningCount, 0, 10);
        var datePart = BuildDatePart(format.FormatDate, format.FormatYear);
        var separator = string.Equals(format.FormatMidle, "None", StringComparison.OrdinalIgnoreCase)
            ? string.Empty
            : format.FormatMidle ?? string.Empty;

        var result = "รหัสสินค้า" + separator + "รหัสซัพพลายเออร์";
        if (!string.IsNullOrEmpty(datePart))
            result += separator + datePart;

        var zeros = new string('0', count);
        result += (1L).ToString(zeros, CultureInfo.InvariantCulture);
        return result;
    }

    public async Task SaveAsync(
        RunningFormatSNEntity format,
        bool isReset,
        CancellationToken cancellationToken = default)
    {
        var permission = await RequirePermissionAsync();
        if (!permission.CanEdit)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขรูปแบบ Running SN");

        if (format.RunningCount < 0 || format.RunningCount > 10)
            throw new InvalidOperationException("จำนวนหลักไม่ควรมากกว่า 10");

        var userId = await GetCurrentUserIdAsync();
        if (userId <= 0)
            throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        format.FormatDate = string.IsNullOrWhiteSpace(format.FormatDate) ? "None" : format.FormatDate.Trim();
        format.FormatMidle = string.IsNullOrWhiteSpace(format.FormatMidle) ? "None" : format.FormatMidle.Trim();
        format.FormatYear = string.IsNullOrWhiteSpace(format.FormatYear) ? "EN" : format.FormatYear.Trim().ToUpperInvariant();

        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            var connection = db.Database.GetDbConnection();
            if (connection.State != System.Data.ConnectionState.Open)
                await connection.OpenAsync(cancellationToken);
            await using var command = connection.CreateCommand();
            command.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
            command.CommandText = @"
UPDATE RunningFormatSN SET
    FormatFront = @FormatFront,
    FormatDate = @FormatDate,
    FormatMidle = @FormatMidle,
    RunningCount = @RunningCount,
    FormatYear = @FormatYear,
    ModifiedBy = @ModifiedBy,
    ModifiedTime = @ModifiedTime";
            command.TenantScope(db);

            AddParameter(command, "@FormatFront", "");
            AddParameter(command, "@FormatDate", format.FormatDate);
            AddParameter(command, "@FormatMidle", format.FormatMidle);
            AddParameter(command, "@RunningCount", format.RunningCount);
            AddParameter(command, "@FormatYear", format.FormatYear);
            AddParameter(command, "@ModifiedBy", userId);
            AddParameter(command, "@ModifiedTime", DateTime.Now);

            var updated = await command.ExecuteNonQueryAsync(cancellationToken);
            if (updated == 0)
            {
                await using var insert = connection.CreateCommand();
                insert.Transaction = db.Database.CurrentTransaction?.GetDbTransaction();
                insert.CommandText = @"
INSERT INTO RunningFormatSN (FormatFront, FormatDate, FormatMidle, RunningCount, FormatYear, CreateBy, CreateTime, ModifiedBy, ModifiedTime)
VALUES (@FormatFront, @FormatDate, @FormatMidle, @RunningCount, @FormatYear, @ModifiedBy, @ModifiedTime, @ModifiedBy, @ModifiedTime)";
                insert.TenantScope(db);
                AddParameter(insert, "@FormatFront", "");
                AddParameter(insert, "@FormatDate", format.FormatDate);
                AddParameter(insert, "@FormatMidle", format.FormatMidle);
                AddParameter(insert, "@RunningCount", format.RunningCount);
                AddParameter(insert, "@FormatYear", format.FormatYear);
                AddParameter(insert, "@ModifiedBy", userId);
                AddParameter(insert, "@ModifiedTime", DateTime.Now);
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            // Legacy SaveData calls SnDAO.ResetRunningNo when IsReset is checked.
            // SnDAO.ResetRunningNo marks the latest New/Close SerialNumber of each
            // ProductID with IsReset = 1, in the same transaction.
            if (isReset)
                await ResetRunningNoAsync(db, cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<MenuItemModel> RequirePermissionAsync()
    {
        var permission = await _permissionService.GetAsync(PermissionRoute);
        if (permission is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรูปแบบ Running SN");
        return permission;
    }

    private async Task<long> GetCurrentUserIdAsync()
    {
        var state = await _authStateProvider.GetAuthenticationStateAsync();
        var user = state.User;
        var claim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("UserID")?.Value
            ?? user.FindFirst("UserId")?.Value;
        return long.TryParse(claim, out var id) ? id : 0;
    }

    private static async Task ResetRunningNoAsync(UBDbContext db, CancellationToken cancellationToken)
    {
        // Legacy: for every ProductID, find the highest SerialNumberID whose
        // Status is New/Close, then set that row's IsReset = 1.
        // MAX(SerialNumberID) is equivalent to the legacy ROW_NUMBER(... ORDER BY
        // SerialNumberID DESC) = 1 and is supported by SQL Server 2012/MySQL.
        var rows = await db.Database.SqlQueryRaw<ResetRunningNoRow>(@"
SELECT ProductID, MAX(SerialNumberID) AS SerialNumberID
FROM SerialNumber
WHERE Status IN ('New', 'Close')
GROUP BY ProductID")
            .ToListAsync(cancellationToken);

        if (rows.Count == 0)
            return;

        foreach (var row in rows)
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE SerialNumber SET IsReset = 1 WHERE SerialNumberID = {0}",
                [row.SerialNumberID],
                cancellationToken);
        }
    }

    private sealed class ResetRunningNoRow
    {
        public long ProductID { get; set; }
        public long SerialNumberID { get; set; }
    }

    private static async Task LoadAuditNamesAsync(UBDbContext db, RunningFormatSNEntity item, CancellationToken cancellationToken)
    {
        if (item.CreateBy.GetValueOrDefault() > 0)
        {
            item.CreateByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.CreateBy && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }
        if (item.ModifiedBy.GetValueOrDefault() > 0)
        {
            item.ModifiedByUserName = await db.AdminUsers.AsNoTracking()
                .Where(x => x.UserId == item.ModifiedBy && (x.IsDelete ?? 0) == 0)
                .Select(x => x.UserName)
                .FirstOrDefaultAsync(cancellationToken);
        }
    }

    private static string BuildDatePart(string? format, string? year)
    {
        if (string.IsNullOrWhiteSpace(format) || format.Equals("None", StringComparison.OrdinalIgnoreCase))
            return string.Empty;
        var pattern = format.Replace("mm", "MM", StringComparison.Ordinal);
        var culture = string.Equals(year, "TH", StringComparison.OrdinalIgnoreCase)
            ? new CultureInfo("th-TH")
            : new CultureInfo("en-US");
        return DateTime.Now.ToString(pattern, culture);
    }

    private static void AddParameter(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
