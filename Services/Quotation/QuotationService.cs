using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using CustomerEntity = UB.Web.Data.Entities.Customer;
using VatTypeEntity = UB.Web.Data.Entities.VatType;
using CurrencyEntity = UB.Web.Data.Entities.Currency;
using UB.Web.Models.Common;
using UB.Web.Models.Customer;
using UB.Web.Models.Quotation;
using UB.Web.Services.Common;
using UB.Web.Services.Note;

namespace UB.Web.Services.Quotation;

public class QuotationService : IQuotationService
{
    // Document descriptor – SalesOrderService overrides these (same Orders / ProductList tables, different TableID).
    protected virtual long TableId => 35;                 // MasterType.Quotation
    protected virtual string RefTable => "Quotation";
    protected virtual string Route => "/quotation";
    protected virtual string Label => "ใบเสนอราคา";
    protected virtual bool UsesQuotationDays => true;
    /// <summary>Legacy CheckIsUseStock: 0 = no stock movement, 1 = sales order (sum-stock location).</summary>
    protected virtual int StockMode => 0;                 // 1 = sum location, 2 = line location, 3 = credit/debit note (StockType N/O/I)
    /// <summary>Lines carry their own stock location (legacy ucProductLists location column) – invoice / shipping.</summary>
    protected bool UsesLocation => StockMode >= 2;
    /// <summary>Converting a document closes its source (not for credit / debit notes, which only adjust it).</summary>
    protected virtual bool ClosesSource => true;
    /// <summary>False for stock-in: no customer / VAT, only product, quantity and location.</summary>
    protected virtual bool HasParty => true;
    /// <summary>Purchase order, cancel-PO, buy invoice, buy delivery note: the line cost is the buying price.</summary>
    private bool IsBuyDoc => TableId is 48 or 87 or 58 or 74;
    /// <summary>Buy-side invoice / delivery note: keeps the supplier's document number in InvoiceSuplierId.</summary>
    protected virtual bool HasSupplierRef => false;
    /// <summary>The document carries withholding-tax lines (table TaxOrder): Asset, Bill, Receipt, ReceiptBuy.</summary>
    protected virtual bool HasTaxLines => false;
    /// <summary>Claim documents carry the symptom / claim result on the header and on each line (ClaimRemark / ClaimResult).</summary>
    protected virtual bool HasClaim => false;
    /// <summary>Purchase order / cancel-PO made from reserve documents: the reserves' MakePOStatus follows the quantities ordered.</summary>
    protected virtual bool UpdatesReserve => false;
    /// <summary>Claim / expose may be made from a source that is already closed (e.g. a cash invoice).</summary>
    protected virtual bool AllowClosedSource => false;
    /// <summary>Buy-side invoice: a cash document is paid at once (PayTotal = GrandTotal, status Close).</summary>
    protected virtual bool CloseWhenCash => false;
    protected virtual string NewMakePoStatus => "";       // Reserve starts as "Waiting" (legacy)

    protected readonly IDbContextFactory<UBDbContext> _dbFactory;
    protected readonly ICurrentMenuPermissionService _permission;
    protected readonly AuthenticationStateProvider _auth;
    protected readonly INoteService _notes;

