using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Billing;

/// <summary>
/// Bill / ใบวางบิล (legacy MasterType.Bill = 44). Same Orders header as the other documents, but its lines are
/// the documents being billed (table OrdersDetail) instead of products. Billing a document sets Orders.RefBillID and
/// status "Billed"; deleting the bill releases them again (legacy modOrder.UpdateOrderByBill).
/// </summary>
public class BillService : QuotationService, IBillService
{
    protected override long TableId => 44;
    protected override string RefTable => "Bill";
    protected override string Route => "/bill";
    protected override string Label => "ใบวางบิล";
    /// <summary>Receipt = a bill-like document that also carries payment lines (table Cheque) and settles the documents.</summary>
    protected virtual bool IsReceipt => false;
    /// <summary>Only the sales receipt moves the customer credit balance (legacy SaveBalance); the buy-side receipt does not.</summary>
    protected virtual bool UsesCreditBalance => IsReceipt;
    protected override bool UsesQuotationDays => false;
    /// <summary>Legacy Verify: only ReceiptCut may be saved without a customer (CustomerID = 0).</summary>
    protected virtual bool CustomerRequired => true;
    protected override bool HasTaxLines => true;     // tab "การยื่นภาษี" (legacy frmBill; only ReceiptCut has it disabled)

    // documents that can be put on a bill (legacy frmFindOrder order types); credit notes are billed as negative amounts
    private static readonly long[] CreditNoteTables = { 55, 62 };
    private static string TypeName(long tableId) => tableId switch
    {
        39 => "ใบกำกับภาษี", 111 => "ใบกำกับภาษีออนไลน์", 116 => "ใบกำกับภาษีอย่างย่อ", 58 => "ใบกำกับภาษี(ซื้อ)", 74 => "ใบส่งของ(ซื้อ)", 61 => "ตั้งลูกหนี้(ซื้อ)", 62 => "บันทึกลดหนี้(ซื้อ)", 44 => "ใบวางบิล", 41 => "ใบส่งของ", 54 => "ใบเพิ่มหนี้", 55 => "ใบลดหนี้", _ => "เอกสาร"
    };

