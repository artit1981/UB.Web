using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;

namespace UB.Web.Services.Quotation;

/// <summary>
/// Serial numbers (legacy table SerialNumber, SnDAO). Status: New = in stock, Close = sold, None = the order's own record of a
/// serial it took out. Raw SQL on purpose: the legacy column types are mixed and the rows must stay readable by the old program.
/// All methods run in the caller's db context / transaction.
/// </summary>
public static class SerialNumberStore
{
    public sealed class SnRow
    {
        public long Id { get; set; }
        public string No { get; set; } = "";
        public long ProductId { get; set; }
        public long ProductListId { get; set; }
    }

    /// <summary>Split pasted / typed text (one per line, or separated by , ; tab) into distinct-order serial numbers.</summary>
    public static List<string> Parse(string? text)
        => (text ?? "").Split(['\r', '\n', ',', ';', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

    /// <summary>Does the serial exist for the product with one of the statuses ('New', 'Close')? (legacy CheckSNIsExist)</summary>
    public static async Task<bool> ExistsAsync(UBDbContext db, long productId, string no, bool newOnly, CancellationToken ct)
    {
        var n = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM SerialNumber WHERE ProductID = {0} AND SerialNumberNo = {1} AND IsDelete = 0 AND Status IN ('New'" + (newOnly ? ")" : ", 'Close')"),
            productId, no).ToListAsync(ct);
        return n.FirstOrDefault() > 0;
    }

    /// <summary>Is the serial of the product already sold (Status Close)?</summary>
    public static async Task<bool> IsClosedAsync(UBDbContext db, long productId, string no, CancellationToken ct)
    {
        var n = await db.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM SerialNumber WHERE ProductID = {0} AND SerialNumberNo = {1} AND IsDelete = 0 AND Status = 'Close'", productId, no).ToListAsync(ct);
        return n.FirstOrDefault() > 0;
    }

    public static async Task<List<SnRow>> ForOrderAsync(UBDbContext db, long orderId, CancellationToken ct)
        => await db.Database.SqlQueryRaw<SnRow>(
            "SELECT CAST(SerialNumberID AS bigint) AS Id, ISNULL(SerialNumberNo, '') AS No, CAST(ProductID AS bigint) AS ProductId, CAST(ISNULL(ProductListID, 0) AS bigint) AS ProductListId " +
            "FROM SerialNumber WHERE OrderID = {0} AND IsDelete = 0 ORDER BY SerialNumberID", orderId).ToListAsync(ct);

    public static Task InsertAsync(UBDbContext db, string no, long orderId, long productId, long productListId, string status, CancellationToken ct)
        => db.Database.ExecuteSqlRawAsync(
            "INSERT INTO SerialNumber (SerialNumberID, SerialNumberNo, OrderID, ProductID, Status, ProductListID, IsDelete, IsReset) " +
            "SELECT ISNULL(MAX(SerialNumberID), 0) + 1, {0}, {1}, {2}, {3}, {4}, 0, 0 FROM SerialNumber",
            new object[] { no, orderId, productId, status, productListId }, ct);

    /// <summary>legacy SetStatusBySN: changes the status of the stock record (not the order's own 'None' record).</summary>
    public static Task SetStatusAsync(UBDbContext db, long productId, string no, string status, CancellationToken ct)
        => db.Database.ExecuteSqlRawAsync(
            "UPDATE SerialNumber SET Status = {0} WHERE SerialNumberNo = {1} AND ProductID = {2} AND Status <> 'None' AND IsDelete = 0",
            new object[] { status, no, productId }, ct);

    public static Task DeleteRowAsync(UBDbContext db, long id, CancellationToken ct)
        => db.Database.ExecuteSqlRawAsync("UPDATE SerialNumber SET IsDelete = 1 WHERE SerialNumberID = {0}", new object[] { id }, ct);

    public static async Task<HashSet<long>> SerialProductIdsAsync(UBDbContext db, IEnumerable<long> productIds, CancellationToken ct)
    {
        var ids = productIds.Distinct().ToList();
        var result = new HashSet<long>();
        foreach (var id in ids)
            if (await db.Products.AsNoTracking().AnyAsync(p => p.ProductId == id && p.IsSN == 1, ct)) result.Add(id);
        return result;
    }
}
