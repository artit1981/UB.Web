using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Billing;

/// <summary>
/// Bill / ใบวางบิล (legacy MasterType.Bill = 44). Same Orders header as the other documents, but its lines are
/// the documents being billed (table OrdersDetail) instead of products. Billing a document sets Orders.RefBillID and
/// status "Billed"; deleting the bill releases them again (legacy modOrder.UpdateOrderByBill).
/// </summary>
public sealed class BillService : QuotationService, IBillService
{
    protected override long TableId => 44;
    protected override string RefTable => "Bill";
    protected override string Route => "/bill";
    protected override string Label => "ใบวางบิล";
    protected override bool UsesQuotationDays => false;

    // documents that can be put on a bill (legacy frmFindOrder order types); credit notes are billed as negative amounts
    private static readonly long[] CreditNoteTables = { 55, 62 };
    private static string TypeName(long tableId) => tableId switch
    {
        39 => "ใบกำกับภาษี", 41 => "ใบส่งของ", 54 => "ใบเพิ่มหนี้", 55 => "ใบลดหนี้", _ => "เอกสาร"
    };

    public BillService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    public override async Task<OrderHeader?> GetByIdAsync(long orderId, CancellationToken ct = default)
    {
        var o = await base.GetByIdAsync(orderId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        o.BillLines = await db.BillLines.AsNoTracking().Where(x => x.BillId == orderId && x.IsDelete == 0).OrderBy(x => x.Id).ToListAsync(ct);
        return o;
    }

    public async Task<IReadOnlyList<BillLine>> FindBillableAsync(long customerId, DateTime from, DateTime to, long tableId, CancellationToken ct = default)
    {
        await RequireAsync();
        if (customerId <= 0) return [];
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var d1 = from.Date; var d2 = to.Date;
        var rows = await (from o in db.OrderHeaders.AsNoTracking()
                          where o.TableId == tableId && (o.IsDelete ?? 0) == 0 && (o.IsCancel ?? 0) == 0 && (o.IsInActive ?? 0) == 0
                                && o.CustomerId == customerId && (o.RefBillId ?? 0) == 0
                                && (o.OrderStatus == "Open" || o.OrderStatus == "Approve")
                                && o.OrderDate >= d1 && o.OrderDate <= d2
                          join e in db.Employees.AsNoTracking() on o.EmpId equals (long?)e.EmpId into ej
                          from e in ej.DefaultIfEmpty()
                          orderby o.OrderCode
                          select new { o, Emp = e == null ? "" : ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")) }).ToListAsync(ct);
        var sign = CreditNoteTables.Contains(tableId) ? -1m : 1m;
        return rows.Select(x => new BillLine
        {
            TableId = tableId, OrderId = x.o.OrderId, OrderCode = x.o.OrderCode, OrderDate = x.o.OrderDate,
            EmpName = x.Emp.Trim(), CusName = "", GrandTotal = (x.o.GrandTotal ?? 0) * sign, BillTotal = (x.o.GrandTotal ?? 0) * sign,
            BillType = TypeName(tableId), Remark = ""
        }).ToList();
    }

    public async Task<long> SaveBillAsync(OrderHeader c, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        var isNew = c.OrderId == 0;
        if (isNew && !p.CanAdd) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เพิ่ม{Label}");
        if (!isNew && !p.CanEdit) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์แก้ไข{Label}");
        var uid = await CurrentUserIdAsync();
        if (uid <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");

        var code = c.OrderCode?.Trim() ?? "";
        if (code == "") throw new InvalidOperationException("กรุณาระบุเลขที่เอกสาร");
        if (c.CustomerId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุลูกค้า");
        var lines = c.BillLines.Where(l => l.IsDelete == 0 && l.OrderId > 0).ToList();
        if (isNew && lines.Count == 0) throw new InvalidOperationException("กรุณาเลือกเอกสารที่ต้องการวางบิลอย่างน้อย 1 รายการ");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        if (await db.OrderHeaders.AnyAsync(x => x.TableId == TableId && x.OrderId != c.OrderId && x.OrderCode == code
                && (x.IsCancel ?? 0) == 0 && (x.IsDelete ?? 0) == 0, ct))
            throw new InvalidOperationException("เลขที่เอกสารซ้ำ");

        if (isNew)
        {
            // a document may only be on one bill
            foreach (var l in lines)
                if (await db.OrderHeaders.AnyAsync(x => x.OrderId == l.OrderId && (x.RefBillId ?? 0) != 0, ct))
                    throw new InvalidOperationException($"เอกสาร {l.OrderCode} ถูกวางบิลแล้ว");
            c.Total = lines.Sum(x => x.BillTotal);
        }
        var rate = c.ExchangeRate is > 0 ? c.ExchangeRate.Value : 1m;
        var total = isNew ? c.Total.GetValueOrDefault() : c.Total.GetValueOrDefault();
        var disc = Math.Min(c.DiscountAmount.GetValueOrDefault(), Math.Max(total, 0));
        c.DiscountAmount = disc;
        c.DiscountPercen = total == 0 ? 0 : Math.Round(disc * 100 / total, 2);
        c.GrandTotal = Math.Round((total - disc - c.TaxTotal.GetValueOrDefault()) * rate, 2);

        var now = DateTime.Now;
        OrderHeader e;
        if (isNew)
        {
            e = new OrderHeader
            {
                OrderId = (await db.OrderHeaders.MaxAsync(x => (long?)x.OrderId, ct) ?? 0) + 1,
                TableId = TableId, CreateBy = uid, CreateTime = now, IsDelete = 0,
                OrderStatus = "Open", OrderStatus2 = "", MakePOStatus = "", RefBillId = 0, RefReceiptId = 0, AgencyId = 0,
                TaxCanYes = "N", TaxCondition = "", TaxNumber = "", TaxRemark = "", TaxSection = "", TaxType = "",
                TaxMonthYear = c.OrderDate ?? now.Date, InvoiceSuplierId = "", Institute = "", StockType = "",
                ClaimRemark = "", ClaimResult = "", IsSumStock = 0, IsMakePO = 0, PayTotal = 0, PledgeTotal = 0, IsMass = 0,
                QuotationDays = 0, VatTypeId = 0, VatPercen = 0, VatAmount = 0, IsEditVat = 0, ShipingById = 0, ShipingMethodeId = 0,
                ShipingRuleId = 0, CreditRuleId = 0, SaleOwnerId = 0, QuotationRemarkId = 0, CampaignId = 0, IsNotPass = 0, SendBy = "", PO = ""
            };
            db.OrderHeaders.Add(e);
        }
        else
        {
            e = await db.OrderHeaders.FirstOrDefaultAsync(x => x.OrderId == c.OrderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct)
                ?? throw new InvalidOperationException($"ไม่พบ{Label}ที่ต้องการแก้ไข");
            e.ModifiedBy = uid; e.ModifiedTime = now;
        }
        e.OrderCode = code;
        e.OrderDate = c.OrderDate ?? now.Date;
        e.ShipingDate = e.OrderDate;
        e.ExpireDate = c.ExpireDate ?? e.OrderDate;                       // วันนัดชำระ
        e.CustomerId = c.CustomerId; e.EmpId = c.EmpId.GetValueOrDefault() > 0 ? c.EmpId : uid;
        e.BillMedthodId = c.BillMedthodId.GetValueOrDefault();
        e.CurrencyId = c.CurrencyId.GetValueOrDefault(); e.ExchangeRate = rate;
        e.PayType = c.PayType ?? ""; e.Remark = c.Remark?.Trim() ?? "";
        e.TaxTotal = c.TaxTotal.GetValueOrDefault();
        e.Total = isNew ? c.Total : e.Total ?? c.Total;
        e.DiscountPercen = c.DiscountPercen; e.DiscountAmount = c.DiscountAmount; e.GrandTotal = c.GrandTotal;
        e.IsInActive = c.IsInActive.GetValueOrDefault();

        var wasCancel = (e.IsCancel ?? 0) == 1; var nowCancel = (c.IsCancel ?? 0) == 1;
        e.CancelRemark = c.CancelRemark?.Trim() ?? "";
        if (nowCancel && !wasCancel) { e.OrderStatus2 = e.OrderStatus; e.OrderStatus = "Cancel"; }
        else if (!nowCancel && wasCancel) e.OrderStatus = string.IsNullOrEmpty(e.OrderStatus2) || e.OrderStatus2 == "Cancel" ? "Open" : e.OrderStatus2;
        e.IsCancel = nowCancel ? 1 : 0;
        await db.SaveChangesAsync(ct);

        if (isNew)
        {
            var nextId = (await db.BillLines.MaxAsync(x => (long?)x.Id, ct) ?? 0) + 1;
            foreach (var l in lines)
            {
                db.BillLines.Add(new BillLine
                {
                    Id = nextId++, BillId = e.OrderId, TableId = l.TableId, OrderId = l.OrderId, OrderCode = l.OrderCode, OrderDate = l.OrderDate,
                    CusName = l.CusName ?? "", EmpName = l.EmpName ?? "", GrandTotal = l.GrandTotal, BillTotal = l.BillTotal,
                    Remark = l.Remark?.Trim() ?? "", BillType = l.BillType ?? "", IsDelete = 0
                });
                await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefBillID = {0}, OrderStatus = 'Billed' WHERE OrderID = {1}", new object[] { e.OrderId, l.OrderId }, ct);
            }
            await db.SaveChangesAsync(ct);
        }
        await tr.CommitAsync(ct);
        c.OrderId = e.OrderId;
        await _notes.SaveAsync(RefTable, e.OrderId, c.Notes, ct);
        return e.OrderId;
    }

    public override async Task DeleteAsync(long orderId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanDelete) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์ลบ{Label}");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        var e = await db.OrderHeaders.FirstOrDefaultAsync(x => x.OrderId == orderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct);
        if (e is null) return;
        // a bill already paid by a receipt cannot be removed
        if (await db.OrderHeaders.AnyAsync(x => x.RefBillId == orderId && (x.RefReceiptId ?? 0) != 0 && (x.IsDelete ?? 0) == 0, ct))
            throw new InvalidOperationException("ใบวางบิลนี้ถูกรับชำระแล้ว ไม่สามารถลบได้");
        e.IsDelete = 1; e.ModifiedBy = await CurrentUserIdAsync(); e.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
        // legacy UpdateOrderByBill(0, ...): release the billed documents
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefBillID = 0, OrderStatus = 'Open' WHERE RefBillID = {0} AND IsCancel = 0", new object[] { orderId }, ct);
        await db.Database.ExecuteSqlRawAsync("UPDATE OrdersDetail SET IsDelete = 1 WHERE BillID = {0}", new object[] { orderId }, ct);
        await tr.CommitAsync(ct);
    }
}