    public BillService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }

    public override async Task<OrderHeader?> GetByIdAsync(long orderId, CancellationToken ct = default)
    {
        var o = await base.GetByIdAsync(orderId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        o.BillLines = await db.BillLines.AsNoTracking().Where(x => x.BillId == orderId && x.IsDelete == 0).OrderBy(x => x.Id).ToListAsync(ct);
        if (IsReceipt) o.Payments = await db.Cheques.AsNoTracking().Where(x => x.RefOrderId == orderId && x.IsDelete == 0).OrderBy(x => x.Id).ToListAsync(ct);
        return o;
    }

    public async Task<IReadOnlyList<BillLine>> FindBillableAsync(long customerId, DateTime from, DateTime to, long tableId, CancellationToken ct = default)
    {
        await RequireAsync();
        if (customerId <= 0 && CustomerRequired) return [];
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var d1 = from.Date; var d2 = to.Date;
        var rows = await (from o in db.OrderHeaders.AsNoTracking()
                          where o.TableId == tableId && (o.IsDelete ?? 0) == 0 && (o.IsCancel ?? 0) == 0 && (o.IsInActive ?? 0) == 0
                                && o.CustomerId == customerId && (IsReceipt ? (o.RefReceiptId ?? 0) == 0 : (o.RefBillId ?? 0) == 0)
                                && (IsReceipt ? (o.OrderStatus == "Open" || o.OrderStatus == "Approve" || o.OrderStatus == "Billed") : (o.OrderStatus == "Open" || o.OrderStatus == "Approve"))
                                && o.OrderDate >= d1 && o.OrderDate <= d2
                          join e in db.Employees.AsNoTracking() on o.EmpId equals (long?)e.EmpId into ej
                          from e in ej.DefaultIfEmpty()
                          orderby o.OrderCode
                          select new { o, Paid = o.PayTotal ?? 0, Emp = e == null ? "" : ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")) }).ToListAsync(ct);
        var sign = CreditNoteTables.Contains(tableId) ? -1m : 1m;
        return rows.Select(x => new BillLine
        {
            TableId = (int)tableId, OrderId = x.o.OrderId, OrderCode = x.o.OrderCode, OrderDate = x.o.OrderDate,
            EmpName = x.Emp.Trim(), CusName = "", GrandTotal = (x.o.GrandTotal ?? 0) * sign, BillTotal = ((x.o.GrandTotal ?? 0) - (IsReceipt ? x.Paid : 0)) * sign,
            BillType = TypeName(tableId), Remark = ""
        }).ToList();
    }

    // legacy ShopeeImport/LazadaImport.ImportData: SubOrder per matched document, BillTotal = GrandTotal (negated for credit notes)
    public async Task<IReadOnlyList<BillLine>> GetBillLinesAsync(IEnumerable<long> orderIds, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var list = new List<BillLine>();
        foreach (var id in orderIds.Distinct())
        {
            var x = await (from o in db.OrderHeaders.AsNoTracking()
                           where o.OrderId == id && (o.IsDelete ?? 0) == 0
                           join c in db.Customers.AsNoTracking() on o.CustomerId equals (long?)c.CustomerId into cj
                           from c in cj.DefaultIfEmpty()
                           join e in db.Employees.AsNoTracking() on o.EmpId equals (long?)e.EmpId into ej
                           from e in ej.DefaultIfEmpty()
                           select new { o.OrderId, o.OrderCode, o.OrderDate, o.TableId, o.GrandTotal, Cus = c == null ? "" : c.Firstname, Emp = e == null ? "" : ((e.Title ?? "") + (e.Firstname ?? "") + " " + (e.LastName ?? "")) }).FirstOrDefaultAsync(ct);
            if (x is null) continue;
            var sign = CreditNoteTables.Contains(x.TableId ?? 0) ? -1m : 1m;
            list.Add(new BillLine
            {
                TableId = (int)(x.TableId ?? 0), OrderId = x.OrderId, OrderCode = x.OrderCode, OrderDate = x.OrderDate, CusName = (x.Cus ?? "").Trim(), EmpName = x.Emp.Trim(),
                GrandTotal = (x.GrandTotal ?? 0) * sign, BillTotal = (x.GrandTotal ?? 0) * sign, BillType = TypeName(x.TableId ?? 0), Remark = ""
            });
        }
        return list;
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
        if (CustomerRequired && c.CustomerId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุลูกค้า");
        var lines = c.BillLines.Where(l => l.IsDelete == 0 && l.OrderId > 0).ToList();
        if (isNew && lines.Count == 0) throw new InvalidOperationException("กรุณาเลือกเอกสารที่ต้องการวางบิลอย่างน้อย 1 รายการ");

        if (IsReceipt && c.Payments.Any(x => x.IsDelete == 0 && x.ChequePay < 0)) throw new InvalidOperationException("ยอดชำระต้องไม่ติดลบ");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        if (await db.OrderHeaders.AnyAsync(x => x.TableId == TableId && x.OrderId != c.OrderId && x.OrderCode == code
                && (x.IsCancel ?? 0) == 0 && (x.IsDelete ?? 0) == 0, ct))
            throw new InvalidOperationException("เลขที่เอกสารซ้ำ");

        if (isNew)
        {
            // a document may only be on one bill
            foreach (var l in lines)
                if (await db.OrderHeaders.AnyAsync(x => x.OrderId == l.OrderId && (IsReceipt ? (x.RefReceiptId ?? 0) != 0 : (x.RefBillId ?? 0) != 0), ct))
                    throw new InvalidOperationException(IsReceipt ? $"เอกสาร {l.OrderCode} ถูกรับชำระแล้ว" : $"เอกสาร {l.OrderCode} ถูกวางบิลแล้ว");
            if (IsReceipt && lines.Any(l => l.BillTotal <= 0 && l.GrandTotal > 0)) throw new InvalidOperationException("กรุณาระบุยอดรับชำระมากกว่า 0");
            c.Total = lines.Sum(x => x.BillTotal);
        }
        c.TaxTotal = c.TaxLines.Where(t => t.TaxTypeId > 0).Sum(t => t.TaxAmount);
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
        var oldCashEffect = isNew ? 0m : (UsesCreditBalance && e.PayType == "CASH" ? -(e.GrandTotal ?? 0) : 0m);
        e.OrderCode = code;
        e.OrderDate = c.OrderDate ?? now.Date;
        e.ShipingDate = e.OrderDate;
        e.ExpireDate = c.ExpireDate ?? e.OrderDate;                       // วันนัดชำระ
        e.CustomerId = c.CustomerId; e.EmpId = c.EmpId.GetValueOrDefault() > 0 ? c.EmpId : uid;
        e.BillMedthodId = c.BillMedthodId.GetValueOrDefault();
        e.CurrencyId = c.CurrencyId.GetValueOrDefault(); e.ExchangeRate = rate;
        e.PayType = c.PayType ?? ""; e.Remark = c.Remark?.Trim() ?? "";
        e.TaxTotal = c.TaxTotal.GetValueOrDefault();
        e.TaxCanYes = c.TaxCanYes == "Y" ? "Y" : "N"; e.TaxCondition = c.TaxCondition ?? ""; e.TaxSection = c.TaxSection ?? ""; e.TaxType = c.TaxType ?? "";
        e.TaxMonthYear = c.TaxMonthYear ?? e.OrderDate; e.TaxNumber = c.TaxNumber?.Trim() ?? ""; e.TaxRemark = c.TaxRemark?.Trim() ?? "";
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
                if (IsReceipt)
                    // legacy UpdateOrderByReceipt: the document is settled by this receipt
                    await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefReceiptID = {0}, PayTotal = {1}, OrderStatus = 'Close' WHERE OrderID = {2}", new object[] { e.OrderId, l.BillTotal, l.OrderId }, ct);
                else
                    await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefBillID = {0}, OrderStatus = 'Billed' WHERE OrderID = {1}", new object[] { e.OrderId, l.OrderId }, ct);
            }
            await db.SaveChangesAsync(ct);
        }
        await TaxOrderStore.SaveAsync(db, e.OrderId, c.TaxLines, ct);
        if (IsReceipt)
        {
            await SavePaymentsAsync(db, e, c.Payments, ct);
            // legacy SaveBalance: a cash receipt reduces the customer's credit balance
            var delta = (e.PayType == "CASH" ? -(e.GrandTotal ?? 0) : 0m) - oldCashEffect;
            if (delta != 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO CreditBalance (CustomerID, OrderID, OrderDate, OrderAmount, Remark, CreateBy, CreateTime) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})",
                    new object[] { e.CustomerId ?? 0, e.OrderId, e.OrderDate ?? now.Date, delta, isNew ? "" : "Edit Order", uid, now }, ct);
        }
        await tr.CommitAsync(ct);
        c.OrderId = e.OrderId;
        await _notes.SaveAsync(RefTable, e.OrderId, c.Notes, ct);
        return e.OrderId;
    }

    private static async Task SavePaymentsAsync(UBDbContext db, OrderHeader e, List<ChequeLine> pays, CancellationToken ct)
    {
        var existing = await db.Cheques.Where(x => x.RefOrderId == e.OrderId && x.IsDelete == 0).ToListAsync(ct);
        var keep = pays.Where(x => x.Id > 0).Select(x => x.Id).ToHashSet();
        foreach (var old in existing.Where(x => !keep.Contains(x.Id))) old.IsDelete = 1;
        var nextId = (await db.Cheques.MaxAsync(x => (long?)x.Id, ct) ?? 0) + 1;
        var today = DateTime.Today;
        foreach (var l in pays.Where(x => x.IsDelete == 0 && !string.IsNullOrWhiteSpace(x.BankDocType)))
        {
            var row = l.Id > 0 ? existing.FirstOrDefault(x => x.Id == l.Id) : null;
            if (row is null) { row = new ChequeLine { Id = nextId++, RefOrderId = e.OrderId, IsDelete = 0, ChequeStatus = "N" }; db.Cheques.Add(row); }
            row.BankDocType = l.BankDocType?.Trim() ?? ""; row.CashType = l.CashType ?? "D";
            row.ChequeNo = l.ChequeNo?.Trim() ?? ""; row.ChequeDate = l.ChequeDate ?? e.OrderDate ?? today;
            row.ChequePay = l.ChequePay; row.ChequeBalance = l.ChequePay;
            row.ChequeDateReceive = l.ChequeDateReceive ?? row.ChequeDate; row.ChequeDateDue = l.ChequeDateDue ?? row.ChequeDate;
            row.ChequeDatePass = l.ChequeDatePass ?? row.ChequeDate; row.ChequeDateStop = l.ChequeDateStop ?? row.ChequeDate;
            row.ChequeOwnerTh = l.ChequeOwnerTh ?? ""; row.ChequeOwnerEn = l.ChequeOwnerEn ?? "";
            row.BankId = l.BankId; row.BankBranch = l.BankBranch ?? ""; row.BankAccountId = l.BankAccountId;
            row.ChequeType = l.ChequeType <= 0 ? 1 : l.ChequeType; row.ChequeStep = string.IsNullOrEmpty(l.ChequeStep) ? "W" : l.ChequeStep;
            row.Remark = l.Remark?.Trim() ?? "";
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetBankOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Banks.AsNoTracking().Where(x => x.IsDelete == 0).OrderBy(x => x.BankCode)
            .Select(x => new CustomerLookupOption { Id = x.BankId, Text = (x.BankCode ?? "") + " " + (x.NameThai ?? "") }).ToListAsync(ct);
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
        if (!IsReceipt && (e.RefReceiptId ?? 0) != 0)
            throw new InvalidOperationException("ใบวางบิลนี้ถูกรับชำระแล้ว ไม่สามารถลบได้");
        e.IsDelete = 1; e.ModifiedBy = await CurrentUserIdAsync(); e.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
        await TaxOrderStore.DeleteAllAsync(db, orderId, ct);
        if (IsReceipt)
        {
            // legacy UpdateOrderByReceipt(0, ...): documents go back to Billed (if on a bill) or Open
            await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefReceiptID = 0, PayTotal = 0, OrderStatus = CASE WHEN RefBillID > 0 THEN 'Billed' ELSE 'Open' END WHERE RefReceiptID = {0} AND IsCancel = 0", new object[] { orderId }, ct);
            await db.Database.ExecuteSqlRawAsync("UPDATE Cheque SET IsDelete = 1 WHERE RefOrderID = {0}", new object[] { orderId }, ct);
            if (UsesCreditBalance && e.PayType == "CASH" && (e.IsCancel ?? 0) == 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO CreditBalance (CustomerID, OrderID, OrderDate, OrderAmount, Remark, CreateBy, CreateTime) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})",
                    new object[] { e.CustomerId ?? 0, orderId, e.OrderDate ?? DateTime.Today, e.GrandTotal ?? 0, "Cancel Order", e.ModifiedBy ?? 0, DateTime.Now }, ct);
        }
        else
        // legacy UpdateOrderByBill(0, ...): release the billed documents
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET RefBillID = 0, OrderStatus = 'Open' WHERE RefBillID = {0} AND IsCancel = 0", new object[] { orderId }, ct);
        await db.Database.ExecuteSqlRawAsync("UPDATE OrdersDetail SET IsDelete = 1 WHERE BillID = {0}", new object[] { orderId }, ct);
        await tr.CommitAsync(ct);
    }
}

