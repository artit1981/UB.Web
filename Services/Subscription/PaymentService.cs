using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Subscription;

public sealed class PaymentRequestItem
{
    public int RequestId { get; set; }
    public int TenantId { get; set; }
    public string? TenantName { get; set; }
    public int PlanId { get; set; }
    public string? PlanName { get; set; }
    public int Months { get; set; }
    public decimal Amount { get; set; }
    public string Status { get; set; } = "";
    public string? SlipName { get; set; }
    public string? Note { get; set; }
    public string? AdminNote { get; set; }
    public DateTime CreateTime { get; set; }
    public DateTime? DecidedTime { get; set; }
}

public interface IPaymentService
{
    /// <summary>Months that can be bought at once.</summary>
    static readonly int[] MonthOptions = [1, 3, 6, 12];

    Task<IReadOnlyList<PaymentRequestItem>> GetMineAsync(CancellationToken ct = default);
    Task SubmitAsync(int planId, int months, string note, string slipName, string slipType, byte[] slip, CancellationToken ct = default);

    // platform admin (tenant 1 staff)
    bool IsPlatformAdmin { get; }
    Task<IReadOnlyList<PaymentRequestItem>> GetAllAsync(string? status, CancellationToken ct = default);
    Task<(string Type, byte[] Data)?> GetSlipAsync(int requestId, CancellationToken ct = default);
    Task ApproveAsync(int requestId, CancellationToken ct = default);
    Task RejectAsync(int requestId, string reason, CancellationToken ct = default);
}

/// <summary>Member pays by transfer / PromptPay and attaches the slip; the platform admin approves it, which starts or extends the subscription.</summary>
public sealed class PaymentService : IPaymentService
{
    private const int MaxSlipBytes = 2 * 1024 * 1024;
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly AuthenticationStateProvider _auth;
    private readonly IConfiguration _config;
    private readonly ISubscriptionService _subscription;

    private readonly UB.Web.Services.Email.IEmailService _email;

    public PaymentService(IDbContextFactory<UBDbContext> dbFactory, AuthenticationStateProvider auth, IConfiguration config, ISubscriptionService subscription, UB.Web.Services.Email.IEmailService email)
    { _dbFactory = dbFactory; _auth = auth; _config = config; _subscription = subscription; _email = email; }

    private async Task<(int Tenant, string User)> WhoAsync()
    {
        var u = (await _auth.GetAuthenticationStateAsync()).User;
        var tenant = int.TryParse(u.FindFirst("TenantId")?.Value, out var t) && t > 0 ? t : 1;
        return (tenant, u.FindFirst("Username")?.Value ?? u.Identity?.Name ?? "");
    }

    public bool IsPlatformAdmin
    {
        get
        {
            var u = _auth.GetAuthenticationStateAsync().GetAwaiter().GetResult().User;
            if (u.Identity?.IsAuthenticated != true) return false;
            return long.TryParse(u.FindFirst("UserId")?.Value, out var uid) && uid == UB.Web.Services.Common.MenuService.OwnerUserId;   // UserID 1 = program owner
        }
    }

    private const string Cols =
        "CAST(r.RequestID AS int) AS RequestId, CAST(r.TenantID AS int) AS TenantId, t.TenantName AS TenantName, CAST(r.PlanID AS int) AS PlanId, p.PlanName AS PlanName, " +
        "CAST(r.Months AS int) AS Months, CAST(r.Amount AS decimal(18,2)) AS Amount, r.Status AS Status, r.SlipName AS SlipName, r.Note AS Note, r.AdminNote AS AdminNote, " +
        "r.CreateTime AS CreateTime, r.DecidedTime AS DecidedTime";
    private const string From = "FROM PaymentRequest r LEFT JOIN Tenant t ON t.TenantID = r.TenantID LEFT JOIN SubscriptionPlan p ON p.PlanID = r.PlanID";

    public async Task<IReadOnlyList<PaymentRequestItem>> GetMineAsync(CancellationToken ct = default)
    {
        var (tenant, _) = await WhoAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<PaymentRequestItem>("SELECT " + Cols + " " + From + " WHERE r.TenantID = {0} ORDER BY r.RequestID DESC", tenant).ToListAsync(ct);
    }

