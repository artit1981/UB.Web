using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.SalesOrder;

/// <summary>
/// Sales order (legacy MasterType.SellOrders = 34) – same Orders/ProductList tables as the quotation.
/// NOTE: stock movement (legacy UpdateStock mode 1 / SN) is NOT done yet; it comes with the stock module.
/// </summary>
public sealed class SalesOrderService : QuotationService, ISalesOrderService
{
    protected override long TableId => 34;
    protected override string RefTable => "SellOrders";
    protected override string Route => "/sales-order";
    protected override string Label => "ใบสั่งขาย";
    protected override bool UsesQuotationDays => false;

    private const long QuotationTableId = 35;
    private const string QuotationRefTable = "Quotation";

    public SalesOrderService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    public override async Task<OrderHeader?> GetByIdAsync(long orderId, CancellationToken ct = default)
    {
        var o = await base.GetByIdAsync(orderId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var refs = await db.Database.SqlQueryRaw<SalesOrderRefRow>(
            "SELECT r.RefOrderID AS RefOrderId, o.OrderCode AS OrderCode FROM OrdersRef r INNER JOIN Orders o ON o.OrderID = r.RefOrderID " +
            "WHERE r.OrderID = {0} AND r.IsDelete = 0 AND o.IsDelete = 0 ORDER BY o.OrderCode", orderId).ToListAsync(ct);
        o.RefOrderIds = refs.Select(x => x.RefOrderId).ToList();
        o.RefOrderCodes = string.Join(", ", refs.Select(x => x.OrderCode));
        return o;
    }

    public async Task<OrderHeader?> BuildFromQuotationAsync(long quotationId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanAdd) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เพิ่ม{Label}");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var q = await db.OrderHeaders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderId == quotationId && x.TableId == QuotationTableId && (x.IsDelete ?? 0) == 0, ct);
        if (q is null) return null;
        if ((q.IsCancel ?? 0) == 1) throw new InvalidOperationException("ใบเสนอราคานี้ถูกยกเลิกแล้ว");
        if (q.OrderStatus == "Close") throw new InvalidOperationException("ใบเสนอราคานี้ถูกแปลงเป็นเอกสารอื่นแล้ว");

        var o = new OrderHeader
        {
            OrderDate = DateTime.Today, ShipingDate = q.ShipingDate, ExpireDate = q.ExpireDate ?? DateTime.Today,
            CustomerId = q.CustomerId, EmpId = q.EmpId, SaleOwnerId = q.SaleOwnerId, CreditRuleId = q.CreditRuleId, VatTypeId = q.VatTypeId,
            CurrencyId = q.CurrencyId, ExchangeRate = q.ExchangeRate, PO = q.PO, PayType = q.PayType, Institute = q.Institute,
            ShipingById = q.ShipingById, ShipingMethodeId = q.ShipingMethodeId, ShipingRuleId = q.ShipingRuleId, BillMedthodId = q.BillMedthodId,
            DiscountPercen = q.DiscountPercen, DiscountAmount = q.DiscountAmount, IsEditVat = q.IsEditVat, VatAmount = q.VatAmount,
            VatPercen = q.VatPercen, Total = q.Total, GrandTotal = q.GrandTotal, Remark = q.Remark, SendBy = q.SendBy,
            IsMass = q.IsMass, IsInActive = 0, IsCancel = 0, OrderStatus = "Open",
            RefOrderIds = new List<long> { q.OrderId }, RefOrderCodes = q.OrderCode
        };
        var lines = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == quotationId && x.RefTable == QuotationRefTable && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .OrderBy(x => x.Seq).ThenBy(x => x.ProductListId).ToListAsync(ct);
        foreach (var l in lines)
        {
            var code = l.ProductId > 0 ? await db.Products.AsNoTracking().Where(x => x.ProductId == l.ProductId).Select(x => x.ProductCode).FirstOrDefaultAsync(ct) : null;
            o.Lines.Add(new OrderLine
            {
                ProductListId = 0, ProductId = l.ProductId, ProductCode = code, ProductName = l.ProductName, ProductNameExt = l.ProductNameExt,
                UnitId = l.UnitId, UnitMainId = l.UnitMainId, RateUnit = l.RateUnit, AdjustUnit = l.AdjustUnit, Units = l.Units,
                Price = l.Price, Discount = l.Discount, Total = l.Total, Remark = l.Remark, IsDelete = 0
            });
        }
        return o;
    }

    protected override async Task OnSavedAsync(OrderHeader order, bool isNew, CancellationToken ct)
    {
        if (!isNew || order.RefOrderIds.Count == 0) return;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        foreach (var refId in order.RefOrderIds.Distinct())
        {
            await db.Database.ExecuteSqlRawAsync("INSERT INTO OrdersRef (OrderID, RefOrderID, IsDelete) VALUES ({0}, {1}, 0)", new object[] { order.OrderId, refId }, ct);
            // legacy UpdateRefOrderStatus: the source document is closed once it has been converted
            await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = 'Close' WHERE OrderID = {0}", new object[] { refId }, ct);
        }
    }

    public override async Task DeleteAsync(long orderId, CancellationToken ct = default)
    {
        await base.DeleteAsync(orderId, ct);
        // legacy: deleting the converted document re-opens its source documents
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlRawAsync(
            "UPDATE Orders SET OrderStatus = 'Open' WHERE IsCancel = 0 AND OrderID IN (SELECT RefOrderID FROM OrdersRef WHERE OrderID = {0} AND IsDelete = 0)", new object[] { orderId }, ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM OrdersRef WHERE OrderID = {0}", new object[] { orderId }, ct);
    }

}

internal sealed class SalesOrderRefRow { public long RefOrderId { get; set; } public string? OrderCode { get; set; } }
