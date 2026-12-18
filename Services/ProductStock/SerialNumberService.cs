using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;
using UB.Web.Services.Quotation;

namespace UB.Web.Services.ProductStock;

public sealed class SnProductRow
{
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string Remark { get; set; } = "";
    public bool IsSn { get; set; }
}

public sealed class SnProductOption
{
    public long ProductId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

public sealed class SnHistoryRow
{
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string SerialNumberNo { get; set; } = "";
    public string InCode { get; set; } = "";
    public DateTime? InDate { get; set; }
    public string InvCode { get; set; } = "";
    public string OutCode { get; set; } = "";
    public DateTime? OutDate { get; set; }
    public string Status { get; set; } = "";
}

public sealed class SnStatusRow
{
    public long SerialNumberId { get; set; }
    public string SerialNumberNo { get; set; } = "";
    public string Status { get; set; } = "";
}

public interface ISerialNumberService
{
    Task<IReadOnlyList<SnProductRow>> GetProductsAsync(long categoryId, long typeId, long groupId, long brandId, string? search, CancellationToken ct = default);
    /// <summary>Sets Product.IsSN for the given products (productId → on/off).</summary>
    Task SaveIsSnAsync(IReadOnlyDictionary<long, bool> flags, CancellationToken ct = default);
    /// <summary>
    /// legacy GenSN: next serial numbers = [product barcode][supplier barcode][date][running] built from Running Format S/N and continuing
    /// the last serial of the product. Returns only the new ones, so that existing + new = <paramref name="units"/>.
    /// </summary>
    Task<IReadOnlyList<string>> GenerateAsync(long productId, long supplierId, long units, int alreadyEntered, CancellationToken ct = default);
    /// <summary>Serial numbers of the product that are in stock (Status New), oldest first (legacy LoadSN / frmSNSelect).</summary>
    Task<IReadOnlyList<string>> GetAvailableAsync(long productId, CancellationToken ct = default);
    /// <summary>Products by code / name / barcode. For the barcode screen any product is allowed; the status screen only serial products.</summary>
    Task<IReadOnlyList<SnProductOption>> SearchProductsAsync(string? text, bool serialOnly = true, CancellationToken ct = default);
    Task<IReadOnlyList<SnHistoryRow>> GetHistoryAsync(DateTime from, DateTime to, string? search, CancellationToken ct = default);
    Task<IReadOnlyList<SnStatusRow>> GetSerialsAsync(long productId, CancellationToken ct = default);
    Task SetStatusAsync(IReadOnlyCollection<long> serialIds, string status, CancellationToken ct = default);
}

/// <summary>
/// Serial-number screens (legacy frmProductSN, frmSNList, frmSNUpdateStatus). Raw SQL over the legacy tables so both programs
/// see the same data.
/// </summary>
public sealed class SerialNumberService : ISerialNumberService
{
    private const string ProductRoute = "/product-sn", HistoryRoute = "/serial-history", StatusRoute = "/serial-status", BarcodeRoute = "/serial-barcode";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public SerialNumberService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    { _dbFactory = dbFactory; _permission = permission; }

    private async Task RequireAsync(string route, bool edit = false)
    {
        var p = await _permission.GetAsync(route);
        if (p is null) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้านี้");
        if (edit && !p.CanEdit) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์แก้ไขข้อมูล");
    }

    public async Task<IReadOnlyList<SnProductRow>> GetProductsAsync(long categoryId, long typeId, long groupId, long brandId, string? search, CancellationToken ct = default)
    {
        await RequireAsync(ProductRoute);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<SnProductRow>(
            "SELECT CAST(ProductID AS bigint) AS ProductId, ISNULL(ProductCode, '') AS ProductCode, ISNULL(ProductName, '') AS ProductName, ISNULL(Remark, '') AS Remark, " +
            "CAST(CASE WHEN ISNULL(IsSN, 0) = 1 THEN 1 ELSE 0 END AS bit) AS IsSn FROM Product WHERE IsDelete = 0 " +
            "AND ({0} = 0 OR ProductCategoryID = {0}) AND ({1} = 0 OR ProductTypeID = {1}) AND ({2} = 0 OR ProductGroupID = {2}) AND ({3} = 0 OR ProductBrandID = {3}) " +
            "AND ({4} = '' OR ProductCode LIKE '%' + {4} + '%' OR ProductName LIKE '%' + {4} + '%' OR BarCode LIKE '%' + {4} + '%') ORDER BY ProductCode, ProductName",
            categoryId, typeId, groupId, brandId, (search ?? "").Trim()).ToListAsync(ct);
    }

