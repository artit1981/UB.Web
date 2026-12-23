using System.Data;
using System.Data.Common;
using UB.Web.Data.Context;

namespace UB.Web.Services.Tenancy;

public static class TenantCommandExtensions
{
    /// <summary>
    /// Plain ADO.NET commands (db.Database.GetDbConnection().CreateCommand()) do not pass through the EF interceptor:
    /// call this after setting CommandText (and CommandType) so the command is scoped to the member like every other query.
    /// </summary>
    public static void TenantScope(this DbCommand command, UBDbContext db)
    {
        if (!TenantSql.Enabled || db.TenantId <= 0) return;
        if (command.CommandType == CommandType.StoredProcedure)
        {
            if (db.TenantId != 1) throw new TenantIsolationException($"ฟังก์ชันนี้ ({command.CommandText}) ยังไม่รองรับสมาชิกใหม่");
            return;
        }
        command.CommandText = TenantSql.Prepare(command.CommandText, db.TenantId);
    }
}
