using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Commission;

public sealed class CommissionListRow
{
    public long Id { get; set; }
    public string Subject { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? ExpireDate { get; set; }
}

/// <summary>One commission step: sales amount range → percent or fixed baht.</summary>
public sealed class CommissionTier
{
    public long Id { get; set; }
    public decimal AmountFrom { get; set; }
    public decimal AmountEnd { get; set; }
    public decimal ComPercen { get; set; }
    public decimal ComAmount { get; set; }
}

public sealed class CommissionDoc
{
    public long Id { get; set; }
    public string Subject { get; set; } = "";
    /// <summary>1 = percent, 2 = fixed baht (legacy radio group).</summary>
    public int CommissionType { get; set; } = 1;
    public long TerritoryId { get; set; }
    public DateTime StartDate { get; set; } = DateTime.Today;
    public DateTime ExpireDate { get; set; } = DateTime.Today.AddMonths(1);
    public string? Remark { get; set; }
    public bool IsInActive { get; set; }
    public List<CommissionTier> Tiers { get; set; } = [];
}

public interface ICommissionService
{
    Task<IReadOnlyList<CommissionListRow>> GetListAsync(string? search, CancellationToken ct = default);
    Task<CommissionDoc?> GetAsync(long id, CancellationToken ct = default);
    Task<long> SaveAsync(CommissionDoc doc, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetTerritoryOptionsAsync(CancellationToken ct = default);
}

/// <summary>
/// คอมมิชชั่น (legacy frmCommission / CommissionDAO + CommissionDtlDAO): a commission scheme (name, % or baht, team, period)
/// with amount tiers in CommissionDtl. The list shows active, non-deleted schemes; delete is soft (IsDelete = 1).
/// Notes are not migrated.
/// </summary>
public sealed class CommissionService : ICommissionService
{
    private const string Route = "/commission";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public CommissionService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task<MenuItemModel> RequireAsync()
        => await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");

    private sealed class HeadRow
    {
        public long Id { get; set; }
        public string? Subject { get; set; }
        public int CommissionType { get; set; }
        public long TerritoryId { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpireDate { get; set; }
        public string? Remark { get; set; }
        public int IsInActive { get; set; }
    }
    private sealed class TierRow { public long Id { get; set; } public decimal AmountFrom { get; set; } public decimal AmountEnd { get; set; } public decimal ComPercen { get; set; } public decimal ComAmount { get; set; } }
    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class ListRow { public long Id { get; set; } public string? Subject { get; set; } public DateTime? StartDate { get; set; } public DateTime? ExpireDate { get; set; } }

    public async Task<IReadOnlyList<CommissionListRow>> GetListAsync(string? search, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<ListRow>(
            "SELECT CAST(CommissionID AS bigint) AS Id, Subject, StartDate, ExpireDate FROM Commission WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY Subject").ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.Subject ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new CommissionListRow { Id = r.Id, Subject = r.Subject ?? "", StartDate = r.StartDate, ExpireDate = r.ExpireDate }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetTerritoryOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(TerritoryID AS bigint) AS Id, ISNULL(TerritoryCode, '') + ' ' + ISNULL(NameThai, '') AS Text FROM Territory WHERE IsDelete = 0 ORDER BY TerritoryCode").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<CommissionDoc?> GetAsync(long id, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var h = (await db.Database.SqlQueryRaw<HeadRow>(
            "SELECT CAST(CommissionID AS bigint) AS Id, Subject, CAST(ISNULL(CommissionType, 0) AS int) AS CommissionType, CAST(ISNULL(TerritoryID, 0) AS bigint) AS TerritoryId, " +
            "StartDate, ExpireDate, Remark, CAST(ISNULL(IsInActive, 0) AS int) AS IsInActive FROM Commission WHERE CommissionID = {0}", id).ToListAsync(ct)).FirstOrDefault();
        if (h is null) return null;
        var tiers = await db.Database.SqlQueryRaw<TierRow>(
            "SELECT CAST(CommissionDtlID AS bigint) AS Id, CAST(ISNULL(AmountFrom, 0) AS decimal(18,4)) AS AmountFrom, CAST(ISNULL(AmountEnd, 0) AS decimal(18,4)) AS AmountEnd, " +
            "CAST(ISNULL(ComPercen, 0) AS decimal(18,4)) AS ComPercen, CAST(ISNULL(ComAmount, 0) AS decimal(18,4)) AS ComAmount FROM CommissionDtl WHERE CommissionID = {0} ORDER BY SEQ", id).ToListAsync(ct);
        return new CommissionDoc
        {
            Id = h.Id, Subject = h.Subject ?? "", CommissionType = h.CommissionType == 2 ? 2 : 1, TerritoryId = h.TerritoryId,
            StartDate = h.StartDate ?? DateTime.Today, ExpireDate = h.ExpireDate ?? DateTime.Today, Remark = h.Remark, IsInActive = h.IsInActive == 1,
            Tiers = tiers.Select(t => new CommissionTier { Id = t.Id, AmountFrom = t.AmountFrom, AmountEnd = t.AmountEnd, ComPercen = t.ComPercen, ComAmount = t.ComAmount }).ToList()
        };
    }

