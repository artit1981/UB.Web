using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Reports;

/// <summary>One line of the monthly VAT report (legacy frmTaxReport).</summary>
public sealed class TaxSellRow
{
    public long OrderId { get; set; }
    public DateTime? OrderDate { get; set; }
    public string DocNo { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerTaxId { get; set; } = "";
    public bool IsMain { get; set; }
    public string Branch { get; set; } = "";
    public decimal Total { get; set; }
    public decimal Vat { get; set; }
}

/// <summary>One withholding-tax certificate number (legacy frmTaxAtSellReport grid).</summary>
public sealed class TaxAtSellRow
{
    public long OrderId { get; set; }          // last order of the group (the one printed)
    public string TaxNumber { get; set; } = "";
    public string OrderCodes { get; set; } = "";
    public decimal TaxTotal { get; set; }
    public decimal TaxAmount { get; set; }
}

public sealed class TaxCertificateLine
{
    public long TaxTypeId { get; set; }
    public string TypeName { get; set; } = "";
    public DateTime? Date { get; set; }
    public decimal Total { get; set; }
    public decimal Tax { get; set; }
}

/// <summary>Withholding-tax certificate (legacy rptTaxAtPay): payer = our company, payee = the customer / supplier of the document.</summary>
public sealed class TaxCertificate
{
    public string CompanyName { get; set; } = "";
    public string CompanyAddress { get; set; } = "";
    public string CompanyTaxId { get; set; } = "";
    public string PayeeName { get; set; } = "";
    public string PayeeAddress { get; set; } = "";
    public string PayeeTaxId { get; set; } = "";
    public string TaxNumber { get; set; } = "";
    public string Condition { get; set; } = "";
    public string Section { get; set; } = "";
    public string TaxKind { get; set; } = "";
    public DateTime ReportDate { get; set; }
    public List<TaxCertificateLine> Lines { get; set; } = new();
    public decimal Total => Lines.Sum(x => x.Total);
    public decimal Tax => Lines.Sum(x => x.Tax);
    public string TaxText => ThaiBahtText.Convert(Tax);
}

public interface ITaxReportService
{
    /// <param name="kind">S = sales tax, A = abbreviated sales tax, B = purchase tax</param>
    Task<IReadOnlyList<TaxSellRow>> GetTaxSellAsync(int month, int year, string kind, CancellationToken ct = default);
    Task<IReadOnlyList<TaxAtSellRow>> GetTaxAtSellAsync(DateTime from, DateTime to, long customerId, CancellationToken ct = default);
    Task<TaxCertificate?> GetCertificateAsync(long orderId, string taxNumber, DateTime reportDate, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetPartyOptionsAsync(CancellationToken ct = default);
    Task<(string Name, string Address, string TaxId)> GetCompanyAsync(CancellationToken ct = default);
}

public sealed class TaxReportService : ITaxReportService
{
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public TaxReportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task RequireAsync(string route)
    {
        var p = await _permission.GetAsync(route);
        if (p is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานรายงานนี้");
    }

    // legacy frmTaxReport.PrintReport
    public async Task<IReadOnlyList<TaxSellRow>> GetTaxSellAsync(int month, int year, string kind, CancellationToken ct = default)
    {
        await RequireAsync("/report/tax-sell");
        if (year > 2500) year -= 543;
        var (t1, t2, t3, t4) = kind == "B" ? (58L, 59L, 62L, 61L) : kind == "A" ? (116L, 116L, 116L, 116L) : (39L, 111L, 55L, 54L);   // plain comparisons: SQL Server 2012
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await (from o in db.OrderHeaders.AsNoTracking()
                          where (o.IsDelete ?? 0) == 0 && (o.VatAmount ?? 0) > 0 && (o.IsInActive ?? 0) == 0
                                && o.TaxMonthYear != null && o.TaxMonthYear.Value.Month == month && o.TaxMonthYear.Value.Year == year
                                && (o.TableId == t1 || o.TableId == t2 || o.TableId == t3 || o.TableId == t4)
                          join c in db.Customers.AsNoTracking() on o.CustomerId equals (long?)c.CustomerId into cj
                          from c in cj.DefaultIfEmpty()
                          orderby o.OrderDate, o.OrderCode
                          select new { o, c }).ToListAsync(ct);
        var histIds = rows.Where(x => x.c?.HistoryId > 0).Select(x => x.c!.HistoryId!.Value).Distinct().ToList();
        var taxIds = new Dictionary<long, string>();
        foreach (var id in histIds)
            taxIds[id] = await db.Set<History>().AsNoTracking().Where(h => h.HistoryId == id).Select(h => h.TaxId).FirstOrDefaultAsync(ct) ?? "";
        return rows.Select(x =>
        {
            var credit = x.o.TableId is 55 or 62;                // legacy: credit notes are negative
            var sign = credit ? -1m : 1m;
            var c = x.c;
            var buy = kind == "B" && !string.IsNullOrEmpty(x.o.InvoiceSuplierId);
            return new TaxSellRow
            {
                OrderId = x.o.OrderId, OrderDate = x.o.OrderDate,
                DocNo = buy ? x.o.InvoiceSuplierId! : x.o.OrderCode ?? "",
                CustomerName = c is null ? "" : !string.IsNullOrWhiteSpace(c.CompanyName) ? c.CompanyName! : $"{c.Title}{c.Firstname} {c.LastName}".Trim(),
                CustomerTaxId = c?.HistoryId > 0 && taxIds.TryGetValue(c.HistoryId.Value, out var t) ? t : "",
                IsMain = c?.IsMainCompany == 1,                  // legacy flag is inverted: 1 = head office
                Branch = c?.IsMainCompany == 1 ? "" : c?.Branch ?? "",
                Total = ((x.o.Total ?? 0) - (x.o.DiscountAmount ?? 0)) * sign,
                Vat = (x.o.VatAmount ?? 0) * sign
            };
        }).ToList();
    }

    private sealed class TaxAtRow
    {
        public long OrderId { get; set; }
        public string TaxNumber { get; set; } = "";
        public string OrderCode { get; set; } = "";
        public decimal TaxTotal { get; set; }
        public decimal TaxAmount { get; set; }
    }

    // legacy frmTaxAtSellReport.btnFind_Click (deleted tax lines are not counted)
    public async Task<IReadOnlyList<TaxAtSellRow>> GetTaxAtSellAsync(DateTime from, DateTime to, long customerId, CancellationToken ct = default)
    {
        await RequireAsync("/report/tax-at-sell");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<TaxAtRow>(
            "SELECT CAST(o.OrderID AS bigint) AS OrderId, ISNULL(o.TaxNumber, '') AS TaxNumber, ISNULL(o.OrderCode, '') AS OrderCode, " +
            "CAST(SUM(ISNULL(t.TaxTotal, 0)) AS decimal(18,2)) AS TaxTotal, CAST(SUM(ISNULL(t.TaxAmount, 0)) AS decimal(18,2)) AS TaxAmount " +
            "FROM Orders o INNER JOIN TaxOrder t ON t.RefOrderID = o.OrderID AND t.IsDelete = 0 " +
            "WHERE o.IsDelete = 0 AND ({0} = 0 OR o.CustomerID = {0}) AND o.OrderDate BETWEEN {1} AND {2} " +
            "GROUP BY o.OrderID, o.TaxNumber, o.OrderCode ORDER BY o.TaxNumber, o.OrderCode", customerId, from.Date, to.Date).ToListAsync(ct);
        var list = new List<TaxAtSellRow>();
        foreach (var r in rows)
        {
            var g = list.FirstOrDefault(x => x.TaxNumber == r.TaxNumber);
            if (g is null) list.Add(new TaxAtSellRow { OrderId = r.OrderId, TaxNumber = r.TaxNumber, OrderCodes = r.OrderCode, TaxTotal = r.TaxTotal, TaxAmount = r.TaxAmount });
            else { g.OrderId = r.OrderId; g.OrderCodes += "," + r.OrderCode; g.TaxTotal += r.TaxTotal; g.TaxAmount += r.TaxAmount; }
        }
        return list;
    }

    private sealed class CertRow
    {
        public long TaxTypeId { get; set; }
        public DateTime? OrderDate { get; set; }
        public string OtherTax { get; set; } = "";
        public decimal TaxTotal { get; set; }
        public decimal TaxAmount { get; set; }
    }

    // legacy frmPreReport.PrintTaxAtPay (1004) + TaxOrderDAO.GetDataTableByTaxNo
    public async Task<TaxCertificate?> GetCertificateAsync(long orderId, string taxNumber, DateTime reportDate, CancellationToken ct = default)
    {
        await RequireAsync("/report/tax-at-sell");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var order = await db.OrderHeaders.AsNoTracking().FirstOrDefaultAsync(x => x.OrderId == orderId && (x.IsDelete ?? 0) == 0, ct);
        if (order is null) return null;
        var m = new TaxCertificate { TaxNumber = taxNumber, ReportDate = reportDate, Condition = order.TaxCondition ?? "", Section = order.TaxSection ?? "", TaxKind = order.TaxType ?? "" };

        var (cn, ca, ct2) = await GetCompanyAsync(ct);
        m.CompanyName = cn; m.CompanyAddress = ca; m.CompanyTaxId = ct2;

        var cust = order.CustomerId > 0 ? await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.CustomerId == order.CustomerId, ct) : null;
        if (cust is not null)
        {
            m.PayeeName = !string.IsNullOrWhiteSpace(cust.CompanyName) ? cust.CompanyName! : $"{cust.Title}{cust.Firstname} {cust.LastName}".Trim();
            var a = cust.AddressId > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == cust.AddressId, ct) : null;
            m.PayeeAddress = QuotationService.FormatAddress(a);
            if (cust.HistoryId > 0)
                m.PayeeTaxId = await db.Set<History>().AsNoTracking().Where(h => h.HistoryId == cust.HistoryId).Select(h => h.TaxId).FirstOrDefaultAsync(ct) ?? "";
        }

