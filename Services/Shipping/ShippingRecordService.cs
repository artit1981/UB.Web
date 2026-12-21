using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.Shipping;

public sealed class ShippingRecordRow
{
    /// <summary>1 = sales document (table Orders), 2 = manual job (table ShippingRec2).</summary>
    public int ShippingType { get; set; }
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime? OrderDate { get; set; }
    public string CustomerCode { get; set; } = "";
    public string Customer { get; set; } = "";
    public string OrderStatus { get; set; } = "";
    public decimal GrandTotal { get; set; }
    public string ReceiptCode { get; set; } = "";
    public string BillCode { get; set; } = "";
    public string EmpName { get; set; } = "";
    public DateTime? AssignDate { get; set; }
    public string ShippingPeriod { get; set; } = "";
    public string ShippingMethod { get; set; } = "";
    public string ShippingEmp { get; set; } = "";
    public string ShippingStatus { get; set; } = "";
    public string ShippingRemark { get; set; } = "";
    public bool Selected { get; set; }
    /// <summary>Notification lists only: which screen the row comes from.</summary>
    public string ShippingGroup { get; set; } = "";
}

public sealed class ShippingSummaryRow
{
    public string ShippingEmp { get; set; } = "";
    public int SuccessCount { get; set; }
    public int NotSuccessCount { get; set; }
    public int SomeCount { get; set; }
    public int InProcessCount { get; set; }
}

public sealed class ShippingAssign
{
    public string Period { get; set; } = "";
    public string Method { get; set; } = "";
    public string Status { get; set; } = "";
    public string? Remark { get; set; }
    public long ShippingEmpId { get; set; }
    public DateTime AssignDate { get; set; } = DateTime.Today;
}

public interface IShippingRecordService
{
    /// <summary>notify: 0 = all, 1 = not yet assigned, 2 = assigned but failed (legacy notification filters).</summary>
    Task<IReadOnlyList<ShippingRecordRow>> GetAsync(DateTime from, DateTime to, int notify = 0, CancellationToken ct = default);
    /// <summary>Notification list (legacy frmMain.ShowNotAssign / ShowNotSuccess): this year until today, both sources, with the source screen name. Also records the open time in NotifiLog.</summary>
    Task<IReadOnlyList<ShippingRecordRow>> GetNotifyAsync(int notify, CancellationToken ct = default);
    Task<IReadOnlyList<ShippingSummaryRow>> GetSummaryAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetShipperOptionsAsync(CancellationToken ct = default);
    Task<int> AssignAsync(IEnumerable<ShippingRecordRow> rows, ShippingAssign a, CancellationToken ct = default);

    // ---- ShippingRec2: manual delivery jobs (menu "เพิ่มงานส่งของ", route /shipping-record2) ----
    Task<IReadOnlyList<ShippingRecordRow>> GetJobsAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<IReadOnlyList<ShippingSummaryRow>> GetJobSummaryAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default);
    Task<ShippingJob?> GetJobAsync(long id, CancellationToken ct = default);
    Task<long> SaveJobAsync(ShippingJob job, CancellationToken ct = default);
    Task<int> AssignJobsAsync(IEnumerable<ShippingRecordRow> rows, ShippingAssign a, CancellationToken ct = default);
}

public sealed class ShippingJob
{
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime OrderDate { get; set; } = DateTime.Today;
    public string CusName { get; set; } = "";
    public decimal GrandTotal { get; set; }
    public string ReceiptCode { get; set; } = "";
    public string BillCode { get; set; } = "";
    public long EmpId { get; set; }
    public string? Remark { get; set; }
    // read-only on the edit screen (shown in the legacy "การบันทึกส่งของ" group)
    public string ShippingEmp { get; set; } = "";
    public string ShippingPeriod { get; set; } = "";
    public string ShippingMethod { get; set; } = "";
    public string ShippingStatus { get; set; } = "";
    public DateTime? AssignDate { get; set; }
}

