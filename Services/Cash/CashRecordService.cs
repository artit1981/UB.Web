using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Cash;

public sealed class CashRecordRow
{
    public long Id { get; set; }
    public long CashItemId { get; set; }
    public DateTime RecordDate { get; set; } = DateTime.Today;
    public string? Remark { get; set; }
    public decimal DR { get; set; }
    public decimal CR { get; set; }
    public bool IsDelete { get; set; }
    /// <summary>Set by the page: row was added / edited / marked for deletion.</summary>
    public bool Changed { get; set; }
    public bool Remove { get; set; }
}

public interface ICashRecordService
{
    Task<IReadOnlyList<CashRecordRow>> GetAsync(long cashItemId, DateTime from, DateTime to, bool showDeleted, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetItemOptionsAsync(CancellationToken ct = default);
    Task SaveAsync(IEnumerable<CashRecordRow> rows, CancellationToken ct = default);
}

/// <summary>บันทึกเงินสดย่อย (legacy frmCashRecord / CashRecordSDAO): petty-cash ledger lines (debit / credit) per cash item.</summary>
public sealed class CashRecordService : ICashRecordService
{
    private const string Route = "/cash-record";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public CashRecordService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private sealed class Row
    {
        public long Id { get; set; }
        public long CashItemId { get; set; }
        public DateTime RecordDate { get; set; }
        public string? Remark { get; set; }
        public decimal DR { get; set; }
        public decimal CR { get; set; }
        public int IsDelete { get; set; }
    }
    private sealed class Opt { public long Id { get; set; } public string? Text { get; set; } }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetItemOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Opt>(
            "SELECT CAST(MasterID AS bigint) AS Id, ISNULL(CodeThai, '') AS Text FROM CashItem WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CodeThai").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = r.Text ?? "" }).ToList();
    }

    public async Task<IReadOnlyList<CashRecordRow>> GetAsync(long cashItemId, DateTime from, DateTime to, bool showDeleted, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(ID AS bigint) AS Id, CAST(ISNULL(CashItemID, 0) AS bigint) AS CashItemId, RecordDate, Remark, " +
            "CAST(ISNULL(DR, 0) AS decimal(18,4)) AS DR, CAST(ISNULL(CR, 0) AS decimal(18,4)) AS CR, CAST(ISNULL(IsDelete, 0) AS int) AS IsDelete " +
            "FROM CashRecord WHERE ({0} = 1 OR IsDelete = 0) AND ({1} = 0 OR CashItemID = {1}) AND RecordDate >= {2} AND RecordDate <= {3} ORDER BY ID",
            showDeleted ? 1 : 0, cashItemId, from.Date, to.Date).ToListAsync(ct);
        return rows.Select(r => new CashRecordRow { Id = r.Id, CashItemId = r.CashItemId, RecordDate = r.RecordDate, Remark = r.Remark, DR = r.DR, CR = r.CR, IsDelete = r.IsDelete == 1 }).ToList();
    }

    public async Task SaveAsync(IEnumerable<CashRecordRow> rows, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var st = await _auth.GetAuthenticationStateAsync();
        long.TryParse(st.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? st.User.FindFirst("UserId")?.Value, out var uid);
        var now = DateTime.Now;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in rows.Where(x => (x.Changed || x.Remove) && !x.IsDelete))
        {
            var remark = (r.Remark ?? "").Trim();
            if (r.Remove)
            {
                if (r.Id == 0) continue;
                if (!p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูล");
                await db.Database.ExecuteSqlRawAsync("UPDATE CashRecord SET IsDelete = 1, ModifiedBy = {0}, ModifiedTime = {1} WHERE ID = {2}", new object[] { uid, now, r.Id }, ct);
            }
            else if (r.Id == 0)
            {
                if (!p.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มข้อมูล");
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO CashRecord (ID, CashItemID, RecordDate, Remark, DR, CR, IsDelete, CreateBy, CreateTime) " +
                    "SELECT ISNULL(MAX(ID), 0) + 1, {0}, {1}, {2}, {3}, {4}, 0, {5}, {6} FROM CashRecord",
                    new object[] { r.CashItemId, r.RecordDate.Date, remark, r.DR, r.CR, uid, now }, ct);
            }
            else
            {
                if (!p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูล");
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE CashRecord SET CashItemID = {0}, RecordDate = {1}, Remark = {2}, DR = {3}, CR = {4}, ModifiedBy = {5}, ModifiedTime = {6} WHERE ID = {7}",
                    new object[] { r.CashItemId, r.RecordDate.Date, remark, r.DR, r.CR, uid, now, r.Id }, ct);
            }
        }
        await tx.CommitAsync(ct);
    }
}
