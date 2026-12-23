using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Subscription;

public sealed class TenantRow
{
    public int TenantId { get; set; }
    public string? TenantName { get; set; }
    public string? OwnerEmail { get; set; }
    public DateTime CreateTime { get; set; }
    public bool IsActive { get; set; }
    public int PlanId { get; set; }
    public string? PlanName { get; set; }
    public DateTime? EndDate { get; set; }
    public int CustomerCount { get; set; }
    public int ProductCount { get; set; }
}

public sealed class PlanAdminRow
{
    public int PlanId { get; set; }
    public string PlanCode { get; set; } = "";
    public string PlanName { get; set; } = "";
    public int? MaxCustomers { get; set; }
    public int? MaxProducts { get; set; }
    public decimal PriceMonth { get; set; }
    public bool IsActive { get; set; } = true;
}

public interface IOwnerService
{
    bool IsOwner { get; }
    Task<IReadOnlyList<TenantRow>> GetTenantsAsync(CancellationToken ct = default);
    Task SetActiveAsync(int tenantId, bool active, CancellationToken ct = default);
    /// <summary>Gives a member a plan by hand (free grant, correction). endDate null = no expiry.</summary>
    Task GrantAsync(int tenantId, int planId, DateTime? endDate, CancellationToken ct = default);
    Task<IReadOnlyList<PlanAdminRow>> GetPlansAsync(CancellationToken ct = default);
    Task SavePlanAsync(PlanAdminRow plan, CancellationToken ct = default);
}

