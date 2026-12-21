using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using UB.Web.Data.Context;
using UB.Web.Models.Common;
using UB.Web.Models.Customer;
using UB.Web.Services.Common;

namespace UB.Web.Services.InformPrice;

/// <summary>Customer that has a price list (legacy InformPriceDAO.GetDataTable).</summary>
public sealed class InformPriceCustomer
{
    public long Id { get; set; }
    public string CustomerCode { get; set; } = "";
    public string Customer { get; set; } = "";
    public string CustomerType { get; set; } = "";
}

/// <summary>One product of a customer's price list (legacy grid row).</summary>
public sealed class InformPriceRow
{
    public long InformPriceId { get; set; }
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public decimal PriceInform { get; set; }
    public decimal CostAdjust { get; set; }
    public decimal PriceOnline { get; set; }
    public decimal PriceStandard { get; set; }
    public decimal Price1 { get; set; }
    public decimal Price2 { get; set; }
    public decimal Price3 { get; set; }
    public decimal Price4 { get; set; }
    public decimal Price5 { get; set; }
    public decimal Price6 { get; set; }
    public decimal Stock { get; set; }
    public string? Remark { get; set; }
    public bool Selected { get; set; }
}

public interface IInformPriceService
{
    Task<IReadOnlyList<InformPriceCustomer>> GetCustomersAsync(string? search, CancellationToken ct = default);
    Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<InformPriceRow>> GetRowsAsync(long customerId, long groupId, string? search, CancellationToken ct = default);
    Task SaveAsync(long customerId, IReadOnlyList<InformPriceRow> rows, CancellationToken ct = default);
    Task DeleteAsync(long customerId, CancellationToken ct = default);
}

/// <summary>
/// ระบบแจ้งราคาขาย (legacy frmInformPrice / InformPriceDAO): a per-customer price list.
/// Table InformPrice(InformPriceID, CustomerID, ProductID, PriceInform, CostAdjust, PriceOnline, CreateBy, CreateTime, IsInActive, IsDelete).
/// Legacy only saves the rows the user ticked; delete removes the customer's rows physically.
/// </summary>
public sealed class InformPriceService : IInformPriceService
{
    private const string Route = "/inform-price";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public InformPriceService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    private async Task<MenuItemModel> RequireAsync()
        => await _permission.GetAsync(Route) ?? throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานระบบแจ้งราคาขาย");

    private sealed class CustRow { public long Id { get; set; } public string? CustomerCode { get; set; } public string? Customer { get; set; } public string? CustomerType { get; set; } }
    private sealed class OptRow { public long Id { get; set; } public string? Text { get; set; } }
    private sealed class PriceRow
    {
        public long InformPriceId { get; set; }
        public long ProductId { get; set; }
        public string? ProductCode { get; set; }
        public string? ProductName { get; set; }
        public decimal PriceInform { get; set; }
        public decimal CostAdjust { get; set; }
        public decimal PriceOnline { get; set; }
        public decimal PriceStandard { get; set; }
        public decimal Price1 { get; set; }
        public decimal Price2 { get; set; }
        public decimal Price3 { get; set; }
        public decimal Price4 { get; set; }
        public decimal Price5 { get; set; }
        public decimal Price6 { get; set; }
        public decimal Stock { get; set; }
        public string? Remark { get; set; }
    }