        var types = await TaxOrderStore.TypesAsync(db, ct);
        var rows = await db.Database.SqlQueryRaw<CertRow>(
            "SELECT CAST(t.TaxTypeID AS bigint) AS TaxTypeId, MAX(o.OrderDate) AS OrderDate, MAX(ISNULL(t.OtherTax, '')) AS OtherTax, " +
            "CAST(SUM(ISNULL(t.TaxTotal, 0)) AS decimal(18,2)) AS TaxTotal, CAST(SUM(ISNULL(t.TaxAmount, 0)) AS decimal(18,2)) AS TaxAmount " +
            "FROM Orders o INNER JOIN TaxOrder t ON t.RefOrderID = o.OrderID AND t.IsDelete = 0 " +
            "WHERE o.IsDelete = 0 AND o.TaxNumber = {0} GROUP BY t.TaxTypeID ORDER BY t.TaxTypeID", taxNumber).ToListAsync(ct);
        foreach (var r in rows)
        {
            var name = types.FirstOrDefault(x => x.Id == r.TaxTypeId)?.Text ?? "";
            if (r.TaxTypeId == TaxOrderLineOther && r.OtherTax != "") name = r.OtherTax;
            m.Lines.Add(new TaxCertificateLine { TaxTypeId = r.TaxTypeId, TypeName = name, Date = r.OrderDate, Total = r.TaxTotal, Tax = r.TaxAmount });
        }
        return m;
    }
    private const long TaxOrderLineOther = UB.Web.Models.Quotation.TaxOrderLine.OtherTypeId;

