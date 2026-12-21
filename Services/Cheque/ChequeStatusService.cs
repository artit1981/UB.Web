using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Cheque;

public sealed class ChequeRow
{
    public long Id { get; set; }
    public string? BankDocType { get; set; }
    public string? ChequeNo { get; set; }
    public DateTime? ChequeDate { get; set; }
    public DateTime? ChequeDateReceive { get; set; }
    public DateTime? ChequeDateDue { get; set; }
    public decimal ChequeBalance { get; set; }
    public decimal ChequePay { get; set; }
    public string? OrderCode { get; set; }
    public string? Remark { get; set; }
    /// <summary>N = just received, P = passed, R = returned.</summary>
    public string Status { get; set; } = "N";
}

public interface IChequeStatusService
{
    Task<IReadOnlyList<ChequeRow>> GetNewAsync(DateTime from, DateTime to, long bankId, CancellationToken ct = default);
    Task<int> SaveAsync(IEnumerable<ChequeRow> rows, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetBankOptionsAsync(CancellationToken ct = default);
}

/// <summary>
/// บันทึกเช็ค (legacy frmChequeStatus): cheques that were just received (ChequeStatus = 'N') in a date range; the user marks each as
/// passed (P) or returned (R). Like legacy: P stamps ChequeDatePass = today, R stamps ChequeDateStop = today.
/// </summary>
public sealed class ChequeStatusService : IChequeStatusService
{
    private const string Route = "/record-cheque";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public ChequeStatusService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private sealed class Row
    {
        public long Id { get; set; }
        public string? BankDocType { get; set; }
        public string? ChequeNo { get; set; }
        public DateTime? ChequeDate { get; set; }
        public DateTime? ChequeDateReceive { get; set; }
        public DateTime? ChequeDateDue { get; set; }
        public decimal ChequeBalance { get; set; }
        public decimal ChequePay { get; set; }
        public string? OrderCode { get; set; }
        public string? Remark { get; set; }
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetBankOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Banks.AsNoTracking().Where(b => b.IsDelete == 0 && b.IsInActive == 0).OrderBy(b => b.NameThai)
            .Select(b => new CustomerLookupOption { Id = b.BankId, Text = b.NameThai ?? b.BankCode ?? "" }).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ChequeRow>> GetNewAsync(DateTime from, DateTime to, long bankId, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(c.ChequeID AS bigint) AS Id, c.BankDocType, c.ChequeNo, c.ChequeDate, c.ChequeDateReceive, c.ChequeDateDue, " +
            "CAST(ISNULL(c.ChequeBalance, 0) AS decimal(18,4)) AS ChequeBalance, CAST(ISNULL(c.ChequePay, 0) AS decimal(18,4)) AS ChequePay, o.OrderCode, c.Remark " +
            "FROM Cheque c LEFT OUTER JOIN Orders o ON o.OrderID = c.RefOrderID AND o.IsDelete = 0 " +
            "WHERE c.IsDelete = 0 AND c.ChequeStatus = 'N' AND ({2} = 0 OR c.BankID = {2}) AND c.ChequeDate >= {0} AND c.ChequeDate <= {1} ORDER BY c.ChequeID",
            from.Date, to.Date, bankId).ToListAsync(ct);
        return rows.Select(r => new ChequeRow
        {
            Id = r.Id, BankDocType = r.BankDocType?.Trim(), ChequeNo = r.ChequeNo?.Trim(), ChequeDate = r.ChequeDate, ChequeDateReceive = r.ChequeDateReceive,
            ChequeDateDue = r.ChequeDateDue, ChequeBalance = r.ChequeBalance, ChequePay = r.ChequePay, OrderCode = r.OrderCode, Remark = r.Remark
        }).ToList();
    }

    public async Task<int> SaveAsync(IEnumerable<ChequeRow> rows, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        var chosen = rows.Where(r => r.Status is "P" or "R").ToList();
        if (chosen.Count == 0) return 0;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in chosen)
        {
            if (r.Status == "P")
                await db.Database.ExecuteSqlRawAsync("UPDATE Cheque SET ChequeStatus = 'P', ChequeDatePass = {0} WHERE ChequeID = {1}", new object[] { DateTime.Today, r.Id }, ct);
            else
                await db.Database.ExecuteSqlRawAsync("UPDATE Cheque SET ChequeStatus = 'R', ChequeDateStop = {0} WHERE ChequeID = {1}", new object[] { DateTime.Today, r.Id }, ct);
        }
        await tx.CommitAsync(ct);
        return chosen.Count;
    }
}
