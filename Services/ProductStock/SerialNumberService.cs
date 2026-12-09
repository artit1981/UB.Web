using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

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
    Task<IReadOnlyList<SnProductOption>> SearchProductsAsync(string? text, CancellationToken ct = default);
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
    private const string ProductRoute = "/product-sn", HistoryRoute = "/serial-history", StatusRoute = "/serial-status";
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

    public async Task<IReadOnlyList<SnProductOption>> SearchProductsAsync(string? text, CancellationToken ct = default)
    {
        await RequireAsync(StatusRoute);
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        return await db.Database.SqlQueryRaw<SnProductOption>(
            "SELECT TOP 20 CAST(ProductID AS bigint) AS ProductId, ISNULL(ProductCode, '') AS Code, ISNULL(ProductName, '') AS Name FROM Product WHERE IsDelete = 0 AND IsInActive = 0 AND IsSN = 1 " +
            "AND ({0} = '' OR ProductCode LIKE '%' + {0} + '%' OR ProductName LIKE '%' + {0} + '%' OR BarCode LIKE '%' + {0} + '%') ORDER BY ProductCode", (text ?? "").Trim()).ToListAsync(ct);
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
