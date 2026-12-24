using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Data.Entities;
using UB.Web.Services.Common;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.Stock;

public sealed class StockImportRow
{
    public int RowNo { get; set; }
    public bool IsSelect { get; set; }
    public string Error { get; set; } = "";
    public string Code { get; set; } = "";
    public string NameThai { get; set; } = "";
    public string UnitMain { get; set; } = "";
    public string LocationDtl { get; set; } = "";
    public decimal Units { get; set; }
    public decimal Cost { get; set; }
    internal long ProductId, UnitId, LocationId;
    internal string ProductName = "";
}

public interface IStockImportService
{
    Task<bool> CanImportAsync(CancellationToken ct = default);
    Task<IReadOnlyList<StockImportRow>> ParseAsync(Stream file, string fileName, CancellationToken ct = default);
    /// <returns>(rows in the file, rows imported, code of the stock-in document that was created)</returns>
    Task<(int Total, int Success, string DocCode)> ImportAsync(IReadOnlyList<StockImportRow> rows, CancellationToken ct = default);
}

/// <summary>
/// Legacy frmImport + StockImport (MasterType.StockIn): every ticked row becomes one line of a NEW stock-in document
/// ("Import stock id # n") that is saved through the normal stock-in save, so stock is added exactly like a hand-made stock-in.
/// </summary>
public sealed class StockImportService : IStockImportService
{
    private const string Route = "/stock-in";
    private const long StockInMenuId = 40;
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;
    private readonly IStockInService _stockIn;