/// <summary>
/// การบันทึกส่งของ (legacy frmShippingRecordMain / frmShippingRecordDTL): delivery assignments for sales documents (Orders with IsMass = 1)
/// and manual jobs (ShippingRec2). The user ticks rows and assigns a shipper, period, work type and status.
/// </summary>
public sealed class ShippingRecordService : IShippingRecordService
{
    private const string Route = "/shipping-record";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public ShippingRecordService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private const string JobRoute = "/shipping-record2";
    private async Task<MenuItemModel> RequireAsync()
        => await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    private async Task<MenuItemModel> RequireJobAsync()
        => await _permission.GetAsync(JobRoute) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");

    private sealed class Row
    {
        public long OrderId { get; set; }
        public string? OrderCode { get; set; }
        public DateTime? OrderDate { get; set; }
        public string? CustomerCode { get; set; }
        public string? Customer { get; set; }
        public string? OrderStatus { get; set; }
        public decimal GrandTotal { get; set; }
        public string? ReceiptCode { get; set; }
        public string? BillCode { get; set; }
        public string? EmpName { get; set; }
        public DateTime? AssignDate { get; set; }
        public string? ShippingPeriod { get; set; }
        public string? ShippingMethod { get; set; }
        public string? ShippingEmp { get; set; }
        public string? ShippingStatus { get; set; }
        public string? ShippingRemark { get; set; }
    }
    private sealed class SumRow { public string? ShippingEmp { get; set; } public int SuccessCount { get; set; } public int NotSuccessCount { get; set; } public int SomeCount { get; set; } public int InProcessCount { get; set; } }
    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class UserRow { public long Priv { get; set; } public long Emp { get; set; } }

    private const string Person = "Title + Firstname + ' ' + LastName";

    public async Task<IReadOnlyList<ShippingRecordRow>> GetAsync(DateTime from, DateTime to, int notify = 0, CancellationToken ct = default)
    {
        await RequireAsync();
        return await QueryAsync(from, to, notify, ct);
    }

    private const string NotAssignRoute = "/noti-not-assign";
    private const string NotSuccessRoute = "/noti-not-success";

