using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.Customer;
using UB.Web.Models.Quotation;

namespace UB.Web.Services.Quotation;

/// <summary>
/// Withholding-tax lines (legacy table TaxOrder, TaxOrderDAO). Raw SQL on purpose: the table has no EF model and its rows must stay
/// readable by the old program. All methods run in the caller's db context / transaction.
/// </summary>
public static class TaxOrderStore
{
    public static decimal Amount(decimal total, decimal rate) => Math.Round(total * rate / 100m, 2, MidpointRounding.AwayFromZero);

    public static async Task<List<TaxOrderLine>> GetAsync(UBDbContext db, long orderId, CancellationToken ct)
        => await db.Database.SqlQueryRaw<TaxOrderLine>(
            "SELECT CAST(TaxOrderID AS bigint) AS Id, CAST(TaxTypeID AS bigint) AS TaxTypeId, CAST(ISNULL(TaxTotal, 0) AS decimal(18,2)) AS TaxTotal, " +
            "CAST(ISNULL(TaxRate, 0) AS decimal(18,4)) AS TaxRate, CAST(ISNULL(TaxAmount, 0) AS decimal(18,2)) AS TaxAmount, ISNULL(OtherTax, '') AS OtherTax " +
            "FROM TaxOrder WHERE IsDelete = 0 AND RefOrderID = {0} ORDER BY TaxOrderID", orderId).ToListAsync(ct);

    /// <summary>legacy SaveTaxOrder: rows without a type are ignored, removed rows are soft-deleted, new rows get MAX+1.</summary>
    public static async Task SaveAsync(UBDbContext db, long orderId, IEnumerable<TaxOrderLine> lines, CancellationToken ct)
    {
        var wanted = lines.Where(l => l.TaxTypeId > 0).ToList();
        var existing = await GetAsync(db, orderId, ct);
        var keep = wanted.Where(l => l.Id > 0).Select(l => l.Id).ToHashSet();
        foreach (var old in existing.Where(x => !keep.Contains(x.Id)))
            await db.Database.ExecuteSqlRawAsync("UPDATE TaxOrder SET IsDelete = 1 WHERE TaxOrderID = {0}", new object[] { old.Id }, ct);
        foreach (var l in wanted)
        {
            var other = l.TaxTypeId == TaxOrderLine.OtherTypeId ? (l.OtherTax ?? "").Trim() : "";
            if (l.Id > 0 && existing.Any(x => x.Id == l.Id))
                await db.Database.ExecuteSqlRawAsync(
                    "UPDATE TaxOrder SET TaxTypeID = {0}, TaxTotal = {1}, TaxRate = {2}, TaxAmount = {3}, OtherTax = {4}, IsDelete = 0 WHERE TaxOrderID = {5}",
                    new object[] { l.TaxTypeId, l.TaxTotal, l.TaxRate, l.TaxAmount, other, l.Id }, ct);
            else
                await db.Database.ExecuteSqlRawAsync(
                    "INSERT INTO TaxOrder (TaxOrderID, TaxTypeID, TaxTotal, TaxRate, TaxAmount, RefOrderID, IsDelete, OtherTax) " +
                    "SELECT ISNULL(MAX(TaxOrderID), 0) + 1, {0}, {1}, {2}, {3}, {4}, 0, {5} FROM TaxOrder",
                    new object[] { l.TaxTypeId, l.TaxTotal, l.TaxRate, l.TaxAmount, orderId, other }, ct);
        }
    }

    public static Task DeleteAllAsync(UBDbContext db, long orderId, CancellationToken ct)
        => db.Database.ExecuteSqlRawAsync("UPDATE TaxOrder SET IsDelete = 1 WHERE RefOrderID = {0}", new object[] { orderId }, ct);

    /// <summary>Income types (master TaxType).</summary>
    public static async Task<List<CustomerLookupOption>> TypesAsync(UBDbContext db, CancellationToken ct)
    {
        var rows = await db.Database.SqlQueryRaw<TypeRow>(
            "SELECT CAST(MasterID AS bigint) AS Id, ISNULL(CodeThai, '') AS Text FROM TaxType WHERE IsDelete = 0 AND IsInActive = 0 ORDER BY CodeThai").ToListAsync(ct);
        return rows.Select(x => new CustomerLookupOption { Id = x.Id, Text = x.Text }).ToList();
    }
    private sealed class TypeRow { public long Id { get; set; } public string Text { get; set; } = ""; }
}