    public async Task<long> SaveAsync(CommissionDoc d, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        var isNew = d.Id == 0;
        if (isNew && !p.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เพิ่มข้อมูล");
        if (!isNew && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูล");
        var subject = (d.Subject ?? "").Trim();
        if (subject == "") throw new InvalidOperationException("กรุณาระบุชื่อคอมมิชชั่น");
        if (d.Tiers.Any(t => t.AmountEnd == 0)) throw new InvalidOperationException("ข้อมูลไม่ถูกต้อง: ช่อง 'สิ้นสุด' ต้องไม่เป็น 0");
        var uid = await CurrentUserIdAsync();
        var now = DateTime.Now;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var dup = await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(CommissionID AS bigint) AS Id, Subject AS Text FROM Commission WHERE IsDelete = 0 AND Subject = {0} AND CommissionID <> {1}", subject, d.Id).ToListAsync(ct);
        if (dup.Count > 0) throw new InvalidOperationException("ข้อมูลซ้ำ: มีชื่อคอมมิชชั่นนี้แล้ว");
        if (isNew)
        {
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Commission (CommissionID, Subject, CommissionType, TerritoryID, StartDate, ExpireDate, Remark, CreateBy, CreateTime, IsInActive, IsDelete) " +
                "SELECT ISNULL(MAX(CommissionID), 0) + 1, {0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, {8}, 0 FROM Commission",
                new object[] { subject, d.CommissionType, d.TerritoryId, d.StartDate.Date, d.ExpireDate.Date, d.Remark?.Trim() ?? "", uid, now, d.IsInActive ? 1 : 0 }, ct);
            d.Id = (await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(MAX(CommissionID) AS bigint) AS Id, '' AS Text FROM Commission").ToListAsync(ct)).First().Id;
        }
        else
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Commission SET Subject = {0}, CommissionType = {1}, TerritoryID = {2}, StartDate = {3}, ExpireDate = {4}, Remark = {5}, ModifiedBy = {6}, ModifiedTime = {7}, IsInActive = {8} WHERE CommissionID = {9}",
                new object[] { subject, d.CommissionType, d.TerritoryId, d.StartDate.Date, d.ExpireDate.Date, d.Remark?.Trim() ?? "", uid, now, d.IsInActive ? 1 : 0, d.Id }, ct);

        // tiers: rows removed from the grid are deleted physically (legacy), others updated / inserted, SEQ = position
        var keep = d.Tiers.Where(t => t.Id > 0).Select(t => t.Id).ToList();
        var existing = await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(CommissionDtlID AS bigint) AS Id, '' AS Text FROM CommissionDtl WHERE CommissionID = {0}", d.Id).ToListAsync(ct);
        foreach (var old in existing.Where(x => !keep.Contains(x.Id)))
            await db.Database.ExecuteSqlRawAsync("DELETE FROM CommissionDtl WHERE CommissionDtlID = {0}", new object[] { old.Id }, ct);
        var seq = 1;
        foreach (var t in d.Tiers)
        {
            if (t.Id > 0)
                await db.Database.ExecuteSqlRawAsync("UPDATE CommissionDtl SET SEQ = {0}, AmountFrom = {1}, AmountEnd = {2}, ComAmount = {3}, ComPercen = {4} WHERE CommissionDtlID = {5}",
                    new object[] { seq, t.AmountFrom, t.AmountEnd, t.ComAmount, t.ComPercen, t.Id }, ct);
            else
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO CommissionDtl (CommissionDtlID, SEQ, CommissionID, AmountFrom, AmountEnd, ComAmount, ComPercen) SELECT ISNULL(MAX(CommissionDtlID), 0) + 1, {0}, {1}, {2}, {3}, {4}, {5} FROM CommissionDtl",
                    new object[] { seq, d.Id, t.AmountFrom, t.AmountEnd, t.ComAmount, t.ComPercen }, ct);
            seq++;
        }
        await tx.CommitAsync(ct);
        return d.Id;
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูล");
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlRawAsync("UPDATE Commission SET IsDelete = 1, ModifiedBy = {0}, ModifiedTime = {1} WHERE CommissionID = {2}", new object[] { uid, DateTime.Now, id }, ct);
    }

    private async Task<long> CurrentUserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }
}