    public async Task<IReadOnlyList<ShippingRecordRow>> GetNotifyAsync(int notify, CancellationToken ct = default)
    {
        var route = notify == 1 ? NotAssignRoute : NotSuccessRoute;
        _ = await _permission.GetAsync(route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        var uid = await UserIdAsync();
        await using (var db = await _dbFactory.CreateDbContextAsync(ct))
        {
            // legacy ActivityDAO.SaveActivityLog: one NotifiLog row per user and menu, LogTime = last time the list was opened
            var menuId = notify == 1 ? 119 : 120;
            var n = await db.Database.ExecuteSqlRawAsync("UPDATE NotifiLog SET LogTime = {0} WHERE UserID = {1} AND MenuID = {2}", new object[] { DateTime.Now, uid, menuId }, ct);
            if (n == 0)
                await db.Database.ExecuteSqlRawAsync("INSERT INTO NotifiLog (UserID, MenuID, LogTime, Remark) VALUES ({0}, {1}, {2}, '')", new object[] { uid, menuId, DateTime.Now }, ct);
        }
        var all = await QueryAsync(new DateTime(DateTime.Today.Year, 1, 1), DateTime.Today, notify, ct);
        foreach (var r in all) r.ShippingGroup = r.ShippingType == 1 ? "บันทึกส่งของ" : "เพิ่มงานส่งของ";
        return all;
    }

    private async Task<IReadOnlyList<ShippingRecordRow>> QueryAsync(DateTime from, DateTime to, int notify, CancellationToken ct)
    {
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var me = (await db.Database.SqlQueryRaw<UserRow>("SELECT CAST(ISNULL(PrivilegeID, 0) AS bigint) AS Priv, CAST(ISNULL(EmpID, 0) AS bigint) AS Emp FROM Admin_User WHERE UserID = {0}", uid).ToListAsync(ct)).FirstOrDefault();
        var own = notify > 0 && me is not null && me.Priv > 1;   // legacy: non-admin sees only their own documents in the notification lists

        var f = from.Date; var t = to.Date;
        var sql1 =
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, o.OrderCode, o.OrderDate, c.CustomerCode, " +
            "CASE WHEN c.CompanyName <> '' THEN c.CompanyName ELSE c.Title + c.Firstname + ' ' + c.LastName END AS Customer, o.OrderStatus, " +
            "CAST(ISNULL(o.GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, rc.OrderCode AS ReceiptCode, b.OrderCode AS BillCode, " +
            "e.Title + e.Firstname + ' ' + e.LastName AS EmpName, o.AssignDate, o.ShippingPeriod, o.ShippingMethod, " +
            "se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, o.ShippingStatus, o.ShippingRemark " +
            "FROM Orders o LEFT OUTER JOIN Customer c ON o.CustomerID = c.CustomerID LEFT OUTER JOIN Employee e ON o.EmpID = e.EmpID " +
            "LEFT OUTER JOIN Employee se ON o.ShippingEmpID = se.EmpID " +
            "LEFT OUTER JOIN Orders rc ON o.RefReceiptID = rc.OrderID AND rc.IsDelete = 0 AND rc.TableID IN (56, 77) " +
            "LEFT OUTER JOIN Orders b ON o.RefBillID = b.OrderID AND b.IsDelete = 0 AND b.TableID = 44 " +
            "WHERE o.IsDelete = 0 AND o.IsCancel = 0 AND o.IsMass = 1 AND o.OrderDate BETWEEN {0} AND {1}" +
            (notify == 1 ? " AND o.ShippingEmpID IS NULL" : notify == 2 ? " AND o.ShippingEmpID > 0 AND o.ShippingStatus = N'ไม่สำเร็จ'" : "") +
            (own ? " AND o.EmpID = " + me!.Emp : "") + " ORDER BY o.OrderCode, o.OrderDate";
        var rows1 = await db.Database.SqlQueryRaw<Row>(sql1, f, t).ToListAsync(ct);

        var sql2 =
            "SELECT CAST(s.OrderID AS bigint) AS OrderId, s.OrderCode, s.OrderDate, '' AS CustomerCode, s.CusName AS Customer, '' AS OrderStatus, " +
            "CAST(ISNULL(s.GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, s.ReceiptCode, s.BillCode, e.Title + e.Firstname + ' ' + e.LastName AS EmpName, s.AssignDate, " +
            "s.ShippingPeriod, s.ShippingMethod, se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, s.ShippingStatus, s.ShippingRemark " +
            "FROM ShippingRec2 s LEFT OUTER JOIN Employee e ON s.EmpID = e.EmpID LEFT OUTER JOIN Employee se ON s.ShippingEmpID = se.EmpID " +
            "WHERE s.OrderDate BETWEEN {0} AND {1}" +
            (notify == 1 ? " AND (s.ShippingEmpID IS NULL OR s.ShippingEmpID = 0)" : notify == 2 ? " AND s.ShippingEmpID > 0 AND s.ShippingStatus = N'ไม่สำเร็จ'" : "") +
            (own ? " AND s.EmpID = " + me!.Emp : "") + " ORDER BY s.OrderID";
        var rows2 = await db.Database.SqlQueryRaw<Row>(sql2, f, t).ToListAsync(ct);

        return rows1.Select(r => Map(r, 1)).Concat(rows2.Select(r => Map(r, 2))).OrderBy(r => r.OrderDate).ToList();
    }

    private static ShippingRecordRow Map(Row r, int type) => new()
    {
        ShippingType = type, OrderId = r.OrderId, OrderCode = (r.OrderCode ?? "").Trim(), OrderDate = r.OrderDate, CustomerCode = (r.CustomerCode ?? "").Trim(),
        Customer = (r.Customer ?? "").Trim(), OrderStatus = (r.OrderStatus ?? "").Trim(), GrandTotal = r.GrandTotal, ReceiptCode = (r.ReceiptCode ?? "").Trim(),
        BillCode = (r.BillCode ?? "").Trim(), EmpName = (r.EmpName ?? "").Trim(), AssignDate = r.AssignDate, ShippingPeriod = (r.ShippingPeriod ?? "").Trim(),
        ShippingMethod = (r.ShippingMethod ?? "").Trim(), ShippingEmp = (r.ShippingEmp ?? "").Trim(), ShippingStatus = (r.ShippingStatus ?? "").Trim(),
        ShippingRemark = (r.ShippingRemark ?? "").Trim()
    };

    public async Task<IReadOnlyList<ShippingSummaryRow>> GetSummaryAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<SumRow>(
            "SELECT ShippingEmp, CAST(SUM(SuccessCount) AS int) AS SuccessCount, CAST(SUM(NotSuccessCount) AS int) AS NotSuccessCount, CAST(SUM(SomeCount) AS int) AS SomeCount, CAST(SUM(InProcessCount) AS int) AS InProcessCount FROM (" +
            "SELECT se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, " +
            "CASE WHEN o.ShippingStatus = N'สำเร็จ' THEN 1 ELSE 0 END AS SuccessCount, CASE WHEN o.ShippingStatus = N'ไม่สำเร็จ' THEN 1 ELSE 0 END AS NotSuccessCount, " +
            "CASE WHEN o.ShippingStatus = N'สำเร็จบางส่วน' THEN 1 ELSE 0 END AS SomeCount, CASE WHEN o.ShippingStatus = N'กำลังดำเนินการ' THEN 1 ELSE 0 END AS InProcessCount " +
            "FROM Orders o LEFT OUTER JOIN Employee se ON o.ShippingEmpID = se.EmpID WHERE o.IsDelete = 0 AND o.IsCancel = 0 AND o.ShippingEmpID > 0 AND o.OrderDate BETWEEN {0} AND {1}) tmp " +
            "GROUP BY ShippingEmp ORDER BY ShippingEmp", from.Date, to.Date).ToListAsync(ct);
        return rows.Select(r => new ShippingSummaryRow { ShippingEmp = (r.ShippingEmp ?? "").Trim(), SuccessCount = r.SuccessCount, NotSuccessCount = r.NotSuccessCount, SomeCount = r.SomeCount, InProcessCount = r.InProcessCount }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetShipperOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(EmpID AS bigint) AS Id, " + Person + " AS Text FROM Employee WHERE IsDelete = 0 AND IsInActive = 0 AND PositionID = 1 ORDER BY Firstname").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<int> AssignAsync(IEnumerable<ShippingRecordRow> rows, ShippingAssign a, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        if (a.ShippingEmpId <= 0) throw new InvalidOperationException("กรุณาระบุผู้ส่ง");
        var picked = rows.Where(r => r.Selected).ToList();
        if (picked.Count == 0) throw new InvalidOperationException("กรุณาเลือกรายการ");
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in picked)
        {
            var table = r.ShippingType == 1 ? "Orders" : "ShippingRec2";
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE " + table + " SET ShippingPeriod = {0}, ShippingMethod = {1}, ShippingStatus = {2}, ShippingRemark = {3}, ShippingEmpID = {4}, AssignEmpID = {5}, AssignDate = {6} WHERE OrderID = {7}",
                new object[] { a.Period, a.Method, a.Status, a.Remark?.Trim() ?? "", a.ShippingEmpId, uid, a.AssignDate.Date, r.OrderId }, ct);
        }
        await tx.CommitAsync(ct);
        return picked.Count;
    }

    // ---------------- ShippingRec2 ----------------
    private sealed class JobRow
    {
        public long OrderId { get; set; } public string? OrderCode { get; set; } public DateTime? OrderDate { get; set; } public string? CusName { get; set; }
        public decimal GrandTotal { get; set; } public string? ReceiptCode { get; set; } public string? BillCode { get; set; } public long EmpId { get; set; } public string? Remark { get; set; }
        public string? ShippingEmp { get; set; } public string? ShippingPeriod { get; set; } public string? ShippingMethod { get; set; } public string? ShippingStatus { get; set; } public DateTime? AssignDate { get; set; }
    }

    public async Task<IReadOnlyList<ShippingRecordRow>> GetJobsAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        await RequireJobAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(s.OrderID AS bigint) AS OrderId, s.OrderCode, s.OrderDate, '' AS CustomerCode, s.CusName AS Customer, '' AS OrderStatus, " +
            "CAST(ISNULL(s.GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, s.ReceiptCode, s.BillCode, e.Title + e.Firstname + ' ' + e.LastName AS EmpName, s.AssignDate, " +
            "s.ShippingPeriod, s.ShippingMethod, se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, s.ShippingStatus, s.ShippingRemark " +
            "FROM ShippingRec2 s LEFT OUTER JOIN Employee e ON s.EmpID = e.EmpID LEFT OUTER JOIN Employee se ON s.ShippingEmpID = se.EmpID " +
            "WHERE s.OrderDate BETWEEN {0} AND {1} ORDER BY s.OrderID", from.Date, to.Date).ToListAsync(ct);
        return rows.Select(r => Map(r, 2)).ToList();
    }

    public async Task<IReadOnlyList<ShippingSummaryRow>> GetJobSummaryAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        await RequireJobAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<SumRow>(
            "SELECT ShippingEmp, CAST(SUM(SuccessCount) AS int) AS SuccessCount, CAST(SUM(NotSuccessCount) AS int) AS NotSuccessCount, CAST(SUM(SomeCount) AS int) AS SomeCount, CAST(SUM(InProcessCount) AS int) AS InProcessCount FROM (" +
            "SELECT se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, " +
            "CASE WHEN o.ShippingStatus = N'สำเร็จ' THEN 1 ELSE 0 END AS SuccessCount, CASE WHEN o.ShippingStatus = N'ไม่สำเร็จ' THEN 1 ELSE 0 END AS NotSuccessCount, " +
            "CASE WHEN o.ShippingStatus = N'สำเร็จบางส่วน' THEN 1 ELSE 0 END AS SomeCount, CASE WHEN o.ShippingStatus = N'กำลังดำเนินการ' THEN 1 ELSE 0 END AS InProcessCount " +
            "FROM ShippingRec2 o LEFT OUTER JOIN Employee se ON o.ShippingEmpID = se.EmpID WHERE o.ShippingEmpID > 0 AND o.OrderDate BETWEEN {0} AND {1}) tmp " +
            "GROUP BY ShippingEmp ORDER BY ShippingEmp", from.Date, to.Date).ToListAsync(ct);
        return rows.Select(r => new ShippingSummaryRow { ShippingEmp = (r.ShippingEmp ?? "").Trim(), SuccessCount = r.SuccessCount, NotSuccessCount = r.NotSuccessCount, SomeCount = r.SomeCount, InProcessCount = r.InProcessCount }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetEmployeeOptionsAsync(CancellationToken ct = default)
    {
        await RequireJobAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(EmpID AS bigint) AS Id, " + Person + " AS Text FROM Employee WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY Firstname").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    public async Task<ShippingJob?> GetJobAsync(long id, CancellationToken ct = default)
    {
        await RequireJobAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var r = (await db.Database.SqlQueryRaw<JobRow>(
            "SELECT CAST(s.OrderID AS bigint) AS OrderId, s.OrderCode, s.OrderDate, s.CusName, CAST(ISNULL(s.GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, s.ReceiptCode, s.BillCode, " +
            "CAST(ISNULL(s.EmpID, 0) AS bigint) AS EmpId, s.Remark, se.Title + se.Firstname + ' ' + se.LastName AS ShippingEmp, s.ShippingPeriod, s.ShippingMethod, s.ShippingStatus, s.AssignDate " +
            "FROM ShippingRec2 s LEFT OUTER JOIN Employee se ON s.ShippingEmpID = se.EmpID WHERE s.OrderID = {0}", id).ToListAsync(ct)).FirstOrDefault();
        if (r is null) return null;
        return new ShippingJob
        {
            OrderId = r.OrderId, OrderCode = (r.OrderCode ?? "").Trim(), OrderDate = r.OrderDate ?? DateTime.Today, CusName = r.CusName ?? "", GrandTotal = r.GrandTotal,
            ReceiptCode = r.ReceiptCode ?? "", BillCode = r.BillCode ?? "", EmpId = r.EmpId, Remark = r.Remark, ShippingEmp = (r.ShippingEmp ?? "").Trim(),
            ShippingPeriod = r.ShippingPeriod ?? "", ShippingMethod = r.ShippingMethod ?? "", ShippingStatus = r.ShippingStatus ?? "", AssignDate = r.AssignDate
        };
    }

    // legacy frmShipping2AddDTL: new rows get empty shipping fields, AssignEmpID = user, AssignDate = now (the legacy edit also blanked the shipping fields; here edit keeps them)
    public async Task<long> SaveJobAsync(ShippingJob j, CancellationToken ct = default)
    {
        var p = await RequireJobAsync();
        var isNew = j.OrderId == 0;
        if (isNew ? !p.CanAdd : !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        if (isNew)
        {
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO ShippingRec2 (OrderID, OrderCode, OrderDate, CusName, GrandTotal, ReceiptCode, BillCode, EmpID, Remark, ShippingPeriod, ShippingMethod, ShippingStatus, ShippingRemark, ShippingEmpID, AssignEmpID, AssignDate) " +
                "SELECT ISNULL(MAX(OrderID), 0) + 1, {0}, {1}, {2}, {3}, {4}, {5}, {6}, {7}, '', '', '', '', 0, {8}, {9} FROM ShippingRec2",
                new object[] { j.OrderCode.Trim(), j.OrderDate.Date, j.CusName.Trim(), j.GrandTotal, j.ReceiptCode.Trim(), j.BillCode.Trim(), j.EmpId, j.Remark?.Trim() ?? "", uid, DateTime.Now }, ct);
            return (await db.Database.SqlQueryRaw<OptRow>("SELECT CAST(MAX(OrderID) AS bigint) AS Id, '' AS Text FROM ShippingRec2").ToListAsync(ct)).First().Id;
        }
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE ShippingRec2 SET OrderCode = {0}, OrderDate = {1}, CusName = {2}, GrandTotal = {3}, ReceiptCode = {4}, BillCode = {5}, EmpID = {6}, Remark = {7} WHERE OrderID = {8}",
            new object[] { j.OrderCode.Trim(), j.OrderDate.Date, j.CusName.Trim(), j.GrandTotal, j.ReceiptCode.Trim(), j.BillCode.Trim(), j.EmpId, j.Remark?.Trim() ?? "", j.OrderId }, ct);
        return j.OrderId;
    }

    public async Task<int> AssignJobsAsync(IEnumerable<ShippingRecordRow> rows, ShippingAssign a, CancellationToken ct = default)
    {
        var p = await RequireJobAsync();
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        if (a.ShippingEmpId <= 0) throw new InvalidOperationException("กรุณาระบุผู้ส่ง");
        var picked = rows.Where(r => r.Selected).ToList();
        if (picked.Count == 0) throw new InvalidOperationException("กรุณาเลือกรายการ");
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in picked)
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE ShippingRec2 SET ShippingPeriod = {0}, ShippingMethod = {1}, ShippingStatus = {2}, ShippingRemark = {3}, ShippingEmpID = {4}, AssignEmpID = {5}, AssignDate = {6} WHERE OrderID = {7}",
                new object[] { a.Period, a.Method, a.Status, a.Remark?.Trim() ?? "", a.ShippingEmpId, uid, a.AssignDate.Date, r.OrderId }, ct);
        await tx.CommitAsync(ct);
        return picked.Count;
    }

    private async Task<long> UserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        long.TryParse(s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value, out var id);
        return id;
    }
}