    public async Task<IReadOnlyList<CustomerLookupOption>> GetPartyOptionsAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Set<UB.Web.Data.Entities.Customer>().AsNoTracking().Where(x => (x.IsDelete ?? 0) == 0)
            .OrderBy(x => x.CustomerCode)
            .Select(x => new CustomerLookupOption { Id = x.CustomerId, Text = (x.CustomerCode ?? "") + " - " + ((x.CompanyName ?? "") == "" ? ((x.Title ?? "") + (x.Firstname ?? "") + " " + (x.LastName ?? "")) : x.CompanyName) })
            .ToListAsync(ct);
    }

    public async Task<(string Name, string Address, string TaxId)> GetCompanyAsync(CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var state = await _auth.GetAuthenticationStateAsync();
        long.TryParse(state.User.FindFirst("UB.CompanyId")?.Value, out var companyId);
        var company = await db.Companies.AsNoTracking().FirstOrDefaultAsync(x => companyId > 0 ? x.CompanyId == companyId : x.IsMainCompany == 1, ct);
        if (company is null) return ("", "", "");
        var a = company.AddressId > 0 ? await db.Addresses.AsNoTracking().FirstOrDefaultAsync(x => x.AddressId == company.AddressId, ct) : null;
        return (company.CompanyName ?? "", QuotationService.FormatAddress(a), company.TaxId ?? "");
    }
}