    public StockImportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth, IStockInService stockIn)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; _stockIn = stockIn; }

    public async Task<bool> CanImportAsync(CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route);
        return p is not null && p.IsVisible && p.IsEnable && p.CanImport;
    }

    private async Task RequireAsync()
    {
        if (!await CanImportAsync()) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์นำเข้าสต๊อกสินค้า");
    }

    private async Task<long> UserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }

    private sealed class ProductRow { public long ProductId { get; set; } public string? ProductName { get; set; } }

    public async Task<IReadOnlyList<StockImportRow>> ParseAsync(Stream file, string fileName, CancellationToken ct = default)
    {
        await RequireAsync();
        var rows = new List<StockImportRow>();
        foreach (var dr in ImportFile.ReadRows(file, fileName))
        {
            if (Enumerable.Range(0, 6).All(i => ImportFile.Str(dr, i) == "")) continue;   // empty line
            rows.Add(new StockImportRow
            {
                IsSelect = true,
                Code = ImportFile.Str(dr, 0), NameThai = ImportFile.Str(dr, 1), UnitMain = ImportFile.Str(dr, 2, 100),
                LocationDtl = ImportFile.Str(dr, 3, 100), Units = ImportFile.Dec(dr, 4), Cost = ImportFile.Dec(dr, 5)
            });
        }

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var n = 1;
        foreach (var r in rows)
        {
            r.RowNo = n++;
            r.Error = await CheckAsync(db, r, ct);
            r.IsSelect = r.Error == "";
        }
        return rows;
    }

    private static async Task<string> CheckAsync(UBDbContext db, StockImportRow r, CancellationToken ct)
    {
        var err = new List<string>();
        if (r.Code == "") err.Add("กรุณาระบุข้อมูลรหัสสินค้า");
        else
        {
            var p = (await db.Database.SqlQueryRaw<ProductRow>(
                "SELECT TOP 1 CAST(ProductID AS bigint) AS ProductId, ProductName AS ProductName FROM Product WHERE IsDelete = 0 AND ProductCode = {0}", r.Code).ToListAsync(ct)).FirstOrDefault();
            if (p is null) err.Add("ไม่พบรหัสสินค้า : " + r.Code);
            else { r.ProductId = p.ProductId; r.ProductName = p.ProductName ?? ""; }
        }
        if (r.Units <= 0) err.Add("กรุณาระบุจำนวน");
        else if (r.Units != decimal.Truncate(r.Units)) err.Add("จำนวนต้องเป็นจำนวนเต็ม");

        if (r.UnitMain == "") err.Add("กรุณาระบุข้อมูลหน่วยนับ");
        else
        {
            r.UnitId = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(UnitID AS bigint) AS Value FROM Product_Unit WHERE CodeThai = {0}", r.UnitMain).ToListAsync(ct)).FirstOrDefault();
            if (r.UnitId == 0) err.Add("ไม่พบหน่วยนับในระบบ");
        }

        if (r.LocationDtl == "") err.Add("กรุณาระบุตำแหน่งเก็บสินค้า");   // legacy accepted an empty location; the web stock-in cannot
        else
        {
            // legacy looks up NameThai; IDCode is accepted too
            r.LocationId = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(LocationDTLID AS bigint) AS Value FROM Product_LocationDTL WHERE NameThai = {0}", r.LocationDtl).ToListAsync(ct)).FirstOrDefault();
            if (r.LocationId == 0)
                r.LocationId = (await db.Database.SqlQueryRaw<long>("SELECT TOP 1 CAST(LocationDTLID AS bigint) AS Value FROM Product_LocationDTL WHERE IDCode = {0}", r.LocationDtl).ToListAsync(ct)).FirstOrDefault();
            if (r.LocationId <= 0) err.Add("ไม่พบตำแหน่งเก็บสินค้าในระบบ : " + r.LocationDtl);
            else if (r.LocationId == await UB.Web.Services.Product.ProductService.SumLocationIdAsync(db, ct)) err.Add("ไม่สามารถใช้คลังรวมเป็นตำแหน่งเก็บได้ : " + r.LocationDtl);
        }
        return string.Join(" | ", err);
    }

    public async Task<(int Total, int Success, string DocCode)> ImportAsync(IReadOnlyList<StockImportRow> rows, CancellationToken ct = default)
    {
        await RequireAsync();
        var uid = await UserIdAsync();
        var picked = rows.Where(x => x.IsSelect && x.Error == "").ToList();
        if (picked.Count == 0) return (rows.Count, 0, "");

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var importId = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(ImportTXID), 0) + 1 AS bigint) AS Value FROM ImportLog").ToListAsync(ct)).First();
        var emp = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(EmpID, 0) AS bigint) AS Value FROM Admin_User WHERE UserID = {0}", uid).ToListAsync(ct)).FirstOrDefault();

        var order = new OrderHeader
        {
            OrderCode = await _stockIn.GetNextCodeAsync(ct), OrderDate = DateTime.Today, ExpireDate = DateTime.Today, ExchangeRate = 1, QuotationDays = 0,
            IsInActive = 0, IsCancel = 0, IsEditVat = 0, DiscountPercen = 0, DiscountAmount = 0, Total = 0, VatAmount = 0, GrandTotal = 0, PayType = "CREDIT",
            EmpId = emp > 0 ? emp : null, Remark = "Import stock id # " + importId
        };
        foreach (var r in picked)
            order.Lines.Add(new OrderLine
            {
                ProductId = r.ProductId, ProductName = r.ProductName, UnitId = r.UnitId, UnitMainId = r.UnitId, RateUnit = 1,
                Units = (long)r.Units, AdjustUnit = (long)r.Units, LocationDtlId = r.LocationId, Cost = r.Cost, Price = 0, Discount = 0, Total = 0, IsDelete = 0
            });

        var orderId = await _stockIn.SaveAsync(order, ct);   // stock is added here, same as a hand-made stock-in

        // legacy keeps the cost on the line (ProductListDAO.Cost) and the log row of the import
        var lineIds = await db.Database.SqlQueryRaw<long>("SELECT CAST(ProductListID AS bigint) AS Value FROM ProductList WHERE RefID = {0} AND RefTable = 'StockIn' AND IsDelete = 0 ORDER BY SEQ, ProductListID", orderId).ToListAsync(ct);
        for (var i = 0; i < lineIds.Count && i < picked.Count; i++)
            await db.Database.ExecuteSqlRawAsync("UPDATE ProductList SET Cost = {0} WHERE ProductListID = {1}", new object[] { picked[i].Cost, lineIds[i] }, ct);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO ImportLog (ImportTXID, TableID, ImportRow, UserID, ImportDate) VALUES ({0}, {1}, 0, {2}, {3})", new object[] { importId, StockInMenuId, uid, DateTime.Now }, ct);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO Activity (ActivityDate, MenuID, UserID, Action, ComputerName, Remark) VALUES ({0}, {1}, {2}, 'Import', {3}, '')", new object[] { DateTime.Now, StockInMenuId, uid, Environment.MachineName }, ct);
        return (rows.Count, picked.Count, order.OrderCode ?? "");
    }
}