/// <summary>Member and plan management for the program owner (UserID 1). Works across all members, so its queries run unscoped (tenant 0).</summary>
public sealed class OwnerService : IOwnerService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _auth;

    public OwnerService(IDbContextFactory<UBDbContext> dbFactory, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _auth = auth; }

    public bool IsOwner
    {
        get
        {
            var u = _auth.GetAuthenticationStateAsync().GetAwaiter().GetResult().User;
            return u.Identity?.IsAuthenticated == true && long.TryParse(u.FindFirst("UserId")?.Value, out var id) && id == MenuService.OwnerUserId;
        }
    }

    private void Require()
    {
        if (!IsOwner) throw new UnauthorizedAccessException("เฉพาะผู้ดูแลระบบ (เจ้าของโปรแกรม) เท่านั้น");
    }

    private async Task<UBDbContext> OpenAsync(CancellationToken ct)
    {
        Require();
        var db = await _dbFactory.CreateDbContextAsync(ct);
        db.TenantId = 0;   // across all members
        return db;
    }

    private sealed class CountRow { public int TenantId { get; set; } public int N { get; set; } }

    public async Task<IReadOnlyList<TenantRow>> GetTenantsAsync(CancellationToken ct = default)
    {
        await using var db = await OpenAsync(ct);
        var rows = await db.Database.SqlQueryRaw<TenantRow>(
            "SELECT CAST(t.TenantID AS int) AS TenantId, t.TenantName AS TenantName, t.OwnerEmail AS OwnerEmail, t.CreateTime AS CreateTime, t.IsActive AS IsActive, " +
            "CAST(ISNULL(cur.PlanID, 0) AS int) AS PlanId, p.PlanName AS PlanName, cur.EndDate AS EndDate, CAST(0 AS int) AS CustomerCount, CAST(0 AS int) AS ProductCount " +
            "FROM Tenant t OUTER APPLY (SELECT TOP 1 s.PlanID, s.EndDate FROM TenantSubscription s WHERE s.TenantID = t.TenantID AND s.Status = 'Active' ORDER BY s.SubscriptionID DESC) cur " +
            "LEFT JOIN SubscriptionPlan p ON p.PlanID = cur.PlanID ORDER BY t.TenantID").ToListAsync(ct);
        try
        {
            var customers = await db.Database.SqlQueryRaw<CountRow>("SELECT CAST(TenantID AS int) AS TenantId, CAST(COUNT(*) AS int) AS N FROM Customer WHERE IsDelete = 0 AND CustomerType IN ('Accounts', 'Contacts') GROUP BY TenantID").ToListAsync(ct);
            var products = await db.Database.SqlQueryRaw<CountRow>("SELECT CAST(TenantID AS int) AS TenantId, CAST(COUNT(*) AS int) AS N FROM Product WHERE IsDelete = 0 GROUP BY TenantID").ToListAsync(ct);
            foreach (var r in rows)
            {
                r.CustomerCount = customers.FirstOrDefault(x => x.TenantId == r.TenantId)?.N ?? 0;
                r.ProductCount = products.FirstOrDefault(x => x.TenantId == r.TenantId)?.N ?? 0;
            }
        }
        catch (SqlException ex) when (ex.Number == 207 || ex.Number == 208) { /* Subscription_Phase3.sql not run yet: no counts per member */ }
        return rows;
    }

    public async Task SetActiveAsync(int tenantId, bool active, CancellationToken ct = default)
    {
        if (tenantId == 1) throw new InvalidOperationException("ปิดผู้เช่าหลัก (บริษัทเจ้าของโปรแกรม) ไม่ได้");
        await using var db = await OpenAsync(ct);
        await db.Database.ExecuteSqlRawAsync("UPDATE Tenant SET IsActive = {1} WHERE TenantID = {0}", new object[] { tenantId, active ? 1 : 0 }, ct);
    }

    public async Task GrantAsync(int tenantId, int planId, DateTime? endDate, CancellationToken ct = default)
    {
        await using var db = await OpenAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if ((await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM SubscriptionPlan WHERE PlanID = {0}", planId).ToListAsync(ct)).First() == 0)
                throw new InvalidOperationException("ไม่พบแพ็กเกจ");
            await db.Database.ExecuteSqlRawAsync("UPDATE TenantSubscription SET Status = 'Cancelled' WHERE TenantID = {0} AND Status = 'Active'", new object[] { tenantId }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO TenantSubscription (TenantID, PlanID, StartDate, EndDate, Status) VALUES ({0}, {1}, {2}, {3}, 'Active')",
                new object[] { tenantId, planId, DateTime.Today, (object?)endDate?.Date ?? DBNull.Value }, ct);
            await tr.CommitAsync(ct);
        }
        catch { await tr.RollbackAsync(ct); throw; }
    }

    public async Task<IReadOnlyList<PlanAdminRow>> GetPlansAsync(CancellationToken ct = default)
    {
        await using var db = await OpenAsync(ct);
        return await db.Database.SqlQueryRaw<PlanAdminRow>(
            "SELECT CAST(PlanID AS int) AS PlanId, PlanCode AS PlanCode, PlanName AS PlanName, MaxCustomers AS MaxCustomers, MaxProducts AS MaxProducts, CAST(PriceMonth AS decimal(18,2)) AS PriceMonth, IsActive AS IsActive FROM SubscriptionPlan ORDER BY SortOrder, PlanID").ToListAsync(ct);
    }

    public async Task SavePlanAsync(PlanAdminRow p, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(p.PlanName)) throw new InvalidOperationException("กรุณาระบุชื่อแพ็กเกจ");
        if (p.PriceMonth < 0 || p.MaxCustomers < 0 || p.MaxProducts < 0) throw new InvalidOperationException("ค่าต้องไม่ติดลบ");
        await using var db = await OpenAsync(ct);
        object? c = p.MaxCustomers, pr = p.MaxProducts;
        if (p.PlanId == 0)
        {
            if (string.IsNullOrWhiteSpace(p.PlanCode)) throw new InvalidOperationException("กรุณาระบุรหัสแพ็กเกจ");
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO SubscriptionPlan (PlanID, PlanCode, PlanName, MaxCustomers, MaxProducts, PriceMonth, SortOrder, IsActive) " +
                "SELECT ISNULL(MAX(PlanID), 0) + 1, {0}, {1}, {2}, {3}, {4}, ISNULL(MAX(SortOrder), 0) + 1, {5} FROM SubscriptionPlan",
                new object[] { p.PlanCode.Trim().ToUpperInvariant(), p.PlanName.Trim(), c ?? DBNull.Value, pr ?? DBNull.Value, p.PriceMonth, p.IsActive ? 1 : 0 }, ct);
        }
        else
        {
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE SubscriptionPlan SET PlanName = {1}, MaxCustomers = {2}, MaxProducts = {3}, PriceMonth = {4}, IsActive = {5} WHERE PlanID = {0}",
                new object[] { p.PlanId, p.PlanName.Trim(), c ?? DBNull.Value, pr ?? DBNull.Value, p.PriceMonth, p.IsActive ? 1 : 0 }, ct);
        }
    }
}