    public async Task SaveIsSnAsync(IReadOnlyDictionary<long, bool> flags, CancellationToken ct = default)
    {
        await RequireAsync(ProductRoute, edit: true);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        foreach (var (id, on) in flags)
            await db.Database.ExecuteSqlRawAsync("UPDATE Product SET IsSN = {0} WHERE ProductID = {1}", new object[] { on ? 1 : 0, id }, ct);
        await tr.CommitAsync(ct);
    }

    private sealed class SnFormatRow { public string? FormatDate { get; set; } public string? FormatMidle { get; set; } public string? FormatYear { get; set; } public int RunningCount { get; set; } }
    private sealed class LastSnRow { public string? No { get; set; } public int IsReset { get; set; } }

    public async Task<IReadOnlyList<string>> GenerateAsync(long productId, long supplierId, long units, int alreadyEntered, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var fmt = (await db.Database.SqlQueryRaw<SnFormatRow>(
            "SELECT TOP 1 FormatDate, FormatMidle, FormatYear, CAST(ISNULL(RunningCount, 0) AS int) AS RunningCount FROM RunningFormatSN").ToListAsync(ct)).FirstOrDefault()
            ?? throw new InvalidOperationException("ยังไม่ได้ตั้งค่า Running Format S/N");

        // last serial of the product → continue its trailing number (a reset flag restarts at 1)
        var last = (await db.Database.SqlQueryRaw<LastSnRow>(
            "SELECT TOP 1 SerialNumberNo AS No, CAST(ISNULL(IsReset, 0) AS int) AS IsReset FROM SerialNumber WHERE ProductID = {0} AND Status IN ('New', 'Close') AND IsDelete = 0 ORDER BY SerialNumberID DESC", productId).ToListAsync(ct)).FirstOrDefault();
        long next = 1;
        if (last is not null && last.IsReset != 1)
        {
            var digits = new string((last.No ?? "").Reverse().TakeWhile(char.IsDigit).Reverse().ToArray());
            if (digits.Length > 0 && long.TryParse(digits, out var n)) next = n + 1;
        }

        var mid = string.IsNullOrEmpty(fmt.FormatMidle) || fmt.FormatMidle == "None" ? "" : fmt.FormatMidle;
        var prefix = "";
        var productBar = await db.Products.AsNoTracking().Where(x => x.ProductId == productId).Select(x => x.BarCode).FirstOrDefaultAsync(ct);
        if (!string.IsNullOrWhiteSpace(productBar)) prefix += productBar + mid;
        if (supplierId > 0)
        {
            var supBar = await db.Set<UB.Web.Data.Entities.Customer>().AsNoTracking().Where(x => x.CustomerId == supplierId).Select(x => x.BarCode).FirstOrDefaultAsync(ct);
            if (!string.IsNullOrWhiteSpace(supBar)) prefix += supBar + mid;
        }
        if (!string.IsNullOrEmpty(fmt.FormatDate) && fmt.FormatDate != "None")
        {
            var culture = fmt.FormatYear == "TH" ? new System.Globalization.CultureInfo("th-TH") : new System.Globalization.CultureInfo("en-US");
            prefix += DateTime.Now.ToString(fmt.FormatDate.Replace("mm", "MM"), culture) + mid;
        }
        var pattern = new string('0', Math.Max(0, fmt.RunningCount));

        var result = new List<string>();
        for (var have = alreadyEntered; have < units; have++, next++)
        {
            var code = prefix + next.ToString(pattern);
            if (await SerialNumberStore.ExistsAsync(db, productId, code, false, ct)) throw new InvalidOperationException($"Serial Number ซ้ำ : {code}");
            result.Add(code);
        }
        return result;
    }

    public async Task<IReadOnlyList<string>> GetAvailableAsync(long productId, CancellationToken ct = default)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<string>(
            "SELECT SerialNumberNo AS Value FROM SerialNumber WHERE ProductID = {0} AND Status = 'New' AND IsDelete = 0 ORDER BY SerialNumberID", productId).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SnProductOption>> SearchProductsAsync(string? text, bool serialOnly = true, CancellationToken ct = default)
    {
        await RequireAsync(serialOnly ? StatusRoute : BarcodeRoute);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<SnProductOption>(
            "SELECT TOP 20 CAST(ProductID AS bigint) AS ProductId, ISNULL(ProductCode, '') AS Code, ISNULL(ProductName, '') AS Name FROM Product WHERE IsDelete = 0 AND IsInActive = 0 AND ({1} = 0 OR IsSN = 1) " +
            "AND ({0} = '' OR ProductCode LIKE '%' + {0} + '%' OR ProductName LIKE '%' + {0} + '%' OR BarCode LIKE '%' + {0} + '%') ORDER BY ProductCode", (text ?? "").Trim(), serialOnly ? 1 : 0).ToListAsync(ct);
    }

