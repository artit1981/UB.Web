using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Approve;

/// <summary>One approver line. Type 1 = order approvers, type 2 = approvers with an amount limit (legacy ApproveUserDtl).</summary>
public sealed class ApproverLine
{
    public long Id { get; set; }
    public long EmpId { get; set; }
    public decimal ApproveAmount { get; set; }
    public bool IsCancel { get; set; }
    public string? Remark { get; set; }
}

public sealed class ApproveUserSetting
{
    public long Id { get; set; }
    public string? Remark { get; set; }
    public bool IsInActive { get; set; }
    public List<ApproverLine> OrderApprovers { get; set; } = [];
    public List<ApproverLine> LimitApprovers { get; set; } = [];
}

public interface IApproveUserService
{
    Task<ApproveUserSetting> GetAsync(CancellationToken ct = default);
    Task SaveAsync(ApproveUserSetting setting, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default);
}

/// <summary>
/// ผู้อนุมัติ (legacy frmApproveUser / ApproveUserDAO + ApproveUserDTLDAO): who may approve documents.
/// The web keeps one setting document (the first non-deleted ApproveUser row) with the two approver lists.
/// Only the setup is migrated here; the approval flow itself (ApproveTX) is a separate module.
/// </summary>
public sealed class ApproveUserService : IApproveUserService
{
    private const string Route = "/approve-user";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public ApproveUserService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private sealed class HeadRow { public long Id { get; set; } public string? Remark { get; set; } public int IsInActive { get; set; } }
    private sealed class DtlRow { public long Id { get; set; } public long EmpId { get; set; } public decimal ApproveAmount { get; set; } public int IsCancel { get; set; } public string? Remark { get; set; } }
    private sealed class Opt { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class IdRow { public long Value { get; set; } }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Opt>(
            "SELECT CAST(EmpID AS bigint) AS Id, ISNULL(Title, '') + ISNULL(Firstname, '') + ' ' + ISNULL(LastName, '') AS Text FROM Employee WHERE IsDelete = 0 ORDER BY Firstname").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    private static async Task<List<ApproverLine>> DetailsAsync(UBDbContext db, int type, CancellationToken ct)
    {
        var rows = await db.Database.SqlQueryRaw<DtlRow>(
            "SELECT CAST(ApproveUserDtlID AS bigint) AS Id, CAST(ISNULL(EmpID, 0) AS bigint) AS EmpId, CAST(ISNULL(ApproveAmount, 0) AS decimal(18,4)) AS ApproveAmount, " +
            "CAST(ISNULL(IsCancel, 0) AS int) AS IsCancel, Remark FROM ApproveUserDtl WHERE IsDelete = 0 AND ApproveType = {0} ORDER BY SEQ", type).ToListAsync(ct);
        return rows.Select(r => new ApproverLine { Id = r.Id, EmpId = r.EmpId, ApproveAmount = r.ApproveAmount, IsCancel = r.IsCancel == 1, Remark = r.Remark }).ToList();
    }

    public async Task<ApproveUserSetting> GetAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var head = await db.Database.SqlQueryRaw<HeadRow>(
            "SELECT TOP 1 CAST(ApproveUserID AS bigint) AS Id, Remark, CAST(ISNULL(IsInActive, 0) AS int) AS IsInActive FROM ApproveUser WHERE IsDelete = 0 ORDER BY ApproveUserID").FirstOrDefaultAsync(ct);
        return new ApproveUserSetting
        {
            Id = head?.Id ?? 0, Remark = head?.Remark, IsInActive = head?.IsInActive == 1,
            OrderApprovers = await DetailsAsync(db, 1, ct), LimitApprovers = await DetailsAsync(db, 2, ct)
        };
    }

    public async Task SaveAsync(ApproveUserSetting s, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        foreach (var l in s.OrderApprovers.Concat(s.LimitApprovers))
            if (l.EmpId <= 0) throw new InvalidOperationException("กรุณาเลือกพนักงานให้ครบทุกแถว");
        var st = await _auth.GetAuthenticationStateAsync();
        long.TryParse(st.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? st.User.FindFirst("UserId")?.Value, out var uid);
        var now = DateTime.Now;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var remark = (s.Remark ?? "").Trim();
        if (s.Id == 0)
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO ApproveUser (ApproveUserID, Remark, CreateBy, CreateTime, IsInActive, IsDelete) " +
                "SELECT ISNULL(MAX(ApproveUserID), 0) + 1, {0}, {1}, {2}, {3}, 0 FROM ApproveUser",
                new object[] { remark, uid, now, s.IsInActive ? 1 : 0 }, ct);
        else
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE ApproveUser SET Remark = {0}, ModifiedBy = {1}, ModifiedTime = {2}, IsInActive = {3} WHERE ApproveUserID = {4}",
                new object[] { remark, uid, now, s.IsInActive ? 1 : 0, s.Id }, ct);
        await SaveLinesAsync(db, 1, s.OrderApprovers, ct);
        await SaveLinesAsync(db, 2, s.LimitApprovers, ct);
        await tx.CommitAsync(ct);
    }

    // legacy: rows removed from the list are soft-deleted, existing ones updated, new ones inserted with MAX+1; SEQ = position in the list
    private static async Task SaveLinesAsync(UBDbContext db, int type, List<ApproverLine> lines, CancellationToken ct)
    {
        var keep = lines.Where(l => l.Id > 0).Select(l => l.Id).ToHashSet();
        var existing = await DetailsAsync(db, type, ct);
        foreach (var old in existing.Where(x => !keep.Contains(x.Id)))
            await db.Database.ExecuteSqlRawAsync("UPDATE ApproveUserDtl SET IsDelete = 1 WHERE ApproveUserDtlID = {0}", new object[] { old.Id }, ct);
        var seq = 0;
        foreach (var l in lines)
        {
            seq++;
            var amount = type == 2 ? l.ApproveAmount : 0m;
            if (l.Id > 0)
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE ApproveUserDtl SET SEQ = {0}, EmpID = {1}, ApproveAmount = {2}, IsCancel = {3}, Remark = {4} WHERE ApproveUserDtlID = {5}",
                    new object[] { seq, l.EmpId, amount, l.IsCancel ? 1 : 0, (l.Remark ?? "").Trim(), l.Id }, ct);
            else
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO ApproveUserDtl (ApproveUserDtlID, ApproveType, SEQ, EmpID, ApproveAmount, IsCancel, Remark, IsDelete) " +
                    "SELECT ISNULL(MAX(ApproveUserDtlID), 0) + 1, {0}, {1}, {2}, {3}, {4}, {5}, 0 FROM ApproveUserDtl",
                    new object[] { type, seq, l.EmpId, amount, l.IsCancel ? 1 : 0, (l.Remark ?? "").Trim() }, ct);
        }
    }
}
