using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using UB.Web.Data.Context;

namespace UB.Web.Services.Tenancy;

/// <summary>Applies <see cref="TenantSql.Prepare"/> to every command that EF Core sends (queries, raw SQL, SaveChanges).</summary>
public sealed class TenantCommandInterceptor : DbCommandInterceptor
{
    private static void Apply(DbCommand command, CommandEventData eventData)
    {
        if (!TenantSql.Enabled) return;
        var tenant = (eventData.Context as UBDbContext)?.TenantId ?? 0;
        if (tenant <= 0) return;
        if (command.CommandType == CommandType.StoredProcedure)
        {
            if (tenant != 1) throw new TenantIsolationException($"ฟังก์ชันนี้ ({command.CommandText}) ยังไม่รองรับสมาชิกใหม่");
            return;
        }
        command.CommandText = TenantSql.Prepare(command.CommandText, tenant);
    }

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    { Apply(command, eventData); return result; }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    { Apply(command, eventData); return new(result); }

    public override InterceptionResult<int> NonQueryExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<int> result)
    { Apply(command, eventData); return result; }

    public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    { Apply(command, eventData); return new(result); }

    public override InterceptionResult<object> ScalarExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<object> result)
    { Apply(command, eventData); return result; }

    public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<object> result, CancellationToken cancellationToken = default)
    { Apply(command, eventData); return new(result); }
}