    /// <summary>legacy frmSNList: stock-in / update-stock serials with the sale (or credit/debit note) that used them.</summary>
    public async Task<IReadOnlyList<SnHistoryRow>> GetHistoryAsync(DateTime from, DateTime to, string? search, CancellationToken ct = default)
    {
        await RequireAsync(HistoryRoute);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<SnHistoryRow>(
            "SELECT ISNULL(Product.ProductCode, '') AS ProductCode, ISNULL(Product.ProductName, '') AS ProductName, ISNULL(SerialNumber.SerialNumberNo, '') AS SerialNumberNo, " +
            "ISNULL(Orders.OrderCode, '') AS InCode, Orders.OrderDate AS InDate, ISNULL(INV.OrderCode, '') AS InvCode, ISNULL(sell.OrderCode, '') AS OutCode, sell.OrderDate AS OutDate, ISNULL(SerialNumber.Status, '') AS Status " +
            "FROM SerialNumber " +
            "INNER JOIN Orders ON Orders.OrderID = SerialNumber.OrderID AND Orders.TableID IN (40, 69) " +
            "INNER JOIN Product ON Product.ProductID = SerialNumber.ProductID AND Product.IsDelete = 0 " +
            "LEFT OUTER JOIN SerialNumber AS sellsn ON sellsn.SerialNumberNo = SerialNumber.SerialNumberNo AND sellsn.IsDelete = 0 " +
            "AND sellsn.OrderID IN (SELECT OrderID FROM Orders WHERE TableID IN (34, 54, 55, 61, 62) AND Orders.IsDelete = 0) AND sellsn.ProductID = Product.ProductID " +
            "LEFT OUTER JOIN Orders AS sell ON sell.OrderID = sellsn.OrderID AND sell.IsDelete = 0 " +
            "LEFT OUTER JOIN Orders AS PO ON PO.OrderID = (SELECT MAX(RefOrderID) FROM OrdersRef WHERE OrdersRef.IsDelete = 0 AND OrdersRef.OrderID = Orders.OrderID) AND PO.IsDelete = 0 " +
            "LEFT OUTER JOIN Orders AS INV ON INV.OrderID = (SELECT MAX(OrderID) FROM OrdersRef WHERE OrdersRef.IsDelete = 0 AND OrdersRef.RefOrderID = PO.OrderID) AND INV.IsDelete = 0 AND INV.TableID = 58 " +
            "WHERE SerialNumber.IsDelete = 0 AND Orders.IsDelete = 0 AND Orders.OrderDate BETWEEN {0} AND {1} " +
            "AND ({2} = '' OR Product.ProductCode LIKE '%' + {2} + '%' OR Product.ProductName LIKE '%' + {2} + '%' OR SerialNumber.SerialNumberNo LIKE '%' + {2} + '%') " +
            "ORDER BY Product.ProductCode, SerialNumber.SerialNumberNo", from.Date, to.Date, (search ?? "").Trim()).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SnStatusRow>> GetSerialsAsync(long productId, CancellationToken ct = default)
    {
        await RequireAsync(StatusRoute);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<SnStatusRow>(
            "SELECT CAST(SerialNumberID AS bigint) AS SerialNumberId, ISNULL(SerialNumberNo, '') AS SerialNumberNo, ISNULL(Status, '') AS Status FROM SerialNumber " +
            "WHERE ProductID = {0} AND Status IN ('New', 'Close') AND IsDelete = 0 ORDER BY SerialNumberID", productId).ToListAsync(ct);
    }

    public async Task SetStatusAsync(IReadOnlyCollection<long> serialIds, string status, CancellationToken ct = default)
    {
        await RequireAsync(StatusRoute, edit: true);
        if (status is not ("New" or "Close")) throw new InvalidOperationException("สถานะไม่ถูกต้อง");
        if (serialIds.Count == 0) throw new InvalidOperationException("กรุณาเลือกรายการ");
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(ct);
        foreach (var id in serialIds)
            await db.Database.ExecuteSqlRawAsync("UPDATE SerialNumber SET Status = {0} WHERE SerialNumberID = {1}", new object[] { status, id }, ct);
        await tr.CommitAsync(ct);
    }
}
