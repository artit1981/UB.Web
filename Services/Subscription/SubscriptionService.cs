using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Subscription;

public sealed class PlanInfo
{
    public int PlanId { get; set; }
    public string PlanCode { get; set; } = "";
    public string PlanName { get; set; } = "";
    /// <summary>null = unlimited</summary>
    public int? MaxCustomers { get; set; }
    public int? MaxProducts { get; set; }
    public decimal PriceMonth { get; set; }
}

public sealed class SubscriptionInfo
{
    public int TenantId { get; set; }
    public PlanInfo Plan { get; set; } = new();
    public DateTime? EndDate { get; set; }
    /// <summary>The paid plan has run out, so the trial limits apply.</summary>
    public bool Expired { get; set; }
    public bool IsTrial => Plan.PlanCode == "TRIAL";
    public int CustomerCount { get; set; }
    public int ProductCount { get; set; }
}

public interface ISubscriptionService
{
    Task<SubscriptionInfo> GetCurrentAsync(CancellationToken ct = default);
    Task<IReadOnlyList<PlanInfo>> GetPlansAsync(CancellationToken ct = default);
    /// <summary>kind = "Customer" | "Product". Throws InvalidOperationException (Thai message) when adding <paramref name="adding"/> more would pass the plan limit.</summary>
    Task EnsureCanAddAsync(string kind, int adding = 1, CancellationToken ct = default);
}

/// <summary>
/// Plan limits of the member (tenant): a trial allows 10 customers and 10 products, paid plans allow more by price band.
/// Customers = accounts (CustomerType 'Accounts'); products = every product that is not deleted.
/// Before the subscription tables exist (script not run yet) nothing is limited.
/// </summary>
public sealed class SubscriptionService : ISubscriptionService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _auth;

    public SubscriptionService(IDbContextFactory<UBDbContext> dbFactory, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _auth = auth; }

    private async Task<int> TenantIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        return int.TryParse(s.User.FindFirst("TenantId")?.Value, out var id) && id > 0 ? id : 1;   // phase 1: one tenant (the existing company)
    }

    private sealed class SubRow
    {
        public int PlanId { get; set; }
        public string? PlanCode { get; set; }
        public string? PlanName { get; set; }
        public int? MaxCustomers { get; set; }
        public int? MaxProducts { get; set; }
        public decimal PriceMonth { get; set; }
        public DateTime? EndDate { get; set; }
    }

    private const string PlanCols = "CAST(p.PlanID AS int) AS PlanId, p.PlanCode AS PlanCode, p.PlanName AS PlanName, p.MaxCustomers AS MaxCustomers, p.MaxProducts AS MaxProducts, CAST(p.PriceMonth AS decimal(18,2)) AS PriceMonth";

    private static PlanInfo ToPlan(SubRow r) => new()
    { PlanId = r.PlanId, PlanCode = r.PlanCode ?? "", PlanName = r.PlanName ?? "", MaxCustomers = r.MaxCustomers, MaxProducts = r.MaxProducts, PriceMonth = r.PriceMonth };

    private static bool MissingTable(Exception ex) => ex is SqlException { Number: 208 } || ex.InnerException is SqlException { Number: 208 };

    public async Task<SubscriptionInfo> GetCurrentAsync(CancellationToken ct = default)
    {
        var tenant = await TenantIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var info = new SubscriptionInfo { TenantId = tenant };
        try
        {
            var sub = (await db.Database.SqlQueryRaw<SubRow>(
                "SELECT TOP 1 " + PlanCols + ", s.EndDate AS EndDate FROM TenantSubscription s INNER JOIN SubscriptionPlan p ON p.PlanID = s.PlanID " +
                "WHERE s.TenantID = {0} AND s.Status = 'Active' ORDER BY s.SubscriptionID DESC", tenant).ToListAsync(ct)).FirstOrDefault();
            if (sub is not null && (sub.EndDate is null || sub.EndDate.Value.Date >= DateTime.Today))
            {
                info.Plan = ToPlan(sub); info.EndDate = sub.EndDate;
            }
            else
            {
                var trial = (await db.Database.SqlQueryRaw<SubRow>("SELECT TOP 1 " + PlanCols + ", CAST(NULL AS datetime) AS EndDate FROM SubscriptionPlan p WHERE p.PlanCode = 'TRIAL'").ToListAsync(ct)).FirstOrDefault();
                info.Plan = trial is null ? new PlanInfo { PlanCode = "TRIAL", PlanName = "ทดลองใช้", MaxCustomers = 10, MaxProducts = 10 } : ToPlan(trial);
                info.Expired = sub is not null; info.EndDate = sub?.EndDate;
            }
        }
        catch (Exception ex) when (MissingTable(ex))
        {
            info.Plan = new PlanInfo { PlanCode = "UNLIMITED", PlanName = "ไม่จำกัด (ยังไม่ได้สร้างตารางแพ็กเกจ)" };
        }
        info.CustomerCount = (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Customer WHERE IsDelete = 0 AND CustomerType IN ('Accounts', 'Contacts')").ToListAsync(ct)).First();
        info.ProductCount = (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Product WHERE IsDelete = 0").ToListAsync(ct)).First();
        return info;
    }

    public async Task<IReadOnlyList<PlanInfo>> GetPlansAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        try
        {
            var rows = await db.Database.SqlQueryRaw<SubRow>("SELECT " + PlanCols + ", CAST(NULL AS datetime) AS EndDate FROM SubscriptionPlan p WHERE p.IsActive = 1 ORDER BY p.SortOrder, p.PlanID").ToListAsync(ct);
            return rows.Select(ToPlan).ToList();
        }
        catch (Exception ex) when (MissingTable(ex)) { return []; }
    }

    public async Task EnsureCanAddAsync(string kind, int adding = 1, CancellationToken ct = default)
    {
        if (adding <= 0) return;
        var info = await GetCurrentAsync(ct);
        var customer = kind == "Customer";
        var max = customer ? info.Plan.MaxCustomers : info.Plan.MaxProducts;
        if (max is null) return;
        var used = customer ? info.CustomerCount : info.ProductCount;
        if (used + adding <= max.Value) return;

        var what = customer ? "ลูกค้า" : "สินค้า";
        var plan = info.Expired ? $"แพ็กเกจหมดอายุ ({info.EndDate:dd/MM/yyyy}) จึงใช้โควตาทดลองใช้" : $"แพ็กเกจ {info.Plan.PlanName}";
        throw new InvalidOperationException($"เกินโควตา{what}: {plan} จำกัด {max.Value:N0} {(customer ? "ราย" : "รายการ")} (ปัจจุบันมี {used:N0}, จะเพิ่มอีก {adding:N0}) — กรุณาอัปเกรดแพ็กเกจที่หน้า /subscription");
    }
}