    public QuotationService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission,
        AuthenticationStateProvider auth, INoteService notes)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; _notes = notes; }

    protected async Task<MenuItemModel> RequireAsync()
        => await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เข้าใช้งานหน้า{Label}");

    public async Task<(IReadOnlyList<QuotationListRow> Items, int TotalCount)> GetPageAsync(string? searchText, string? status, int page, int pageSize, CancellationToken ct = default)
    {
        await RequireAsync();
        page = Math.Max(1, page);
        pageSize = pageSize is 25 or 50 or 100 or 200 ? pageSize : 50;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);

        var q = from o in db.OrderHeaders.AsNoTracking()
                where o.TableId == TableId && (o.IsDelete ?? 0) == 0
                join c in db.Customers.AsNoTracking() on o.CustomerId equals (long?)c.CustomerId into cj
                from c in cj.DefaultIfEmpty()
                select new { o, c };
        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(x => x.o.OrderStatus == status);
        if (!string.IsNullOrWhiteSpace(searchText))
        {
            var k = searchText.Trim();
            q = q.Where(x => (x.o.OrderCode ?? "").Contains(k) || (x.o.PO ?? "").Contains(k)
                || (x.c != null && ((x.c.CompanyName ?? "").Contains(k) || (x.c.Firstname ?? "").Contains(k) || (x.c.LastName ?? "").Contains(k) || (x.c.CustomerCode ?? "").Contains(k))));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderByDescending(x => x.o.OrderDate).ThenByDescending(x => x.o.OrderId)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new QuotationListRow
            {
                OrderId = x.o.OrderId, OrderCode = x.o.OrderCode, OrderDate = x.o.OrderDate, ExpireDate = x.o.ExpireDate,
                CustomerName = x.c == null ? "" : ((x.c.CompanyName ?? "") != "" ? x.c.CompanyName : ((x.c.Title ?? "") + (x.c.Firstname ?? "") + " " + (x.c.LastName ?? ""))),
                OrderStatus = x.o.OrderStatus, GrandTotal = x.o.GrandTotal ?? 0, IsCancel = (x.o.IsCancel ?? 0) == 1, ModifiedTime = x.o.ModifiedTime ?? x.o.CreateTime
            }).ToListAsync(ct);
        if (TableId == 53)
        {
            // legacy list: MakePOStatus + code of the latest PO / CancelPO that points to the reserve (OrdersRef.RefReserveID)
            foreach (var r in rows)
            {
                r.MakePoStatus = await db.OrderHeaders.AsNoTracking().Where(o => o.OrderId == r.OrderId).Select(o => o.MakePOStatus).FirstOrDefaultAsync(ct);
                r.PoCode = await db.Database.SqlQueryRaw<string>(
                    "SELECT po.OrderCode AS Value FROM Orders po WHERE po.IsDelete = 0 AND po.TableID IN (48, 87) AND po.OrderID = " +
                    "(SELECT MAX(r.OrderID) FROM OrdersRef r WHERE r.IsDelete = 0 AND r.RefReserveID = {0})", r.OrderId).FirstOrDefaultAsync(ct);
            }
        }
        return (rows, total);
    }

    public virtual async Task<OrderHeader?> GetByIdAsync(long orderId, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var o = await db.OrderHeaders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderId == orderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct);
        if (o is null) return null;
        o.Lines = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == orderId && x.RefTable == RefTable && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .OrderBy(x => x.Seq).ThenBy(x => x.ProductListId).ToListAsync(ct);
        var ids = o.Lines.Where(l => l.ProductId > 0).Select(l => l.ProductId!.Value).Distinct().ToList();
        foreach (var id in ids)
        {
            var code = await db.Products.AsNoTracking().Where(p => p.ProductId == id).Select(p => p.ProductCode).FirstOrDefaultAsync(ct);
            foreach (var l in o.Lines.Where(l => l.ProductId == id)) l.ProductCode = code;
        }
        var snProducts = await SerialNumberStore.SerialProductIdsAsync(db, ids, ct);
        var snRows = snProducts.Count == 0 ? new List<SerialNumberStore.SnRow>() : await SerialNumberStore.ForOrderAsync(db, orderId, ct);
        foreach (var l in o.Lines.Where(l => snProducts.Contains(l.ProductId ?? 0)))
        {
            l.IsSn = true;
            l.SerialText = string.Join("\n", snRows.Where(s => s.ProductListId == l.ProductListId).Select(s => s.No));
        }
        o.Notes = (await _notes.GetByReferenceAsync(RefTable, orderId, ct)).ToList();
        if (HasTaxLines) o.TaxLines = await TaxOrderStore.GetAsync(db, orderId, ct);
        await LoadRefsAsync(o, ct);
        if (o.CreateBy.GetValueOrDefault() > 0)
            o.CreateByUserName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == o.CreateBy).Select(x => x.UserName).FirstOrDefaultAsync(ct);
        o.ModifiedByUserName = o.ModifiedBy == o.CreateBy ? o.CreateByUserName
            : o.ModifiedBy.GetValueOrDefault() > 0 ? await db.AdminUsers.AsNoTracking().Where(x => x.UserId == o.ModifiedBy).Select(x => x.UserName).FirstOrDefaultAsync(ct) : null;
        return o;
    }

    public virtual async Task<QuotationPrintModel?> GetPrintAsync(long orderId, CancellationToken ct = default)
    {
        var o = await GetByIdAsync(orderId, ct);
        if (o is null) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var m = new QuotationPrintModel { Order = o };

        // company: the one selected at login, else the main company
        var state = await _auth.GetAuthenticationStateAsync();
        long.TryParse(state.User.FindFirst("UB.CompanyId")?.Value, out var companyId);
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => companyId > 0 ? x.CompanyId == companyId : x.IsMainCompany == 1, ct);
        if (company is not null)
        {
            m.CompanyName = company.CompanyName ?? ""; m.CompanyTaxId = company.TaxId ?? "";
            var ca = company.AddressId > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == company.AddressId, ct) : null;
            m.CompanyAddress = FormatAddress(ca); m.CompanyContact = FormatContact(ca);
        }

        var cust = o.CustomerId > 0 ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == o.CustomerId, ct) : null;
        if (cust is not null)
        {
            m.CustomerCode = cust.CustomerCode ?? "";
            m.CustomerName = !string.IsNullOrWhiteSpace(cust.CompanyName) ? cust.CompanyName! : $"{cust.Title}{cust.Firstname} {cust.LastName}".Trim();
            var a = cust.AddressId > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == cust.AddressId, ct) : null;
            m.CustomerAddress = FormatAddress(a); m.CustomerContact = FormatContact(a);
            // tax number lives in the personal-info (History) record, like legacy ucHistory
            if (cust.HistoryId > 0)
                m.CustomerTaxId = await db.Set<History>().AsNoTracking().Where(x => x.HistoryId == cust.HistoryId).Select(x => x.TaxId).FirstOrDefaultAsync(ct) ?? "";
        }
        if (o.EmpId > 0)
        {
            var e = await db.Employees.AsNoTracking().FirstOrDefaultAsync(x => x.EmpId == o.EmpId, ct);
            m.SaleName = e is null ? "" : $"{e.Firstname} {e.LastName}".Trim();
        }
        if (o.CreditRuleId > 0)
            m.CreditRuleName = await db.CreditRoles.AsNoTracking().Where(x => x.CreditRoleId == o.CreditRuleId).Select(x => x.NameThai).FirstOrDefaultAsync(ct) ?? "";
        m.VatTypeName = await db.VatTypes.AsNoTracking().Where(x => x.VatTypeId == o.VatTypeId).Select(x => x.NameThai).FirstOrDefaultAsync(ct) ?? "";
        m.CurrencyName = await db.Currencies.AsNoTracking().Where(x => x.CurrencyId == o.CurrencyId).Select(x => x.NameThai).FirstOrDefaultAsync(ct) ?? "";
        m.AfterDiscount = (o.Total ?? 0) - (o.PledgeTotal ?? 0) - (o.DiscountAmount ?? 0);

        var units = await db.Units.AsNoTracking().ToListAsync(ct);
        var no = 0;
        foreach (var l in o.Lines)
            m.Lines.Add(new QuotationPrintLine
            {
                No = ++no, Code = l.ProductCode ?? "", Name = l.ProductName ?? "",
                Unit = units.FirstOrDefault(u => u.UnitId == l.UnitId)?.CodeThai ?? "",
                Units = l.Units ?? 0, Price = l.Price ?? 0, Discount = l.Discount ?? 0, Total = l.Total ?? 0, Remark = l.Remark ?? ""
            });
        return m;
    }

    internal static string FormatAddress(Address? a)
    {
        if (a is null) return "";
        string P(string? v, string prefix = "") => string.IsNullOrWhiteSpace(v) ? "" : prefix + v.Trim() + " ";
        return (P(a.AddressNo) + P(a.GroupNo, "หมู่ ") + P(a.Building) + P(a.Lane, "ซ.") + P(a.Street, "ถ.") + P(a.District) + P(a.Amphur) + P(a.Province) + P(a.PostalCode)).Trim();
    }

    internal static string FormatContact(Address? a)
    {
        if (a is null) return "";
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(a.Phone1)) parts.Add("โทร " + a.Phone1.Trim());
        if (!string.IsNullOrWhiteSpace(a.Fax)) parts.Add("แฟกซ์ " + a.Fax.Trim());
        if (!string.IsNullOrWhiteSpace(a.Email1)) parts.Add(a.Email1.Trim());
        return string.Join("  ", parts);
    }

    // ---- running code (legacy RunningFormat by MenuID = 35) ----
    public async Task<string?> GetNextCodeAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var codes = await db.OrderHeaders.AsNoTracking().Where(x => x.TableId == TableId && (x.IsDelete ?? 0) == 0 && x.OrderCode != null)
            .Select(x => x.OrderCode!).ToListAsync(ct);
        return await NextCodeAsync(db, TableId, codes, ct);
    }

    /// <summary>Withholding-tax certificate number (legacy AutoGenCode(MasterType.TaxNumber) = RunningFormat MenuID 79).</summary>
    public async Task<string?> GetNextTaxNumberAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var codes = await db.OrderHeaders.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && x.TaxNumber != null && x.TaxNumber != "")
            .Select(x => x.TaxNumber!).ToListAsync(ct);
        return await NextCodeAsync(db, 79, codes, ct);
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetTaxTypesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await TaxOrderStore.TypesAsync(db, ct);
    }

    private static async Task<string?> NextCodeAsync(UBDbContext db, long menuId, List<string> codes, CancellationToken ct)
    {
        var f = await db.RunningFormats.AsNoTracking().FirstOrDefaultAsync(x => x.MenuId == menuId, ct);
        if (f is null)
        {
            long m = 0; foreach (var c in codes) if (long.TryParse(c, out var n)) m = Math.Max(m, n);
            return (m + 1).ToString("000000", CultureInfo.InvariantCulture);
        }
        var width = Math.Clamp(f.RunningCount.GetValueOrDefault(), 1, 10);
        var prefix = string.Equals(f.FormatFront, "None", StringComparison.OrdinalIgnoreCase) ? "" : f.FormatFront ?? "";
        if (!string.Equals(f.FormatDate, "None", StringComparison.OrdinalIgnoreCase))
            prefix += DateTime.Now.ToString((f.FormatDate ?? "").Replace("mm", "MM", StringComparison.Ordinal),
                CultureInfo.GetCultureInfo(string.Equals(f.FormatYear, "TH", StringComparison.OrdinalIgnoreCase) ? "th-TH" : "en-US"));
        if (!string.Equals(f.FormatMidle, "None", StringComparison.OrdinalIgnoreCase)) prefix += f.FormatMidle ?? "";
        long last = 0;
        foreach (var code in codes)
            if (code.StartsWith(prefix, StringComparison.Ordinal) && code.Length >= width && long.TryParse(code[^width..], NumberStyles.None, CultureInfo.InvariantCulture, out var n))
                last = Math.Max(last, n);
        return prefix + (last + 1).ToString(new string('0', width), CultureInfo.InvariantCulture);
    }

    // ---- calculation ----
    public void Calculate(OrderHeader o, VatTypeEntity? vat)
    {
        foreach (var l in o.Lines)
        {
            // legacy: Units/AdjustUnit are whole numbers (bigint); Total = Adjust*Price - Discount*Adjust
            var adj = (long)Math.Round(l.Units.GetValueOrDefault() * (l.RateUnit is > 0 ? l.RateUnit.Value : 1m), 0, MidpointRounding.AwayFromZero);
            l.AdjustUnit = adj;
            l.Total = Math.Round(adj * l.Price.GetValueOrDefault() - l.Discount.GetValueOrDefault() * adj, 2);
        }
        if (HasTaxLines) o.TaxTotal = o.TaxLines.Where(t => t.TaxTypeId > 0).Sum(t => t.TaxAmount);   // legacy GetTaxOrderList: TotalTax = Σ tax amount
        var type = vat?.Type ?? "N";
        var rate = type == "N" ? 0 : (vat?.VatRate ?? o.VatPercen ?? 0);
        o.VatPercen = rate;
        var total = o.Lines.Where(l => (l.IsDelete ?? 0) == 0).Sum(l => l.Total.GetValueOrDefault());
        var pledge = o.PledgeTotal.GetValueOrDefault();
        if (o.DiscountPercen is < 0) o.DiscountPercen = 0;
        if (o.DiscountPercen is > 100) o.DiscountPercen = 100;
        if (total == 0)
        {
            o.Total = 0; o.VatAmount = 0; o.GrandTotal = 0; return;
        }
        if (type == "I") total = total * 100 / (100 + rate);
        var afterPledge = total - pledge;
        var afterDis = afterPledge - o.DiscountAmount.GetValueOrDefault();
        var vatAmt = type == "N" ? 0 : afterDis * rate / 100;
        o.Total = Math.Round(total, 2);
        if ((o.IsEditVat ?? 0) == 0) o.VatAmount = Math.Round(vatAmt, 2);
        var ex = o.ExchangeRate is > 0 ? o.ExchangeRate.Value : 1;
        o.GrandTotal = Math.Round((afterDis + o.VatAmount.GetValueOrDefault() - o.TaxTotal.GetValueOrDefault()) * ex, 2);
    }

    // ---- save ----
    /// <summary>Extra checks a document type needs before it may be saved (legacy form-level checks).</summary>
    protected virtual Task BeforeSaveAsync(CancellationToken ct) => Task.CompletedTask;

    public async Task<long> SaveAsync(OrderHeader c, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        var isNew = c.OrderId == 0;
        if (isNew && !p.CanAdd) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เพิ่ม{Label}");
        if (!isNew && !p.CanEdit) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์แก้ไข{Label}");
        var uid = await CurrentUserIdAsync();
        if (uid <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        await BeforeSaveAsync(ct);

        var code = c.OrderCode?.Trim() ?? "";
        if (code == "") throw new InvalidOperationException("กรุณาระบุเลขที่เอกสาร");
        if (HasParty && c.CustomerId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุลูกค้า");
        if (StockMode == 3 && c.StockType is not ("N" or "O" or "I")) c.StockType = "N";
        if (HasParty && c.VatTypeId.GetValueOrDefault() <= 0) throw new InvalidOperationException("กรุณาระบุรูปแบบภาษี");
        var lines = c.Lines.Where(l => (l.IsDelete ?? 0) == 0 && (l.ProductId.GetValueOrDefault() > 0 || !string.IsNullOrWhiteSpace(l.ProductName))).ToList();
        if (lines.Count == 0) throw new InvalidOperationException("กรุณาเพิ่มรายการสินค้าอย่างน้อย 1 รายการ");
        for (var i = 0; i < lines.Count; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i].ProductName)) throw new InvalidOperationException($"รายการที่ {i + 1}: กรุณาระบุชื่อสินค้า");
            if (lines[i].UnitId.GetValueOrDefault() <= 0) throw new InvalidOperationException($"รายการที่ {i + 1}: กรุณาระบุหน่วย");
            if (lines[i].Units.GetValueOrDefault() <= 0) throw new InvalidOperationException($"รายการที่ {i + 1}: จำนวนต้องมากกว่า 0");
            if (UsesLocation && (StockMode != 3 || (c.StockType is "O" or "I")) && lines[i].LocationDtlId.GetValueOrDefault() <= 0) throw new InvalidOperationException($"รายการที่ {i + 1}: กรุณาระบุคลังสินค้า");
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        try
        {
            if (await db.OrderHeaders.AnyAsync(x => x.TableId == TableId && x.OrderId != c.OrderId && x.OrderCode == code
                    && (x.IsCancel ?? 0) == 0 && (x.IsDelete ?? 0) == 0, ct))
                throw new InvalidOperationException("เลขที่เอกสารซ้ำ");

            var vat = await db.VatTypes.AsNoTracking().FirstOrDefaultAsync(x => x.VatTypeId == c.VatTypeId, ct);
            c.Lines = lines;
            if (!HasParty) foreach (var l in lines) { l.Price = 0; l.Discount = 0; }   // stock-in carries quantities only
            Calculate(c, vat);

            var now = DateTime.Now;
            OrderHeader e;
            if (isNew)
            {
                e = new OrderHeader
                {
                    OrderId = (await db.OrderHeaders.MaxAsync(x => (long?)x.OrderId, ct) ?? 0) + 1,
                    TableId = TableId, CreateBy = uid, CreateTime = now, IsDelete = 0,
                    OrderStatus = "Open", OrderStatus2 = "", MakePOStatus = NewMakePoStatus, RefBillId = 0, RefReceiptId = 0, AgencyId = 0,
                    TaxCanYes = "N", TaxCondition = "", TaxNumber = "", TaxRemark = "", TaxSection = "", TaxType = "",
                    TaxMonthYear = c.OrderDate ?? now.Date, InvoiceSuplierId = "", Institute = "", StockType = "",
                    ClaimRemark = "", ClaimResult = "", IsSumStock = 0, IsMakePO = 0, PayTotal = 0, TaxTotal = 0, PledgeTotal = 0, IsMass = 0
                };
                db.OrderHeaders.Add(e);
            }
            else
            {
                e = await db.OrderHeaders.FirstOrDefaultAsync(x => x.OrderId == c.OrderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct)
                    ?? throw new InvalidOperationException($"ไม่พบ{Label}ที่ต้องการแก้ไข");
                e.ModifiedBy = uid; e.ModifiedTime = now;
            }

            e.OrderCode = code; e.PO = c.PO?.Trim() ?? "";
            e.OrderDate = c.OrderDate ?? now.Date;
            e.ShipingDate = c.ShipingDate ?? e.OrderDate;
            if (UsesQuotationDays)
            {
                e.QuotationDays = Math.Max(0, c.QuotationDays.GetValueOrDefault());
                e.ExpireDate = c.QuotationDays > 0 ? e.OrderDate.Value.AddDays(c.QuotationDays!.Value - 1d) : (c.ExpireDate ?? e.OrderDate);
            }
            else
            {
                e.QuotationDays = c.QuotationDays.GetValueOrDefault();
                e.ExpireDate = c.ExpireDate ?? e.OrderDate;
            }
            var oldStockType = e.StockType ?? "";
            if (StockMode == 3) e.StockType = c.StockType;
            if (StockMode == 3 || HasSupplierRef) e.InvoiceSuplierId = c.InvoiceSuplierId?.Trim() ?? "";
            e.CustomerId = HasParty ? c.CustomerId : 0; e.EmpId = c.EmpId.GetValueOrDefault() > 0 ? c.EmpId : uid;
            e.SaleOwnerId = c.SaleOwnerId.GetValueOrDefault();
            e.CreditRuleId = c.CreditRuleId.GetValueOrDefault(); e.VatTypeId = c.VatTypeId;
            e.CurrencyId = c.CurrencyId.GetValueOrDefault(); e.ExchangeRate = c.ExchangeRate is > 0 ? c.ExchangeRate : 1;
            e.ShipingById = c.ShipingById.GetValueOrDefault(); e.ShipingMethodeId = c.ShipingMethodeId.GetValueOrDefault();
            e.BillMedthodId = c.BillMedthodId.GetValueOrDefault(); e.ShipingRuleId = c.ShipingRuleId.GetValueOrDefault();
            e.Institute = c.Institute?.Trim() ?? ""; e.IsMass = c.IsMass.GetValueOrDefault();
            e.PayType = c.PayType ?? ""; e.SendBy = c.SendBy?.Trim() ?? ""; e.Remark = c.Remark?.Trim() ?? "";
            e.QuotationRemarkId = c.QuotationRemarkId.GetValueOrDefault(); e.CampaignId = c.CampaignId.GetValueOrDefault();
            e.Total = c.Total; e.DiscountPercen = c.DiscountPercen.GetValueOrDefault(); e.DiscountAmount = c.DiscountAmount.GetValueOrDefault();
            e.VatPercen = c.VatPercen; e.VatAmount = c.VatAmount; e.IsEditVat = c.IsEditVat.GetValueOrDefault(); e.GrandTotal = c.GrandTotal;
            e.IsInActive = c.IsInActive.GetValueOrDefault(); e.IsNotPass = c.IsNotPass.GetValueOrDefault();
            if (UpdatesReserve && isNew && c.RefReserveIds.Count > 0) e.IsMakePO = 1;
            if (HasClaim) { e.ClaimRemark = c.ClaimRemark?.Trim() ?? ""; e.ClaimResult = c.ClaimResult?.Trim() ?? ""; }
            if (HasTaxLines)
            {
                e.TaxTotal = c.TaxLines.Where(t => t.TaxTypeId > 0).Sum(t => t.TaxAmount);
                e.TaxMonthYear = c.TaxMonthYear ?? e.OrderDate; e.TaxRemark = c.TaxRemark?.Trim() ?? ""; e.TaxCanYes = c.TaxCanYes == "Y" ? "Y" : "N";
            }

            // legacy cancel handling: remember previous status in OrderStatus2
            var wasCancel = (e.IsCancel ?? 0) == 1; var nowCancel = (c.IsCancel ?? 0) == 1;
            e.CancelRemark = c.CancelRemark?.Trim() ?? "";
            if (nowCancel && !wasCancel) { e.OrderStatus2 = e.OrderStatus; e.OrderStatus = "Cancel"; }
            else if (!nowCancel && wasCancel)
                e.OrderStatus = string.IsNullOrEmpty(e.OrderStatus2) || e.OrderStatus2 == "Cancel" ? "Open" : e.OrderStatus2;
            e.IsCancel = nowCancel ? 1 : 0;

            // legacy OrderSDAO.SaveData (ModeNew): company approval flags / credit limit / minimum amount put the document on WaitApprove
            var approvals = isNew && !nowCancel ? await CheckApprovalsAsync(db, e, ct) : [];
            if (approvals.Count > 0) e.OrderStatus = "WaitApprove";

            if (CloseWhenCash && !nowCancel)
            {
                var cash = string.Equals(e.PayType, "CASH", StringComparison.OrdinalIgnoreCase);
                e.PayTotal = cash ? e.GrandTotal : 0;
                if (cash && isNew && e.OrderStatus == "Open") e.OrderStatus = "Close";
                else if (!cash && e.OrderStatus == "Close") e.OrderStatus = "Open";
            }

            await db.SaveChangesAsync(ct);
            foreach (var (type, why) in approvals)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO ApproveTX (ApproveTXID, OrderID, OrderType, OrderTable, OrderCode, OrderDate, OrderAmount, ApproveStatus, Remark, OrderBy, ApproveType, CreateBy, CreateTime) " +
                    "SELECT ISNULL(MAX(ApproveTXID), 0) + 1, {0}, {1}, {2}, {3}, {4}, {5}, 'WaitApprove', {6}, '', {7}, {8}, {9} FROM ApproveTX",
                    new object[] { e.OrderId, Label, RefTable, e.OrderCode ?? "", e.OrderDate ?? now.Date, e.GrandTotal ?? 0, why, type, uid, now }, ct);

            // lines: soft-delete removed, update existing, insert new (ProductListID = MAX+1)
            var existing = await db.OrderLines.Where(x => x.RefId == e.OrderId && x.RefTable == RefTable && (x.IsDelete ?? 0) == 0).ToListAsync(ct);
            var oldSnap = existing.Select(x => new StockLine(x.ProductId ?? 0, x.UnitId ?? 0, x.UnitMainId ?? 0, x.Units ?? 0, x.AdjustUnit ?? 0, x.LocationDtlId ?? 0)).ToList();
            var savedRows = new List<OrderLine>();
            var keep = lines.Where(l => l.ProductListId > 0).Select(l => l.ProductListId).ToHashSet();
            foreach (var old in existing.Where(x => !keep.Contains(x.ProductListId))) old.IsDelete = 1;
            var nextId = (await db.OrderLines.MaxAsync(x => (long?)x.ProductListId, ct) ?? 0) + 1;
            var seq = 1;
            foreach (var l in lines)
            {
                var row = l.ProductListId > 0 ? existing.FirstOrDefault(x => x.ProductListId == l.ProductListId) : null;
                if (row is null)
                {
                    row = new OrderLine
                    {
                        ProductListId = nextId++, RefId = e.OrderId, RefTable = RefTable, IsDelete = 0, IsShow = 1, IsMerge = 0, IsConfirm = 0,
                        LocationDtlId = 0, KeepMin = 0, Cost = 0, ProductListRefId = 0, ProductListRefId2 = 0, ProductListRefId3 = 0,
                        ProductListRefId4 = 0, ProductListRefId5 = 0, ProductListUnitRef1 = 0, ProductListUnitRef2 = 0, ProductListUnitRef3 = 0,
                        ProductListUnitRef4 = 0, ProductListUnitRef5 = 0, ClaimRemark = "", ClaimResult = ""
                    };
                    if (UpdatesReserve)
                    {
                        // line-level link to the reserve lines this order line was made from (up to 5 when merged)
                        row.ProductListRefId = l.ProductListRefId ?? 0; row.ProductListRefId2 = l.ProductListRefId2 ?? 0; row.ProductListRefId3 = l.ProductListRefId3 ?? 0;
                        row.ProductListRefId4 = l.ProductListRefId4 ?? 0; row.ProductListRefId5 = l.ProductListRefId5 ?? 0;
                        row.ProductListUnitRef1 = l.ProductListUnitRef1 ?? 0; row.ProductListUnitRef2 = l.ProductListUnitRef2 ?? 0; row.ProductListUnitRef3 = l.ProductListUnitRef3 ?? 0;
                        row.ProductListUnitRef4 = l.ProductListUnitRef4 ?? 0; row.ProductListUnitRef5 = l.ProductListUnitRef5 ?? 0;
                        row.IsMerge = l.IsMerge ?? 0;
                    }
                    db.OrderLines.Add(row);
                }
                savedRows.Add(row);
                row.Seq = seq++;
                row.LocationDtlId = l.LocationDtlId.GetValueOrDefault();
                row.ProductId = l.ProductId.GetValueOrDefault(); row.ProductName = l.ProductName!.Trim(); row.ProductNameExt = l.ProductNameExt ?? "";
                row.UnitId = l.UnitId; row.UnitMainId = l.UnitMainId.GetValueOrDefault() > 0 ? l.UnitMainId : l.UnitId;
                row.RateUnit = l.RateUnit is > 0 ? l.RateUnit : 1; row.AdjustUnit = l.AdjustUnit; row.Units = l.Units;
                row.Price = l.Price.GetValueOrDefault(); row.PriceMain = row.Price; row.RealPrice = row.Price;
                row.Discount = l.Discount.GetValueOrDefault(); row.Total = l.Total; row.Remark = l.Remark?.Trim() ?? "";
                // cost kept on the line (legacy ProductListDAO.Cost): buy documents = their price, stock-in = the entered cost,
                // everything else = the product's latest average cost (price when the product has none yet). Existing lines keep theirs.
                if (IsBuyDoc) row.Cost = row.Price;
                else if (!HasParty) row.Cost = l.Cost.GetValueOrDefault();
                else if (row.Cost.GetValueOrDefault() <= 0)
                {
                    var avg = row.ProductId.GetValueOrDefault() > 0 ? await ProductCost.LatestAsync(db, row.ProductId.GetValueOrDefault(), ct) : 0;
                    row.Cost = avg > 0 ? avg : row.Price;
                }
                if (HasClaim) { row.ClaimRemark = l.ClaimRemark?.Trim() ?? ""; row.ClaimResult = l.ClaimResult?.Trim() ?? ""; }
            }
            await db.SaveChangesAsync(ct);
            // average cost follows the goods received: stock-in (40), buy invoice (58), buy delivery note (74) — new documents only.
            // Done before the stock moves so "stock on hand" is the quantity before this document.
            if (isNew && (TableId == 40 || TableId == 58 || TableId == 74))
                await ProductCost.ApplyReceiptAsync(db, savedRows.Where(x => x.ProductId.GetValueOrDefault() > 0)
                    .Select(x => new ProductCost.Receipt(x.ProductId.GetValueOrDefault(), x.Units.GetValueOrDefault(), x.AdjustUnit.GetValueOrDefault(), x.Cost.GetValueOrDefault(), x.ProductListId)).ToList(), ct);
            if (StockMode > 0)
                await ApplyStockAsync(db, e, oldSnap, oldStockType, savedRows.Select(ToStock).ToList(), e.StockType ?? "", uid, ct);
            if (SnDirection(e.StockType ?? "") != 0 || SnDirection(oldStockType) != 0)
                await ApplySerialsAsync(db, e, savedRows, lines, oldStockType, e.StockType ?? "", ct);
            if (HasTaxLines) await TaxOrderStore.SaveAsync(db, e.OrderId, c.TaxLines, ct);
            await tr.CommitAsync(ct);
            c.OrderId = e.OrderId;
        }
        catch { await tr.RollbackAsync(ct); throw; }

        await _notes.SaveAsync(RefTable, c.OrderId, c.Notes, ct);
        await OnSavedAsync(c, isNew, ct);
        return c.OrderId;
    }

    /// <summary>Hook after a successful save (e.g. link a converted document to its source).</summary>
    protected virtual async Task OnSavedAsync(OrderHeader order, bool isNew, CancellationToken ct)
    {
        if (UpdatesReserve)
        {
            await using var rdb = await _dbFactory.CreateDbContextAsync(ct);
            if (isNew)
                foreach (var rid in order.RefReserveIds.Distinct())
                    await rdb.Database.ExecuteSqlRawAsync("INSERT INTO OrdersRef (OrderID, RefOrderID, RefReserveID, IsDelete) VALUES ({0}, 0, {1}, 0)", new object[] { order.OrderId, rid }, ct);
            await MakePoFlow.UpdateReservesOfAsync(rdb, order.OrderId, ct);
        }
        if (order.RefOrderIds.Count == 0) return;
        // an edited stock-in changes the received quantities, so its source PO status is refreshed again
        if (!isNew && StockMode != 4) return;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        foreach (var refId in order.RefOrderIds.Distinct())
        {
            if (isNew) await db.Database.ExecuteSqlRawAsync("INSERT INTO OrdersRef (OrderID, RefOrderID, IsDelete) VALUES ({0}, {1}, 0)", new object[] { order.OrderId, refId }, ct);
            await SetSourceStatusAsync(db, refId, ct);
        }
    }

    /// <summary>
    /// legacy UpdateRefOrderStatus: after a document is linked to / unlinked from its source, the source status is recalculated.
    /// Default: the source is closed once converted (re-opened when the converting document is deleted).
    /// </summary>
    protected virtual async Task SetSourceStatusAsync(UBDbContext db, long sourceId, CancellationToken ct)
    {
        if (!ClosesSource) return;
        var linked = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM OrdersRef r INNER JOIN Orders o ON o.OrderID = r.OrderID WHERE r.RefOrderID = {0} AND r.IsDelete = 0 AND o.IsDelete = 0", sourceId).ToListAsync(ct);
        await db.Database.ExecuteSqlRawAsync("UPDATE Orders SET OrderStatus = {0} WHERE OrderID = {1} AND IsCancel = 0", new object[] { linked.FirstOrDefault() > 0 ? "Close" : "Open", sourceId }, ct);
    }

    private async Task LoadRefsAsync(OrderHeader o, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var refs = await db.Database.SqlQueryRaw<OrderRefRow>(
            "SELECT r.RefOrderID AS RefOrderId, o.OrderCode AS OrderCode FROM OrdersRef r INNER JOIN Orders o ON o.OrderID = r.RefOrderID " +
            "WHERE r.OrderID = {0} AND r.IsDelete = 0 AND o.IsDelete = 0 ORDER BY o.OrderCode", o.OrderId).ToListAsync(ct);
        o.RefOrderIds = refs.Select(x => x.RefOrderId).ToList();
        o.RefOrderCodes = string.Join(", ", refs.Select(x => x.OrderCode));
        if (UpdatesReserve)
        {
            var rs = await db.Database.SqlQueryRaw<OrderRefRow>(
                "SELECT r.RefReserveID AS RefOrderId, o.OrderCode AS OrderCode FROM OrdersRef r INNER JOIN Orders o ON o.OrderID = r.RefReserveID " +
                "WHERE r.OrderID = {0} AND r.IsDelete = 0 AND o.IsDelete = 0 ORDER BY o.OrderCode", o.OrderId).ToListAsync(ct);
            o.RefReserveIds = rs.Select(x => x.RefOrderId).ToList();
            o.RefReserveCodes = string.Join(", ", rs.Select(x => x.OrderCode));
        }
    }

    private static string SourceRefTable(long tableId) => tableId switch { 35 => "Quotation", 103 => "Quotation2", 53 => "Reserve", 34 => "SellOrders", 39 => "Invoice", 41 => "Shiping", 73 => "Borrow", 111 => "InvoiceOnline", 116 => "InvoiceAbb", 48 => "PurchaseOrder", 58 => "InvoiceBuy", 74 => "ShipingBuy", 54 => "AddCredit", 55 => "ReduceCredit", 67 => "Claim", 68 => "ClaimOut", 101 => "ClaimResult", _ => "" };

    /// <summary>Legacy MakeOrder: prefill a new document from a source document (header + lines).</summary>
    public virtual async Task<OrderHeader?> BuildFromSourceAsync(long sourceId, long sourceTableId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanAdd) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์เพิ่ม{Label}");
        var srcRef = SourceRefTable(sourceTableId);
        if (srcRef == "") throw new InvalidOperationException("ไม่รองรับเอกสารต้นทางนี้");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var q = await db.OrderHeaders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderId == sourceId && x.TableId == sourceTableId && (x.IsDelete ?? 0) == 0, ct);
        if (q is null) return null;
        if ((q.IsCancel ?? 0) == 1) throw new InvalidOperationException("เอกสารต้นทางถูกยกเลิกแล้ว");
        if (!AllowClosedSource && (q.OrderStatus == "Close" || (q.OrderStatus == "Receive" && StockMode == 4))) throw new InvalidOperationException("เอกสารต้นทางถูกแปลงเป็นเอกสารอื่นแล้ว");

        var o = new OrderHeader
        {
            OrderDate = DateTime.Today, ShipingDate = q.ShipingDate, ExpireDate = q.ExpireDate ?? DateTime.Today,
            CustomerId = q.CustomerId, EmpId = q.EmpId, SaleOwnerId = q.SaleOwnerId, CreditRuleId = q.CreditRuleId, VatTypeId = q.VatTypeId,
            CurrencyId = q.CurrencyId, ExchangeRate = q.ExchangeRate, PO = q.PO, PayType = q.PayType, Institute = q.Institute,
            ShipingById = q.ShipingById, ShipingMethodeId = q.ShipingMethodeId, ShipingRuleId = q.ShipingRuleId, BillMedthodId = q.BillMedthodId,
            DiscountPercen = q.DiscountPercen, DiscountAmount = q.DiscountAmount, IsEditVat = q.IsEditVat, VatAmount = q.VatAmount,
            VatPercen = q.VatPercen, Total = q.Total, GrandTotal = q.GrandTotal, Remark = q.Remark, SendBy = q.SendBy,
            IsMass = q.IsMass, IsInActive = 0, IsCancel = 0, OrderStatus = "Open", ClaimRemark = q.ClaimRemark, ClaimResult = q.ClaimResult,
            RefOrderIds = new List<long> { q.OrderId }, RefOrderCodes = q.OrderCode
        };
        var lines = await db.OrderLines.AsNoTracking()
            .Where(x => x.RefId == sourceId && x.RefTable == srcRef && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
            .OrderBy(x => x.Seq).ThenBy(x => x.ProductListId).ToListAsync(ct);
        foreach (var l in lines)
        {
            var code = l.ProductId > 0 ? await db.Products.AsNoTracking().Where(x => x.ProductId == l.ProductId).Select(x => x.ProductCode).FirstOrDefaultAsync(ct) : null;
            o.Lines.Add(new OrderLine
            {
                ProductListId = 0, ProductId = l.ProductId, ProductCode = code, ProductName = l.ProductName, ProductNameExt = l.ProductNameExt,
                UnitId = l.UnitId, UnitMainId = l.UnitMainId, RateUnit = l.RateUnit, AdjustUnit = l.AdjustUnit, Units = l.Units,
                Price = l.Price, Cost = l.Cost, Discount = l.Discount, Total = l.Total, Remark = l.Remark, IsDelete = 0, ClaimRemark = l.ClaimRemark, ClaimResult = l.ClaimResult,
                LocationDtlId = UsesLocation ? await MainLocationAsync(db, l.ProductId ?? 0, ct) : 0
            });
        }
        return o;
    }

    public virtual async Task DeleteAsync(long orderId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanDelete) throw new UnauthorizedAccessException($"คุณไม่มีสิทธิ์ลบ{Label}");
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        var e = await db.OrderHeaders.FirstOrDefaultAsync(x => x.OrderId == orderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct);
        if (e is null) return;
        e.IsDelete = 1; e.ModifiedBy = uid; e.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
        await ReleaseDocumentAsync(db, e, orderId, uid, ct);
        await tr.CommitAsync(ct);
    }

    /// <summary>
    /// Legacy ModeNotApprove (ApproveTX → "ไม่อนุมัติ"): the document stays but is released exactly like a deleted one
    /// (stock returned, source documents re-opened) and gets status NotApprove. No menu permission check: the caller is the approver.
    /// </summary>
    public virtual async Task NotApproveAsync(long orderId, CancellationToken ct = default)
    {
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        var e = await db.OrderHeaders.FirstOrDefaultAsync(x => x.OrderId == orderId && x.TableId == TableId && (x.IsDelete ?? 0) == 0, ct);
        if (e is null) return;
        e.OrderStatus = "NotApprove"; e.ModifiedBy = uid; e.ModifiedTime = DateTime.Now;
        await db.SaveChangesAsync(ct);
        await ReleaseDocumentAsync(db, e, orderId, uid, ct);
        await tr.CommitAsync(ct);
    }

    private async Task ReleaseDocumentAsync(UBDbContext db, OrderHeader e, long orderId, long uid, CancellationToken ct)
    {
        if (StockMode > 0 && (e.IsCancel ?? 0) == 0)
        {
            // legacy ModeDelete: the stock taken by the document is returned
            var live = await db.OrderLines.AsNoTracking().Where(x => x.RefId == orderId && x.RefTable == RefTable && (x.IsDelete ?? 0) == 0 && (x.IsShow ?? 1) == 1)
                .Select(x => new StockLine(x.ProductId ?? 0, x.UnitId ?? 0, x.UnitMainId ?? 0, x.Units ?? 0, x.AdjustUnit ?? 0, x.LocationDtlId ?? 0)).ToListAsync(ct);
            await ApplyStockAsync(db, e, live, e.StockType ?? "", new List<StockLine>(), "", uid, ct);
        }
        if ((e.IsCancel ?? 0) == 0 && SnDirection(e.StockType ?? "") != 0)
            await ApplySerialsAsync(db, e, [], [], e.StockType ?? "", "", ct);
        // legacy: deleting a converted document re-opens its source documents
        if (HasTaxLines) await TaxOrderStore.DeleteAllAsync(db, orderId, ct);
        List<long> reserves = [];
        if (UpdatesReserve) reserves = await db.Database.SqlQueryRaw<long>("SELECT RefReserveID AS Value FROM OrdersRef WHERE OrderID = {0} AND RefReserveID > 0", orderId).ToListAsync(ct);
        var sources = await db.Database.SqlQueryRaw<long>("SELECT RefOrderID AS Value FROM OrdersRef WHERE OrderID = {0} AND IsDelete = 0", orderId).ToListAsync(ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM OrdersRef WHERE OrderID = {0}", new object[] { orderId }, ct);
        foreach (var src in sources) await SetSourceStatusAsync(db, src, ct);
        foreach (var rid in reserves) await MakePoFlow.UpdateReserveStatusAsync(db, rid, ct);
    }

    // ---- serial numbers (legacy OrderSDAO.SaveProductList / SnDAO) ----
    /// <summary>+1 = the document receives serials (stock in, credit / debit note "I"), −1 = it issues them (sales order, note "O"), 0 = none.</summary>
    protected int SnDirection(string stockType)
        => StockMode == 4 ? 1 : TableId == 34 ? -1 : StockMode == 3 && TableId is 54 or 55 ? (stockType == "I" ? 1 : stockType == "O" ? -1 : 0) : 0;   // legacy: S/N only on sales order, stock in, sales credit / debit note

    /// <summary>
    /// Brings the SerialNumber rows of the document in line with the serials typed on its lines. Receiving: rows are New (must not
    /// already exist); issuing: the stock record must be New and becomes Close, the order keeps a 'None' row. Removing a serial
    /// re-opens it (issuing) or is refused when it was already sold (receiving). Runs in the caller's transaction.
    /// </summary>
    private async Task ApplySerialsAsync(UBDbContext db, OrderHeader order, List<OrderLine> savedRows, List<OrderLine> inputLines, string oldType, string newType, CancellationToken ct)
    {
        var oldDir = SnDirection(oldType); var dir = SnDirection(newType);
        var snProducts = await SerialNumberStore.SerialProductIdsAsync(db, savedRows.Select(r => r.ProductId ?? 0), ct);
        var existing = await SerialNumberStore.ForOrderAsync(db, order.OrderId, ct);

        // wanted: (product list id) -> (product id, serials); only for the new direction
        var wanted = new List<(long ListId, long ProductId, string No)>();
        if (dir != 0)
            for (var i = 0; i < savedRows.Count && i < inputLines.Count; i++)
            {
                var row = savedRows[i];
                if (!snProducts.Contains(row.ProductId ?? 0)) continue;
                var list = SerialNumberStore.Parse(inputLines[i].SerialText);
                var dup = list.GroupBy(x => x).FirstOrDefault(g => g.Count() > 1);
                if (dup is not null) throw new InvalidOperationException($"Serial Number ซ้ำ : {dup.Key}");
                if (list.Count != (row.AdjustUnit ?? 0))
                    throw new InvalidOperationException($"รายการ S/N ไม่เท่ากับจำนวนสินค้า : {row.ProductName} (S/N {list.Count} จำนวน {row.AdjustUnit ?? 0})");
                foreach (var no in list) wanted.Add((row.ProductListId, row.ProductId ?? 0, no));
            }

        // removed serials
        foreach (var old in existing.Where(x => !wanted.Any(w => w.ListId == x.ProductListId && w.No == x.No) || dir != oldDir))
        {
            if (oldDir == -1) await SerialNumberStore.SetStatusAsync(db, old.ProductId, old.No, "New", ct);
            else if (oldDir == 1 && await SerialNumberStore.IsClosedAsync(db, old.ProductId, old.No, ct))
                throw new InvalidOperationException($"Serial Number {old.No} ถูกขายไปแล้ว ไม่สามารถแก้ไขหรือลบรายการได้");
            await SerialNumberStore.DeleteRowAsync(db, old.Id, ct);
        }
        var kept = dir != oldDir ? new List<SerialNumberStore.SnRow>() : existing.Where(x => wanted.Any(w => w.ListId == x.ProductListId && w.No == x.No)).ToList();

        // new serials
        foreach (var w in wanted.Where(w => !kept.Any(k => k.ProductListId == w.ListId && k.No == w.No)))
        {
            if (dir == 1)
            {
                if (await SerialNumberStore.ExistsAsync(db, w.ProductId, w.No, false, ct)) throw new InvalidOperationException($"Serial Number ซ้ำ : {w.No}");
                await SerialNumberStore.InsertAsync(db, w.No, order.OrderId, w.ProductId, w.ListId, "New", ct);
            }
            else
            {
                if (!await SerialNumberStore.ExistsAsync(db, w.ProductId, w.No, true, ct)) throw new InvalidOperationException($"ไม่พบ Serial Number : {w.No}");
                await SerialNumberStore.InsertAsync(db, w.No, order.OrderId, w.ProductId, w.ListId, "None", ct);
                await SerialNumberStore.SetStatusAsync(db, w.ProductId, w.No, "Close", ct);
            }
        }
    }

    // ---- stock (legacy OrderSDAO.UpdateStock, mode 1 = sum-stock location) ----
    protected sealed record StockLine(long ProductId, long UnitId, long UnitMainId, long Units, long AdjustUnit, long LocationId);

    private static StockLine ToStock(OrderLine r) => new(r.ProductId ?? 0, r.UnitId ?? 0, r.UnitMainId ?? 0, r.Units ?? 0, r.AdjustUnit ?? 0, r.LocationDtlId ?? 0);

    /// <summary>
    /// Net stock change = old lines given back − new lines taken (legacy OrderSDAO.UpdateStock / CheckIsUseStock).
    /// Mode 1 uses the sum-stock location; mode 2 the location chosen on each line; mode 3 (credit notes) uses the line
    /// location AND the sum location, taking stock out for StockType "O" and returning it for "I". The legacy form takes
    /// AdjustUnit of the ordered unit and, when the main unit differs, Units of the main unit. Runs in the caller's transaction.
    /// </summary>
    private async Task ApplyStockAsync(UBDbContext db, OrderHeader order, List<StockLine> oldLines, string oldType, List<StockLine> newLines, string newType, long uid, CancellationToken ct)
    {
        // the sum-stock location is the one configured on the sales-order running format (legacy SumStockLocationDTLID)
        var sumLoc = await db.RunningFormats.AsNoTracking().Where(x => x.MenuId == 34).Select(x => x.LocationDTLID).FirstOrDefaultAsync(ct) ?? 0;
        if (StockMode == 1 && sumLoc <= 0) throw new InvalidOperationException("กรุณาระบุคลังรวม (หน้า running format)");

        int Sign(string type) => StockMode == 4 ? -1 : StockMode == 3 ? (type == "O" ? 1 : type == "I" ? -1 : 0) : 1;

        var net = new Dictionary<(long Product, long Unit, long Loc, int Sum), long>();
        void Put(long product, long unit, long loc, int sum, long qty)
            => net[(product, unit, loc, sum)] = net.GetValueOrDefault((product, unit, loc, sum)) + qty;
        void Add(StockLine l, int s)
        {
            if (l.ProductId <= 0 || s == 0) return;
            void One(long unit, long qty)
            {
                if (StockMode == 1) { Put(l.ProductId, unit, sumLoc, 1, s * qty); return; }
                Put(l.ProductId, unit, l.LocationId, l.LocationId == sumLoc ? 1 : 0, s * qty);
                if (StockMode >= 3 && l.LocationId != sumLoc) Put(l.ProductId, unit, sumLoc, 1, s * qty);
            }
            One(l.UnitId, l.AdjustUnit);
            if (l.UnitMainId > 0 && l.UnitMainId != l.UnitId) One(l.UnitMainId, l.Units);
        }
        foreach (var l in oldLines) Add(l, +Sign(oldType));
        foreach (var l in newLines) Add(l, -Sign(newType));
        var changes = net.Where(x => x.Value != 0).ToList();
        if (changes.Count == 0) return;
        if (changes.Any(x => x.Key.Loc <= 0)) throw new InvalidOperationException(StockMode >= 3 ? "กรุณาระบุคลังรวม (หน้า running format)" : "กรุณาระบุคลังสินค้าทุกรายการ");

        // stock check – legacy only checks sales orders and credit notes that take stock out (ReduceCredit + "O")
        var check = StockMode == 1 || (StockMode == 3 && (TableId == 55 || TableId == 62) && newType == "O");
        if (check)
        {
            var shortage = new List<string>();
            foreach (var ((product, unit, loc, sum), delta) in changes.Where(x => x.Value < 0 && (StockMode != 3 || x.Key.Sum == 0)))
            {
                var have = (await db.Database.SqlQueryRaw<long>(
                    "SELECT CAST(ISNULL(SUM(Units), 0) AS bigint) AS Value FROM Product_Stock WHERE ProductID = {0} AND UnitID = {1} AND LocationDTLID = {2} AND IsSumStock = {3}",
                    product, unit, loc, sum).ToListAsync(ct)).FirstOrDefault();
                if (have + delta < 0)
                {
                    var code = await db.Products.AsNoTracking().Where(p => p.ProductId == product).Select(p => p.ProductCode).FirstOrDefaultAsync(ct);
                    shortage.Add($"{code} (คงเหลือ {have:N0} ต้องการ {-delta:N0})");
                }
            }
            if (shortage.Count > 0)
                throw new InvalidOperationException("สินค้าในสต๊อกไม่เพียงพอ" + (StockMode == 1 ? " — ควรทำใบสั่งจองแทน" : "") + ": " + string.Join(", ", shortage));
        }

        var userName = await db.AdminUsers.AsNoTracking().Where(x => x.UserId == uid).Select(x => x.UserName).FirstOrDefaultAsync(ct) ?? "";
        foreach (var ((product, unit, loc, sum), delta) in changes)
        {
            var updated = await db.Database.ExecuteSqlRawAsync(
                "UPDATE Product_Stock SET Units = Units + {0} WHERE ProductID = {1} AND UnitID = {2} AND LocationDTLID = {3} AND IsSumStock = {4}",
                new object[] { delta, product, unit, loc, sum }, ct);
            var costType = await db.Products.AsNoTracking().Where(p => p.ProductId == product).Select(p => p.CostType).FirstOrDefaultAsync(ct) ?? 0;
            if (updated == 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO Product_Stock (ProductID, UnitID, LocationDTLID, Units, CostType, Lot, Cost, IsSumStock) VALUES ({0}, {1}, {2}, {3}, {4}, 1, 0, {5})",
                    new object[] { product, unit, loc, delta, costType, sum }, ct);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Product_Stock_Log (ProductID, UnitID, LocationDTLID, Units, CostType, Lot, Cost, IsSumStock, OrderID, OrderCode, OrderBy) VALUES ({0}, {1}, {2}, {3}, {4}, 1, 0, {5}, {6}, {7}, {8})",
                new object[] { product, unit, loc, delta, costType, sum, order.OrderId, order.OrderCode ?? "", userName }, ct);
        }
    }

    private static async Task<long> MainLocationAsync(UBDbContext db, long productId, CancellationToken ct)
        => productId <= 0 ? 0 : await db.Set<ProductLocationS>().AsNoTracking()
            .Where(l => l.RefId == productId && l.IsMain == "Y" && l.IsDelete == 0).Select(l => l.LocationDetailId).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<CustomerLookupOption>> GetLocationOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var sumId = await UB.Web.Services.Product.ProductService.SumLocationIdAsync(db, ct);
        return await db.LocationDetails.AsNoTracking().Where(x => x.LocationDetailId != sumId).OrderBy(x => x.IdCode)
            .Select(x => new CustomerLookupOption { Id = x.LocationDetailId, Text = (x.IdCode ?? "") + " - " + (x.NameThai ?? "") }).ToListAsync(ct);
    }

    // ---- lookups ----
    public async Task<IReadOnlyList<QuotationProductOption>> SearchProductsAsync(string? text, long customerId = 0, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var q = db.Products.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0);
        if (!string.IsNullOrWhiteSpace(text))
        {
            var k = text.Trim();
            q = q.Where(x => (x.ProductCode ?? "").Contains(k) || (x.ProductName ?? "").Contains(k) || (x.BarCode ?? "").Contains(k));
        }
        var found = await q.OrderBy(x => x.ProductCode).Take(20)
            .Select(x => new QuotationProductOption { ProductId = x.ProductId, Code = x.ProductCode ?? "", Name = x.ProductName ?? "", UnitId = x.UnitMainId ?? 0, Price = x.PriceStandard ?? 0,
                IsSn = x.IsSN == 1, LocationId = db.Set<ProductLocationS>().Where(l => l.RefId == x.ProductId && l.IsMain == "Y" && l.IsDelete == 0).Select(l => l.LocationDetailId).FirstOrDefault() })
            .ToListAsync(ct);
        // price: the customer's own agreed price (ระบบแจ้งราคาขาย / ซื้อ) when there is one, otherwise the product's standard price.
        // Legacy order was: agreed price -> price tier of the customer's price criterion -> standard price; the tiers are not used any more.
        var party = new List<long>();
        if (customerId > 0)
        {
            var parent = await db.Customers.AsNoTracking().Where(c => c.CustomerId == customerId).Select(c => c.CompanyRelateId).FirstOrDefaultAsync(ct);
            if (parent.GetValueOrDefault() > 0) party.Add(parent!.Value);   // the company's price first, as legacy did for a person of a company
            party.Add(customerId);
        }
        var table = IsBuyDoc ? "InformPriceBuy" : "InformPrice";
        foreach (var f in found)
        {
            f.Cost = await ProductCost.LatestAsync(db, f.ProductId, ct);
            foreach (var pid in party)
            {
                var agreed = (await db.Database.SqlQueryRaw<decimal>(
                    "SELECT TOP 1 CAST(ISNULL(PriceInform, 0) AS decimal(18,4)) AS Value FROM " + table + " WHERE CustomerID = {0} AND ProductID = {1} AND IsDelete = 0 AND ISNULL(IsInActive, 0) = 0 ORDER BY InformPriceID DESC", pid, f.ProductId).ToListAsync(ct)).FirstOrDefault();
                if (agreed > 0) { f.Price = agreed; break; }
            }
        }
        return found;
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetUnitOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Units.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.CodeThai).Select(x => new CustomerLookupOption { Id = x.UnitId, Text = x.CodeThai ?? x.CodeEng ?? "" }).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<VatTypeEntity>> GetVatTypesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.VatTypes.AsNoTracking().Where(x => x.IsDelete == 0 && x.IsInActive == 0).OrderBy(x => x.VatTypeCode).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CurrencyEntity>> GetCurrenciesAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Currencies.AsNoTracking().Where(x => x.IsDelete == 0 && x.IsInActive == 0).OrderBy(x => x.CurrencyCode).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetSaleOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Employees.AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0 && (x.IsInActive ?? 0) == 0)
            .OrderBy(x => x.EmpCode)
            .Select(x => new CustomerLookupOption { Id = x.EmpId, Text = (x.EmpCode ?? "") + " - " + (x.Firstname ?? "") + " " + (x.LastName ?? "") })
            .ToListAsync(ct);
    }

    public async Task<CustomerEntity?> GetCustomerDefaultsAsync(long customerId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == customerId, ct);
    }

    /// <summary>
    /// Legacy approval rules on a new document: (1) the company flag IsApprove* for this document type, (2) sales order / reserve
    /// over the customer credit (or customer on hold), (3) invoice / shipping below the company minimum amount.
    /// Returns the ApproveTX rows to create: type 1 = document approval, type 2 = limit approval.
    /// </summary>
    private async Task<List<(int Type, string Remark)>> CheckApprovalsAsync(UBDbContext db, OrderHeader e, CancellationToken ct)
    {
        var result = new List<(int, string)>();
        var s = await _auth.GetAuthenticationStateAsync();
        long.TryParse(s.User.FindFirst("CompanyId")?.Value, out var companyId);
        var co = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => companyId > 0 ? x.CompanyId == companyId : x.IsMainCompany == 1, ct);
        if (co is null) return result;
        var t = TableId;
        var needApprove = t switch
        {
            34 => co.IsApproveSellOrder, 53 => co.IsApproveReserve, 35 => co.IsApproveQua, 48 => co.IsApproveBuyOrder,
            39 or 111 or 116 => co.IsApproveInvoice, 41 => co.IsApproveShiping, 73 => co.IsApproveBorrow, _ => 0
        } == 1;
        if (needApprove) result.Add((1, "อนุมัติรายการ"));

        var grand = e.GrandTotal ?? 0;
        var checkCredit = (t == 34 && co.CheckLimitSellOrder == 1) || (t == 53 && co.CheckLimitReserve == 1);
        if (checkCredit && (e.CustomerId ?? 0) > 0)
        {
            var cus = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == e.CustomerId, ct);
            if (cus is not null)
            {
                var credit = cus.CreditAmount ?? 0;
                if ((cus.CreditGroupId ?? 0) > 0)
                    credit = (await db.CreditGroups.AsNoTracking().Where(x => x.CreditGroupId == cus.CreditGroupId).Select(x => x.CreditAmount).FirstOrDefaultAsync(ct)) ?? 0;
                if (cus.IsHoldButget == 1) result.Add((2, "ระงับวงเงิน"));
                else if (credit > 0 && grand > credit) result.Add((2, $"เกินวงเงิน [{grand:N2} / {credit:N2}]"));
            }
        }
        var checkMin = (t is 39 or 111 or 116 && co.CheckLimitInvoice == 1) || (t == 41 && co.CheckLimitShiping == 1);
        if (checkMin && grand < (co.UnderLimit ?? 0)) result.Add((2, $"เกณฑ์ขั้นต่ำ [{grand:N2} / {(co.UnderLimit ?? 0):N2}]"));
        return result;
    }

    protected async Task<long> CurrentUserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }
}

internal sealed class OrderRefRow { public long RefOrderId { get; set; } public string? OrderCode { get; set; } }
