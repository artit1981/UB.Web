using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Customer;
using UB.Web.Models.Quotation;
using UB.Web.Services.Common;
using UB.Web.Services.Customer;
using UB.Web.Services.Note;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Stock;

public interface IMakePoService
{
    Task<IReadOnlyList<MakePoReserve>> GetReservesAsync(DateTime from, DateTime to, CancellationToken ct = default);
    Task<IReadOnlyList<MakePoLine>> GetLinesAsync(IReadOnlyList<long> reserveIds, CancellationToken ct = default);
    /// <summary>Builds a new purchase order (or cancel-PO) from the chosen reserve lines, ready for the edit page.</summary>
    Task<OrderHeader> BuildDraftAsync(IReadOnlyList<long> lineIds, long supplierId, bool mergeDuplicates, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetSupplierOptionsAsync(CancellationToken ct = default);
}

/// <summary>
/// สร้างใบสั่งซื้อ (legacy frmFindReserve / MakePO = 85): choose reserve documents, pick the lines still to order, choose the supplier and get a new
/// purchase order (or a cancel-PO, "ยกเลิกการสั่งซื้อ") whose lines point back to the reserve lines.
/// </summary>
public sealed class MakePoService : IMakePoService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly ICustomerService _customers;

    public MakePoService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, ICustomerService customers)
    { _dbFactory = dbFactory; _permission = permission; _customers = customers; }

    private async Task RequireAsync()
    {
        if (await _permission.GetAsync("/make-po") is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานสร้างใบสั่งซื้อ");
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetSupplierOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        return await _customers.GetAgencyOptionsAsync(ct);
    }

    public async Task<IReadOnlyList<MakePoReserve>> GetReservesAsync(DateTime from, DateTime to, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var d1 = from.Date; var d2 = to.Date;
        var rows = await (from o in db.OrderHeaders.AsNoTracking()
                          where o.TableId == 53 && (o.IsDelete ?? 0) == 0 && (o.IsCancel ?? 0) == 0 && o.OrderDate >= d1 && o.OrderDate <= d2
                                && (o.MakePOStatus == "Ordering" || o.MakePOStatus == "Waiting")
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals (long?)c.CustomerId into cj
                          from c in cj.DefaultIfEmpty()
                          join e in db.Employees.AsNoTracking() on o.EmpId equals (long?)e.EmpId into ej
                          from e in ej.DefaultIfEmpty()
                          orderby o.OrderDate descending, o.OrderCode
                          select new MakePoReserve
                          {
                              OrderId = o.OrderId, OrderCode = o.OrderCode ?? "", OrderDate = o.OrderDate,
                              CustomerName = c == null ? "" : ((c.CompanyName ?? "") != "" ? c.CompanyName! : ((c.Title ?? "") + (c.Firstname ?? "") + " " + (c.LastName ?? ""))),
                              EmpName = e == null ? "" : ((e.Firstname ?? "") + " " + (e.LastName ?? "")),
                              GrandTotal = o.GrandTotal ?? 0, MakePoStatus = o.MakePOStatus ?? ""
                          }).ToListAsync(ct);
        return rows;
    }

    public async Task<IReadOnlyList<MakePoLine>> GetLinesAsync(IReadOnlyList<long> reserveIds, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var result = new List<MakePoLine>();
        foreach (var rid in reserveIds.Distinct())
        {
            var code = await db.OrderHeaders.AsNoTracking().Where(x => x.OrderId == rid).Select(x => x.OrderCode).FirstOrDefaultAsync(ct) ?? "";
            var used = await MakePoFlow.UsedAsync(db, rid, ct);
            var lines = await db.OrderLines.AsNoTracking()
                .Where(x => x.RefId == rid && x.RefTable == "Reserve" && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
                .OrderBy(x => x.Seq).ThenBy(x => x.ProductListId).ToListAsync(ct);
            foreach (var l in lines)
            {
                var remaining = (l.Units ?? 0) - used.GetValueOrDefault(l.ProductListId);
                if (remaining <= 0) continue;
                var pcode = l.ProductId > 0 ? await db.Products.AsNoTracking().Where(p => p.ProductId == l.ProductId).Select(p => p.ProductCode).FirstOrDefaultAsync(ct) : null;
                var unit = l.UnitId > 0 ? await db.Units.AsNoTracking().Where(u => u.UnitId == l.UnitId).Select(u => u.CodeThai).FirstOrDefaultAsync(ct) : null;
                result.Add(new MakePoLine
                {
                    LineId = l.ProductListId, ReserveId = rid, ReserveCode = code, ProductId = l.ProductId ?? 0, ProductCode = pcode ?? "",
                    ProductName = l.ProductName ?? "", UnitName = unit ?? "", Units = l.Units ?? 0, Remaining = remaining
                });
            }
        }
        return result;
    }

    public async Task<OrderHeader> BuildDraftAsync(IReadOnlyList<long> lineIds, long supplierId, bool mergeDuplicates, CancellationToken ct = default)
    {
        await RequireAsync();
        if (supplierId <= 0) throw new InvalidOperationException("กรุณาระบุเจ้าหนี้");
        if (lineIds.Count == 0) throw new InvalidOperationException("กรุณาเลือกรายการสินค้า");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        // selected reserve lines with the quantity still open, in reserve / line order (legacy sorts by RefID)
        var source = new List<(OrderLine Line, long Remaining)>();
        var wanted = lineIds.ToHashSet();
        var reserveIds = new List<long>();
        foreach (var id in lineIds)
        {
            var line = await db.OrderLines.AsNoTracking().FirstOrDefaultAsync(x => x.ProductListId == id && x.RefTable == "Reserve" && (x.IsDelete ?? 0) == 0, ct);
            if (line is null) continue;
            if (!reserveIds.Contains(line.RefId ?? 0)) reserveIds.Add(line.RefId ?? 0);
        }
        foreach (var rid in reserveIds.OrderBy(x => x))
        {
            var used = await MakePoFlow.UsedAsync(db, rid, ct);
            var lines = await db.OrderLines.AsNoTracking()
                .Where(x => x.RefId == rid && x.RefTable == "Reserve" && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
                .OrderBy(x => x.Seq).ThenBy(x => x.ProductListId).ToListAsync(ct);
            foreach (var l in lines.Where(l => wanted.Contains(l.ProductListId)))
            {
                var remaining = (l.Units ?? 0) - used.GetValueOrDefault(l.ProductListId);
                if (remaining > 0) source.Add((l, remaining));
            }
        }
        if (source.Count == 0) throw new InvalidOperationException("รายการที่เลือกถูกสั่งซื้อครบแล้ว");

        var o = new OrderHeader
        {
            CustomerId = supplierId, OrderDate = DateTime.Today, ExpireDate = DateTime.Today, ExchangeRate = 1, QuotationDays = 0,
            IsInActive = 0, IsCancel = 0, IsEditVat = 0, DiscountPercen = 0, DiscountAmount = 0, Total = 0, VatAmount = 0, GrandTotal = 0, PayType = "CREDIT",
            OrderStatus = "Open", RefReserveIds = reserveIds.OrderBy(x => x).ToList()
        };
        var cust = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == supplierId, ct);
        if (cust is not null)
        {
            if (cust.VatTypeId > 0) o.VatTypeId = cust.VatTypeId;
            if (cust.CurrencyId > 0)
            {
                o.CurrencyId = cust.CurrencyId;
                o.ExchangeRate = await db.Currencies.AsNoTracking().Where(x => x.CurrencyId == cust.CurrencyId).Select(x => (decimal?)x.ExchangeRate).FirstOrDefaultAsync(ct) ?? 1;
            }
            if (cust.EmpId > 0) o.EmpId = cust.EmpId;
        }

        var cannotMerge = false;
        foreach (var (l, remaining) in source)
        {
            var idx = o.Lines.FindIndex(m => m.ProductId == l.ProductId && m.UnitId == l.UnitId);
            if (!mergeDuplicates || idx < 0 || cannotMerge)
            {
                var p = l.ProductId > 0 ? await db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.ProductId == l.ProductId, ct) : null;
                o.Lines.Add(new OrderLine
                {
                    ProductListId = 0, ProductId = l.ProductId, ProductCode = p?.ProductCode, ProductName = l.ProductName, ProductNameExt = l.ProductNameExt,
                    UnitId = l.UnitId, UnitMainId = l.UnitMainId, RateUnit = l.RateUnit, Units = remaining, AdjustUnit = remaining, Remark = l.Remark,
                    Discount = l.Discount, Price = l.Price, IsDelete = 0, IsMerge = 0,
                    ProductListRefId = l.ProductListId, ProductListUnitRef1 = remaining
                });
            }
            else
            {
                var m = o.Lines[idx];
                m.Units = (m.Units ?? 0) + remaining; m.AdjustUnit = (m.AdjustUnit ?? 0) + remaining; m.IsMerge = 1;
                if ((m.ProductListRefId2 ?? 0) == 0) { m.ProductListRefId2 = l.ProductListId; m.ProductListUnitRef2 = remaining; }
                else if ((m.ProductListRefId3 ?? 0) == 0) { m.ProductListRefId3 = l.ProductListId; m.ProductListUnitRef3 = remaining; }
                else if ((m.ProductListRefId4 ?? 0) == 0) { m.ProductListRefId4 = l.ProductListId; m.ProductListUnitRef4 = remaining; }
                else { m.ProductListRefId5 = l.ProductListId; m.ProductListUnitRef5 = remaining; cannotMerge = true; }   // legacy: all five slots used
            }
        }

        // price = last purchase price from this supplier per main unit (legacy LoadlastPrice), converted to the line unit
        foreach (var l in o.Lines)
        {
            var main = (await db.Database.SqlQueryRaw<decimal>(
                "SELECT TOP 1 CAST(CASE WHEN l.UnitID = l.UnitMainID THEN l.Price ELSE l.Price / NULLIF(l.RateUnit, 0) END AS decimal(18,4)) AS Value " +
                "FROM Orders o INNER JOIN ProductList l ON o.OrderID = l.RefID AND l.RefTable = 'PurchaseOrder' AND l.IsDelete = 0 " +
                "WHERE o.IsDelete = 0 AND o.IsCancel = 0 AND o.IsInActive = 0 AND o.TableID = 48 AND l.ProductID = {0} AND o.CustomerID = {1} ORDER BY o.OrderID DESC",
                l.ProductId ?? 0, supplierId).ToListAsync(ct)).FirstOrDefault();
            var rate = l.RateUnit is > 0 ? l.RateUnit.Value : 1m;
            l.PriceMain = main; l.RealPrice = main;
            l.Price = l.UnitId == l.UnitMainId ? main : Math.Round(main * rate, 4);
            l.Discount = 0;
        }
        return o;
    }
}