/// <summary>Receipt / ใบเสร็จรับเงิน (legacy MasterType.Receipt = 56).</summary>
public sealed class ReceiptService : BillService, IReceiptService
{
    protected override long TableId => 56;
    protected override string RefTable => "Receipt";
    protected override string Route => "/receipt";
    protected override string Label => "ใบเสร็จรับเงิน";
    protected override bool IsReceipt => true;

    public ReceiptService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>Buy-side receipt / ใบเสร็จรับเงิน-ชำระเงิน(ซื้อ) (legacy MasterType.ReceiptBuy = 70): pays supplier invoices, no credit balance.</summary>
public sealed class ReceiptBuyService : BillService, IReceiptBuyService
{
    protected override long TableId => 70;
    protected override string RefTable => "ReceiptBuy";
    protected override string Route => "/receipt-buy";
    protected override string Label => "ใบเสร็จรับเงิน/ชำระเงิน(ซื้อ)";
    protected override bool IsReceipt => true;
    protected override bool UsesCreditBalance => false;

    public ReceiptBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}

/// <summary>
/// Receipt cut / ตัดรับชำระ (legacy MasterType.ReceiptCut = 77): a receipt that may have no customer, has no tax tab
/// and does not move the customer credit balance (legacy SaveBalance handles Receipt only).
/// </summary>
public sealed class ReceiptCutService : BillService, IReceiptCutService
{
    protected override long TableId => 77;
    protected override string RefTable => "ReceiptCut";
    protected override string Route => "/receipt-cut";
    protected override string Label => "ตัดรับชำระ";
    protected override bool IsReceipt => true;
    protected override bool UsesCreditBalance => false;
    protected override bool CustomerRequired => false;
    protected override bool HasTaxLines => false;

    public ReceiptCutService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes) : base(dbFactory, permission, auth, notes) { }
}
