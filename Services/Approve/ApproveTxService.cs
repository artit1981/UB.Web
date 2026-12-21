using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Approve;

public sealed class ApproveTxRow
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public string? OrderType { get; set; }
    public string? OrderTable { get; set; }
    public string? OrderCode { get; set; }
    public string? OrderBy { get; set; }
    public DateTime? OrderDate { get; set; }
    public decimal OrderAmount { get; set; }
    public int ApproveType { get; set; }
    public string? Remark { get; set; }
    /// <summary>Selected by the approver: "" (leave), "Approve" or "NotApprove".</summary>
    public string Decision { get; set; } = "";
}

public interface IApproveTxService
{
    Task<IReadOnlyList<ApproveTxRow>> GetPendingAsync(CancellationToken ct = default);
    Task<int> SaveAsync(IEnumerable<ApproveTxRow> rows, CancellationToken ct = default);
}

/// <summary>
/// อนุมัติรายการ (legacy frmApproveTX / ApproveTX DAO / modApprove). Lists ApproveTX rows with status WaitApprove that the
/// current user may decide: type 1 (order approval) when the user is in approver list 1, type 2 (credit / minimum limit) when in
/// list 2 (type 2 rows above the user's ApproveAmount are refused). Approve → the document gets status Approve (Waiting for a
/// purchase order) unless it still waits for the other approval type; NotApprove → the document is released like a delete and
/// gets status NotApprove. Creating the ApproveTX rows (company approve flags / credit limit check on save) is not part of the web yet.
/// </summary>
public sealed class ApproveTxService : IApproveTxService
{
    private const string Route = "/approve-tx";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;
    private readonly IServiceProvider _sp;