    public async Task<IReadOnlyList<InformPriceCustomer>> GetCustomersAsync(string? search, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<CustRow>(
            "SELECT CAST(i.CustomerID AS bigint) AS Id, c.CustomerCode, " +
            "CASE WHEN ISNULL(c.CompanyName, '') = '' THEN ISNULL(c.Title, '') + ISNULL(c.Firstname, '') + ' ' + ISNULL(c.LastName, '') ELSE c.CompanyName END AS Customer, " +
            "CAST(MAX(c.CustomerType) AS nvarchar(50)) AS CustomerType " +
            "FROM InformPrice i LEFT OUTER JOIN Customer c ON c.CustomerID = i.CustomerID " +
            "WHERE i.IsDelete = 0 " +
            "GROUP BY i.CustomerID, c.CustomerCode, c.CompanyName, c.Title, c.Firstname, c.LastName " +
            "ORDER BY c.CustomerCode, Customer").ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.CustomerCode ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.Customer ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new InformPriceCustomer { Id = r.Id, CustomerCode = r.CustomerCode ?? "", Customer = (r.Customer ?? "").Trim(), CustomerType = r.CustomerType ?? "" }).ToList();
    }

    public async Task<IReadOnlyList<CustomerLookupOption>> GetCustomerOptionsAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<OptRow>(
            "SELECT CAST(CustomerID AS bigint) AS Id, ISNULL(CustomerCode, '') + ' ' + " +
            "CASE WHEN ISNULL(CompanyName, '') = '' THEN ISNULL(Title, '') + ISNULL(Firstname, '') + ' ' + ISNULL(LastName, '') ELSE CompanyName END AS Text " +
            "FROM Customer WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CustomerCode").ToListAsync(ct);
        return rows.Select(r => new CustomerLookupOption { Id = r.Id, Text = (r.Text ?? "").Trim() }).ToList();
    }

    // legacy LoadData: customer's own rows first, then every other product with zero prices (so new products can be added)
    public async Task<IReadOnlyList<InformPriceRow>> GetRowsAsync(long customerId, long groupId, string? search, CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var rows = await db.Database.SqlQueryRaw<PriceRow>(
            "SELECT CAST(ISNULL(i.InformPriceID, 0) AS bigint) AS InformPriceId, CAST(p.ProductID AS bigint) AS ProductId, " +
            "p.ProductCode, p.ProductName, CAST(ISNULL(i.PriceInform, 0) AS decimal(18,4)) AS PriceInform, CAST(ISNULL(i.CostAdjust, 0) AS decimal(18,4)) AS CostAdjust, " +
            "CAST(ISNULL(i.PriceOnline, 0) AS decimal(18,4)) AS PriceOnline, CAST(ISNULL(p.PriceStandard, 0) AS decimal(18,4)) AS PriceStandard, " +
            "CAST(ISNULL(p.Price1, 0) AS decimal(18,4)) AS Price1, CAST(ISNULL(p.Price2, 0) AS decimal(18,4)) AS Price2, CAST(ISNULL(p.Price3, 0) AS decimal(18,4)) AS Price3, " +
            "CAST(ISNULL(p.Price4, 0) AS decimal(18,4)) AS Price4, CAST(ISNULL(p.Price5, 0) AS decimal(18,4)) AS Price5, CAST(ISNULL(p.Price6, 0) AS decimal(18,4)) AS Price6, " +
            "CAST(ISNULL((SELECT SUM(s.Units) FROM Product_Stock s WHERE s.ProductID = p.ProductID AND s.IsSumStock = 1), 0) AS decimal(18,4)) AS Stock, p.Remark " +
            "FROM Product p LEFT OUTER JOIN InformPrice i ON i.ProductID = p.ProductID AND i.CustomerID = {0} AND i.IsDelete = 0 " +
            "WHERE p.IsDelete = 0 AND ({1} = 0 OR p.ProductGroupID = {1}) ORDER BY p.ProductCode, p.ProductName",
            customerId, groupId).ToListAsync(ct);
        var s = (search ?? "").Trim();
        return rows.Where(r => s.Length == 0 || (r.ProductCode ?? "").Contains(s, StringComparison.OrdinalIgnoreCase) || (r.ProductName ?? "").Contains(s, StringComparison.OrdinalIgnoreCase))
            .Select(r => new InformPriceRow
            {
                InformPriceId = r.InformPriceId, ProductId = r.ProductId, ProductCode = r.ProductCode ?? "", ProductName = r.ProductName ?? "",
                PriceInform = r.PriceInform, CostAdjust = r.CostAdjust, PriceOnline = r.PriceOnline, PriceStandard = r.PriceStandard,
                Price1 = r.Price1, Price2 = r.Price2, Price3 = r.Price3, Price4 = r.Price4, Price5 = r.Price5, Price6 = r.Price6,
                Stock = r.Stock, Remark = r.Remark, Selected = r.InformPriceId > 0
            }).ToList();
    }

    // legacy SaveData: only ticked rows; insert when new, otherwise update the three prices
    public async Task SaveAsync(long customerId, IReadOnlyList<InformPriceRow> rows, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanAdd && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์บันทึกข้อมูล");
        if (customerId <= 0) throw new InvalidOperationException("กรุณาระบุลูกค้า");
        var uid = await CurrentUserIdAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        foreach (var r in rows.Where(x => x.Selected && x.ProductId > 0))
        {
            if (r.InformPriceId == 0)
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO InformPrice (CustomerID, ProductID, PriceInform, CostAdjust, PriceOnline, CreateBy, CreateTime, IsInActive, IsDelete) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, 0, 0)",
                    new object[] { customerId, r.ProductId, r.PriceInform, r.CostAdjust, r.PriceOnline, uid, DateTime.Now }, ct);
            else
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE InformPrice SET PriceInform = {0}, CostAdjust = {1}, PriceOnline = {2} WHERE InformPriceID = {3}",
                    new object[] { r.PriceInform, r.CostAdjust, r.PriceOnline, r.InformPriceId }, ct);
        }
        await tx.CommitAsync(ct);
    }

    public async Task DeleteAsync(long customerId, CancellationToken ct = default)
    {
        var p = await RequireAsync();
        if (!p.CanDelete) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ลบข้อมูล");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await db.Database.ExecuteSqlRawAsync("DELETE FROM InformPrice WHERE CustomerID = {0}", new object[] { customerId }, ct);   // legacy deletes physically
    }

    private async Task<long> CurrentUserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }
}
