using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.InformPrice;

/// <summary>Supplier that has a purchase price list.</summary>
public sealed class InformPriceBuyAgency
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

/// <summary>One product of a supplier's purchase price list.</summary>
public sealed class InformPriceBuyRow
{
    public long InformPriceId { get; set; }
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public decimal PriceInform { get; set; }
    public decimal Discount { get; set; }
    public decimal PriceStandard { get; set; }
    public decimal Price1 { get; set; }
    public decimal Price2 { get; set; }
    public decimal Price3 { get; set; }
    public decimal Stock { get; set; }
    public bool Selected { get; set; }
}

public interface IInformPriceBuyService
{
    Task<IReadOnlyList<InformPriceBuyAgency>> GetAgenciesAsync(string? search, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetAgencyOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<InformPriceBuyRow>> GetRowsAsync(long agencyId, long groupId, string? search, CancellationToken ct = default);
    Task SaveAsync(long agencyId, IReadOnlyList<InformPriceBuyRow> rows, CancellationToken ct = default);
    Task DeleteAsync(long agencyId, CancellationToken ct = default);
}

/// <summary>
/// ระบบแจ้งราคาซื้อ (legacy frmInformPriceBuy / InformPriceBuyDAO): a per-supplier purchase price list.
/// Table InformPriceBuy(InformPriceID, CustomerID = supplier, ProductID, PriceInform, Discount, CreateBy, CreateTime, IsInActive, IsDelete).
/// Like the sales version: only ticked rows are saved, delete removes the supplier's rows physically.
/// </summary>
public sealed class InformPriceBuyService : IInformPriceBuyService
{
    private const string Route = "/inform-price-buy";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public InformPriceBuyService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task<MenuItemModel> RequireAsync()
        => await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานระบบแจ้งราคาซื้อ");

    private sealed class AgencyRow { public long Id { get; set; } public string? Code { get; set; } public string? Name { get; set; } }
    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class PriceRow
    {
        public long InformPriceId { get; set; }
        public long ProductId { get; set; }
        public string? ProductCode { get; set; }
        public string? ProductName { get; set; }
        public decimal PriceInform { get; set; }
        public decimal Discount { get; set; }
        public decimal PriceStandard { get; set; }
        public decimal Price1 { get; set; }
        public decimal Price2 { get; set; }
        public decimal Price3 { get; set; }
        public decimal Stock { get; set; }
    }

    private const string NameSql = "CASE WHEN ISNULL(c.CompanyName, '') = '' THEN ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') ELSE c.CompanyName END";

    public async Task<IReadOnlyList<InformPriceBuyAgency>> GetAgenciesAsync(string? search, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<AgencyRow>(
            "SELECT CAST(i.CustomerID AS bigint) AS Id, c.CustomerCode AS Code, " + NameSql + " AS Name " +
            "FROM InformPriceBuy i LEFT OUTER JOIN Customer c ON c.CustomerID = i.CustomerID WHERE i.IsDelete = 0 " +
            "GROUP BY i.CustomerID, c.CustomerCode, c.CompanyName, c.Title, c.Firstname, c.LastName ORDER BY Name").ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.Code ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.Name ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new InformPriceBuyAgency { Id = r.Id, Code = r.Code ?? "", Name = (r.Name ?? "").Trim() }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetAgencyOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(c.CustomerID AS bigint) AS Id, ISNULL(c.CustomerCode, '') + ' ' + " + NameSql + " AS Text " +
            "FROM Customer c WHERE c.IsDelete = 0 AND c.IsInActive = 0 AND c.CustomerType = 'Agency' ORDER BY c.CustomerCode").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    // legacy LoadData: the supplier's own rows plus every other product with zero price (so new products can be added)
    public async Task<IReadOnlyList<InformPriceBuyRow>> GetRowsAsync(long agencyId, long groupId, string? search, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<PriceRow>(
            "SELECT CAST(ISNULL(i.InformPriceID, 0) AS bigint) AS InformPriceId, CAST(p.ProductID AS bigint) AS ProductId, p.ProductCode, p.ProductName, " +
            "CAST(ISNULL(i.PriceInform, 0) AS decimal(18,4)) AS PriceInform, CAST(ISNULL(i.Discount, 0) AS decimal(18,4)) AS Discount, " +
            "CAST(ISNULL(p.PriceStandard, 0) AS decimal(18,4)) AS PriceStandard, CAST(ISNULL(p.Price1, 0) AS decimal(18,4)) AS Price1, " +
            "CAST(ISNULL(p.Price2, 0) AS decimal(18,4)) AS Price2, CAST(ISNULL(p.Price3, 0) AS decimal(18,4)) AS Price3, " +
            "CAST(ISNULL((SELECT SUM(s.Units) FROM Product_Stock s WHERE s.ProductID = p.ProductID AND s.IsSumStock = 1), 0) AS decimal(18,4)) AS Stock " +
            "FROM Product p LEFT OUTER JOIN InformPriceBuy i ON i.ProductID = p.ProductID AND i.CustomerID = {0} AND i.IsDelete = 0 " +
            "WHERE p.IsDelete = 0 AND ({1} = 0 OR p.ProductGroupID = {1}) ORDER BY p.ProductCode, p.ProductName",
            agencyId, groupId).ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.ProductCode ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.ProductName ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new InformPriceBuyRow
            {
                InformPriceId = r.InformPriceId, ProductId = r.ProductId, ProductCode = r.ProductCode ?? "", ProductName = r.ProductName ?? "",
                PriceInform = r.PriceInform, Discount = r.Discount, PriceStandard = r.PriceStandard, Price1 = r.Price1, Price2 = r.Price2, Price3 = r.Price3,
                Stock = r.Stock, Selected = r.InformPriceId > 0
            }).ToList();
    }

    public async Task SaveAsync(long agencyId, IReadOnlyList<InformPriceBuyRow> rows, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        if (agencyId <= 0) throw new InvalidOperationException("กรุณาระบุเจ้าหนี้");
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in rows.Where(x => x.Selected && x.ProductId > 0))
        {
            if (r.InformPriceId == 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO InformPriceBuy (CustomerID, ProductID, PriceInform, Discount, CreateBy, CreateTime, IsInActive, IsDelete) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, 0, 0)",
                    new object[] { agencyId, r.ProductId, r.PriceInform, r.Discount, uid, DateTime.Now }, ct);
            else
                await db.Database.ExecuteSqlRawAsync("UPDATE InformPriceBuy SET PriceInform = {0}, Discount = {1} WHERE InformPriceID = {2}",
                    new object[] { r.PriceInform, r.Discount, r.InformPriceId }, ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task DeleteAsync(long agencyId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูล");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM InformPriceBuy WHERE CustomerID = {0}", new object[] { agencyId }, ct);   // legacy deletes physically
    }

    private async Task<long> CurrentUserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }
}