    public async Task SubmitAsync(int planId, int months, string note, string slipName, string slipType, byte[] slip, CancellationToken ct = default)
    {
        var (tenant, _) = await WhoAsync();
        if (!IPaymentService.MonthOptions.Contains(months)) throw new InvalidOperationException("จำนวนเดือนไม่ถูกต้อง");
        if (slip.Length == 0) throw new InvalidOperationException("กรุณาแนบสลิปการโอนเงิน");
        if (slip.Length > MaxSlipBytes) throw new InvalidOperationException("ไฟล์สลิปต้องไม่เกิน 2 MB");
        var type = (slipType ?? "").ToLowerInvariant();
        if (type != "image/jpeg" && type != "image/png" && type != "application/pdf") throw new InvalidOperationException("แนบสลิปได้เฉพาะไฟล์ JPG, PNG หรือ PDF");

        var plans = await _subscription.GetPlansAsync(ct);
        var plan = plans.FirstOrDefault(x => x.PlanId == planId && x.PriceMonth > 0) ?? throw new InvalidOperationException("ไม่พบแพ็กเกจที่เลือก");
        var amount = plan.PriceMonth * months;   // always computed here, never taken from the page

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if ((await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM PaymentRequest WHERE TenantID = {0} AND Status = 'Pending'", tenant).ToListAsync(ct)).First() > 0)
            throw new InvalidOperationException("มีรายการที่รออนุมัติอยู่แล้ว กรุณารอผลการตรวจสอบก่อน");
        await db.Database.ExecuteSqlRawAsync(
            "INSERT INTO PaymentRequest (TenantID, PlanID, Months, Amount, Status, SlipName, SlipType, SlipData, Note) VALUES ({0}, {1}, {2}, {3}, 'Pending', {4}, {5}, {6}, {7})",
            new object[] { tenant, planId, months, amount, slipName, type, slip, (note ?? "").Trim() }, ct);

        // tell the program owner a slip is waiting for approval
        var tname = (await db.Database.SqlQueryRaw<string>("SELECT TenantName AS Value FROM Tenant WHERE TenantID = {0}", tenant).ToListAsync(ct)).FirstOrDefault() ?? ("#" + tenant);
        Func<string?, string> e = s => System.Net.WebUtility.HtmlEncode(s ?? "");
        _email.Send(_email.AdminEmail, "[Sellflow] แจ้งโอนเงินรออนุมัติ: " + tname,
            $"<p>มีรายการแจ้งโอนเงินรออนุมัติ</p><ul><li>สมาชิก: {e(tname)} (#{tenant})</li><li>แพ็กเกจ: {e(plan.PlanName ?? "")} {months} เดือน</li><li>ยอดเงิน: {amount:N2} บาท</li></ul><p>ตรวจสอบสลิปได้ที่หน้าอนุมัติการชำระเงิน</p>");
    }

    private void RequireAdmin()
    {
        if (!IsPlatformAdmin) throw new UnauthorizedAccessException("เฉพาะผู้ดูแลระบบหลักเท่านั้น");
    }

    public async Task<IReadOnlyList<PaymentRequestItem>> GetAllAsync(string? status, CancellationToken ct = default)
    {
        RequireAdmin();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var where = string.IsNullOrEmpty(status) ? "" : " WHERE r.Status = {0}";
        var args = string.IsNullOrEmpty(status) ? Array.Empty<object>() : new object[] { status };
        return await db.Database.SqlQueryRaw<PaymentRequestItem>("SELECT TOP 200 " + Cols + " " + From + where + " ORDER BY r.RequestID DESC", args).ToListAsync(ct);
    }

    private sealed class SlipRow { public string? SlipType { get; set; } public byte[]? SlipData { get; set; } }

    public async Task<(string Type, byte[] Data)?> GetSlipAsync(int requestId, CancellationToken ct = default)
    {
        var (tenant, _) = await WhoAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<SlipRow>("SELECT r.SlipType AS SlipType, r.SlipData AS SlipData FROM PaymentRequest r WHERE r.RequestID = {0} AND (r.TenantID = {1} OR {2} = 1)", requestId, tenant, IsPlatformAdmin ? 1 : 0).ToListAsync(ct);
        var row = rows.FirstOrDefault();
        return row?.SlipData is null ? null : (row.SlipType ?? "image/jpeg", row.SlipData);
    }

    private sealed class SubRow { public int PlanId { get; set; } public DateTime? EndDate { get; set; } }

    public async Task ApproveAsync(int requestId, CancellationToken ct = default)
    {
        RequireAdmin();
        var (_, user) = await WhoAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var req = (await db.Database.SqlQueryRaw<PaymentRequestItem>("SELECT " + Cols + " " + From + " WHERE r.RequestID = {0}", requestId).ToListAsync(ct)).FirstOrDefault()
                ?? throw new InvalidOperationException("ไม่พบรายการ");
            if (req.Status != "Pending") throw new InvalidOperationException("รายการนี้ตัดสินไปแล้ว");

            var today = DateTime.Today;
            var cur = (await db.Database.SqlQueryRaw<SubRow>(
                "SELECT TOP 1 CAST(PlanID AS int) AS PlanId, EndDate AS EndDate FROM TenantSubscription WHERE TenantID = {0} AND Status = 'Active' ORDER BY SubscriptionID DESC", req.TenantId).ToListAsync(ct)).FirstOrDefault();

            // same plan still running: extend from its end date; a different plan (upgrade) or an expired one starts today
            var start = cur is not null && cur.PlanId == req.PlanId && cur.EndDate is not null && cur.EndDate.Value.Date >= today ? cur.EndDate.Value.Date : today;
            var end = start.AddMonths(req.Months);
            await db.Database.ExecuteSqlRawAsync("UPDATE TenantSubscription SET Status = 'Cancelled' WHERE TenantID = {0} AND Status = 'Active'", new object[] { req.TenantId }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO TenantSubscription (TenantID, PlanID, StartDate, EndDate, Status) VALUES ({0}, {1}, {2}, {3}, 'Active')",
                new object[] { req.TenantId, req.PlanId, today, end }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE PaymentRequest SET Status = 'Approved', DecidedTime = GETDATE(), DecidedBy = {1} WHERE RequestID = {0}", new object[] { requestId, user }, ct);
            await tr.CommitAsync(ct);

            // tell the applicant (the e-mail used to sign up) that the package is active
            var owner = (await db.Database.SqlQueryRaw<string>("SELECT OwnerEmail AS Value FROM Tenant WHERE TenantID = {0}", req.TenantId).ToListAsync(ct)).FirstOrDefault();
            Func<string?, string> e = s => System.Net.WebUtility.HtmlEncode(s ?? "");
            _email.Send(owner, "[Sellflow] อนุมัติแพ็กเกจเรียบร้อยแล้ว",
                $"<p>เรียน {e(req.TenantName ?? "ลูกค้า")}</p><p>ผู้ดูแลระบบอนุมัติการชำระเงินของคุณแล้ว แพ็กเกจ <b>{e(req.PlanName ?? "")}</b> ระยะเวลา {req.Months} เดือน เปิดใช้งานแล้ว</p><ul><li>เริ่มใช้งาน: {today:dd/MM/yyyy}</li><li>หมดอายุ: {end:dd/MM/yyyy}</li></ul><p>ขอบคุณที่ใช้ Sellflow</p>");
        }
        catch { await tr.RollbackAsync(ct); throw; }
    }

    public async Task RejectAsync(int requestId, string reason, CancellationToken ct = default)
    {
        RequireAdmin();
        var (_, user) = await WhoAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var n = await db.Database.ExecuteSqlRawAsync(
            "UPDATE PaymentRequest SET Status = 'Rejected', AdminNote = {1}, DecidedTime = GETDATE(), DecidedBy = {2} WHERE RequestID = {0} AND Status = 'Pending'",
            new object[] { requestId, (reason ?? "").Trim(), user }, ct);
        if (n == 0) throw new InvalidOperationException("รายการนี้ตัดสินไปแล้ว หรือไม่พบรายการ");
    }
}
