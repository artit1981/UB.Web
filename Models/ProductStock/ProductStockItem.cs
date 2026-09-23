namespace UB.Web.Models.ProductStock;

public sealed class ProductStockItem
{
    public long ProductId { get; set; }
    public long UnitId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public string UnitName { get; set; } = string.Empty;
    public string Remark { get; set; } = string.Empty;

    /// <summary>
    /// All columns returned by the Legacy dbo.spCheckStock, in the same order as the DataTable.
    /// This is intentionally dynamic because the procedure returns one column per stock location
    /// plus the summary column (for example: 1, 2, 3, 4, ส/1/1, ..., sumstock).
    /// </summary>
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class ProductStockResult
{
    public IReadOnlyList<string> Columns { get; init; } = Array.Empty<string>();
    public IReadOnlyList<ProductStockItem> Items { get; init; } = Array.Empty<ProductStockItem>();
}

public sealed class ProductStockLookupItem
{
    public long Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}
