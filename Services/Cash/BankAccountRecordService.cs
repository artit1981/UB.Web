using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Cash;
// (bank account ledger lives next to the petty cash one: same shape, different table)

public sealed class BankRecordRow
{
    public long Id { get; set; }
    public long BankAccountId { get; set; }
    public DateTime RecordDate { get; set; } = DateTime.Today;
    public string? Remark { get; set; }
    public decimal DR { get; set; }
    public decimal CR { get; set; }
    public bool IsDelete { get; set; }
    /// <summary>Set by the page: row was added / edited / marked for deletion.</summary>
    public bool Changed { get; set; }
    public bool Remove { get; set; }
    /// <summary>Cheque movement from vChequeBalance (legacy ModeData 0): shown, never saved.</summary>
    public bool IsAuto { get; set; }
}

public interface IBankAccountRecordService
{
    Task<IReadOnlyList<BankRecordRow>> GetAsync(long bankAccountId, DateTime from, DateTime to, bool showDeleted, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetAccountOptionsAsync(CancellationToken ct = default);
    Task SaveAsync(IEnumerable<BankRecordRow> rows, CancellationToken ct = default);
}

/// <summary>บันทึกยอดธนาคาร (legacy frmBankAccountRec / BankAccountRecordSDAO): manual debit / credit lines per bank account, plus the read-only cheque movements of view vChequeBalance.</summary>
public sealed class BankAccountRecordService : IBankAccountRecordService
{
    private const string Route = "/bank-account-record";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public BankAccountRecordService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private sealed class Row
    {
        public long Id { get; set; }
        public long BankAccountId { get; set; }
        public DateTime RecordDate { get; set; }
        public string? Remark { get; set; }
        public decimal DR { get; set; }
        public decimal CR { get; set; }
        public int IsDelete { get; set; }
    }
    private sealed class ChequeMove { public long BankAccountId { get; set; } public DateTime? ChequeDate { get; set; } public string? CashType { get; set; } public decimal ChequeBalance { get; set; } public string? BankDocType { get; set; } public string? OrderCode { get; set; } }
    private sealed class Opt { public long Id { get; set; } public string? Text { get; set; } }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetAccountOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Opt>(
            "SELECT CAST(BankAccountID AS bigint) AS Id, ISNULL(BankAccountCode, '') + ' ' + ISNULL(BankAccountNo, '') AS Text FROM BankAccount WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY BankAccountCode").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = r.Text ?? "" }).ToList();
    }

    public async Task<IReadOnlyList<BankRecordRow>> GetAsync(long bankAccountId, DateTime from, DateTime to, bool showDeleted, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(ID AS bigint) AS Id, CAST(ISNULL(BankAccountID, 0) AS bigint) AS BankAccountId, RecordDate, Remark, " +
            "CAST(ISNULL(DR, 0) AS decimal(18,4)) AS DR, CAST(ISNULL(CR, 0) AS decimal(18,4)) AS CR, CAST(ISNULL(IsDelete, 0) AS int) AS IsDelete " +
            "FROM BankAccountRecord WHERE ({0} = 1 OR IsDelete = 0) AND ({1} = 0 OR BankAccountID = {1}) AND RecordDate >= {2} AND RecordDate <= {3} ORDER BY ID",
            showDeleted ? 1 : 0, bankAccountId, from.Date, to.Date).ToListAsync(ct);
        var list = rows.Select(r => new BankRecordRow { Id = r.Id, BankAccountId = r.BankAccountId, RecordDate = r.RecordDate, Remark = r.Remark, DR = r.DR, CR = r.CR, IsDelete = r.IsDelete == 1 }).ToList();
        // legacy also lists the cheque movements of the period (view vChequeBalance); legacy did not filter them by account, the web does when an account is chosen
        var cheques = await db.Database.SqlQueryRaw<ChequeMove>(
            "SELECT CAST(ISNULL(BankAccountID, 0) AS bigint) AS BankAccountId, ChequeDate, CashType, CAST(ISNULL(ChequeBalance, 0) AS decimal(18,4)) AS ChequeBalance, BankDocType, OrderCode " +
            "FROM vChequeBalance WHERE ChequeDate >= {0} AND ChequeDate <= {1} AND ({2} = 0 OR BankAccountID = {2})", from.Date, to.Date, bankAccountId).ToListAsync(ct);
        foreach (var c in cheques)
        {
            var debit = (c.CashType ?? "").Trim() == "D";
            list.Add(new BankRecordRow
            {
                BankAccountId = c.BankAccountId, RecordDate = c.ChequeDate ?? DateTime.Today, IsAuto = true,
                DR = debit ? c.ChequeBalance : 0, CR = debit ? 0 : c.ChequeBalance, Remark = (c.BankDocType ?? "").Trim() + " : " + c.OrderCode
            });
        }
        return list;
    }

    public async Task SaveAsync(IEnumerable<BankRecordRow> rows, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var st = await _auth.GetAuthenticationStateAsync();
        long.TryParse(st.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? st.User.FindFirst("UserId")?.Value, out var uid);
        var now = DateTime.Now;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in rows.Where(x => (x.Changed || x.Remove) && !x.IsDelete && !x.IsAuto))
        {
            var remark = (r.Remark ?? "").Trim();
            if (r.Remove)
            {
                if (r.Id == 0) continue;
                if (!p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูล");
                await db.Database.ExecuteSqlRawAsync("UPDATE BankAccountRecord SET IsDelete = 1, ModifiedBy = {0}, ModifiedTime = {1} WHERE ID = {2}", new object[] { uid, now, r.Id }, ct);
            }
            else if (r.Id == 0)
            {
                if (!p.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มข้อมูล");
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO BankAccountRecord (ID, BankAccountID, RecordDate, Remark, DR, CR, IsDelete, CreateBy, CreateTime) " +
                    "SELECT ISNULL(MAX(ID), 0) + 1, {0}, {1}, {2}, {3}, {4}, 0, {5}, {6} FROM BankAccountRecord",
                    new object[] { r.BankAccountId, r.RecordDate.Date, remark, r.DR, r.CR, uid, now }, ct);
            }
            else
            {
                if (!p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูล");
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE BankAccountRecord SET BankAccountID = {0}, RecordDate = {1}, Remark = {2}, DR = {3}, CR = {4}, ModifiedBy = {5}, ModifiedTime = {6} WHERE ID = {7}",
                    new object[] { r.BankAccountId, r.RecordDate.Date, remark, r.DR, r.CR, uid, now, r.Id }, ct);
            }
        }
        await tx.CommitAsync(ct);
    }
}