    public ApproveTxService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth, IServiceProvider sp)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; _sp = sp; }

    private sealed class Row
    {
        public long Id { get; set; }
        public long OrderId { get; set; }
        public string? OrderType { get; set; }
        public string? OrderTable { get; set; }
        public string? OrderCode { get; set; }
        public string? OrderBy { get; set; }
        public DateTime? OrderDate { get; set; }
        public decimal OrderAmount { get; set; }
        public int ApproveType { get; set; }
        public string? Remark { get; set; }
    }
    private sealed class Amount { public decimal Value { get; set; } }
    private sealed class Id { public long Value { get; set; } }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync(Route) is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
    }

    private async Task<long> UserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        long.TryParse(s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value, out var id);
        return id;
    }

    /// <summary>Legacy VerifyApproveUser: is the user an order approver (type 1) / limit approver (type 2, with limit)?</summary>
    private async Task<(bool Order, bool Limit, decimal LimitAmount)> ApproverAsync(UBDbContext db, CancellationToken ct)
    {
        var uid = await UserIdAsync();
        var emp = (await db.Database.SqlQueryRaw<Id>("SELECT CAST(ISNULL(EmpID, 0) AS bigint) AS Value FROM Admin_User WHERE UserID = {0}", uid).ToListAsync(ct)).FirstOrDefault()?.Value ?? 0;
        if (emp <= 0) return (false, false, 0);
        var order = (await db.Database.SqlQueryRaw<Id>(
            "SELECT CAST(ApproveUserDtlID AS bigint) AS Value FROM ApproveUserDtl WHERE IsDelete = 0 AND IsCancel = 0 AND ApproveType = 1 AND EmpID = {0}", emp).ToListAsync(ct)).Count > 0;
        var limit = (await db.Database.SqlQueryRaw<Amount>(
            "SELECT CAST(ISNULL(ApproveAmount, 0) AS decimal(18,4)) AS Value FROM ApproveUserDtl WHERE IsDelete = 0 AND IsCancel = 0 AND ApproveType = 2 AND EmpID = {0} ORDER BY SEQ", emp).ToListAsync(ct)).FirstOrDefault();
        return (order, limit is not null, limit?.Value ?? 0);
    }

    public async Task<IReadOnlyList<ApproveTxRow>> GetPendingAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var (order, limit, _) = await ApproverAsync(db, ct);
        if (!order && !limit) return [];
        var typeFilter = order && limit ? "" : order ? " AND ApproveType = 1" : " AND ApproveType = 2";
        var rows = await db.Database.SqlQueryRaw<Row>(
            "SELECT CAST(ApproveTXID AS bigint) AS Id, CAST(ISNULL(OrderID, 0) AS bigint) AS OrderId, OrderType, OrderTable, OrderCode, OrderBy, OrderDate, " +
            "CAST(ISNULL(OrderAmount, 0) AS decimal(18,4)) AS OrderAmount, CAST(ISNULL(ApproveType, 0) AS int) AS ApproveType, Remark " +
            "FROM ApproveTX WHERE ApproveStatus = 'WaitApprove'" + typeFilter + " ORDER BY ApproveTXID").ToListAsync(ct);
        return rows.Select(r => new ApproveTxRow
        {
            Id = r.Id, OrderId = r.OrderId, OrderType = r.OrderType, OrderTable = r.OrderTable, OrderCode = r.OrderCode, OrderBy = r.OrderBy,
            OrderDate = r.OrderDate, OrderAmount = r.OrderAmount, ApproveType = r.ApproveType, Remark = r.Remark
        }).ToList();
    }

    private IQuotationService? DocService(string? table) => (table ?? "").Trim() switch
    {
        "Quotation" => _sp.GetService(typeof(IQuotationService)) as IQuotationService,
        "SellOrders" => _sp.GetService(typeof(ISalesOrderService)) as IQuotationService,
        "Reserve" => _sp.GetService(typeof(IReserveService)) as IQuotationService,
        "PurchaseOrder" => _sp.GetService(typeof(IPurchaseOrderService)) as IQuotationService,
        "Invoice" => _sp.GetService(typeof(IInvoiceService)) as IQuotationService,
        "InvoiceOnline" => _sp.GetService(typeof(IInvoiceOnlineService)) as IQuotationService,
        "InvoiceAbb" => _sp.GetService(typeof(IInvoiceAbbService)) as IQuotationService,
        "Shiping" => _sp.GetService(typeof(IShipingService)) as IQuotationService,
        "Borrow" => _sp.GetService(typeof(IBorrowService)) as IQuotationService,
        _ => null
    };

    public async Task<int> SaveAsync(IEnumerable<ApproveTxRow> rows, CancellationToken ct = default)
    {
        await RequireAsync();
        var picked = rows.Where(r => r.Decision is "Approve" or "NotApprove").ToList();
        if (picked.Count == 0) throw new InvalidOperationException("กรุณาเลือกรายการเพื่ออนุมัติ");
        var uid = await UserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var (order, limit, limitAmount) = await ApproverAsync(db, ct);
        foreach (var r in picked)
        {
            if (r.ApproveType == 1 ? !order : !limit) throw new InvalidOperationException($"คุณไม่มีสิทธิ์อนุมัติรายการ {r.OrderCode}");
            // legacy frmApproveTX.Save: limit approvals above the user's amount are refused (all or nothing)
            if (limitAmount < r.OrderAmount && r.ApproveType == 2)
                throw new InvalidOperationException($"อนุมัติรายการ {r.OrderCode} ไม่สำเร็จ เนื่องจากยอดเงินเกินวงเงินอนุมัติ");
        }
        var done = 0;
        foreach (var r in picked)
        {
            var still = (await db.Database.SqlQueryRaw<Id>("SELECT CAST(ApproveTXID AS bigint) AS Value FROM ApproveTX WHERE ApproveTXID = {0} AND ApproveStatus = 'WaitApprove'", r.Id).ToListAsync(ct)).Count > 0;
            if (!still) continue;   // already decided by someone else
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE ApproveTX SET Remark = {0}, ApproveStatus = {1}, ModifiedBy = {2}, ModifiedTime = {3} WHERE ApproveTXID = {4}",
                new object[] { (r.Remark ?? "").Trim(), r.Decision, uid, DateTime.Now, r.Id }, ct);
            // legacy IsMeetOtherTX: the document changes only when no approval of the other type is still waiting
            var other = (await db.Database.SqlQueryRaw<Id>(
                "SELECT CAST(ApproveTXID AS bigint) AS Value FROM ApproveTX WHERE ApproveStatus = 'WaitApprove' AND OrderTable = {0} AND OrderID = {1} AND ApproveType <> {2}",
                (r.OrderTable ?? "").Trim(), r.OrderId, r.ApproveType).ToListAsync(ct)).Count > 0;
            if (!other)
            {
                if (r.Decision == "Approve")
                {
                    var status = (r.OrderTable ?? "").Trim() == "PurchaseOrder" ? "Waiting" : "Approve";
                    await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = {0}, ModifiedBy = {1}, ModifiedTime = {2} WHERE OrderID = {3}", new object[] { status, uid, DateTime.Now, r.OrderId }, ct);
                }
                else
                {
                    var svc = DocService(r.OrderTable) ?? throw new InvalidOperationException($"ไม่รู้จักประเภทเอกสาร {r.OrderTable}");
                    await svc.NotApproveAsync(r.OrderId, ct);
                }
            }
            done++;
        }
        return done;
    }
}
