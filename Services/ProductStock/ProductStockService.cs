using UB.Web.Services.Tenancy;
using System.Data;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Models.ProductStock;
using UB.Web.Services.Common;

namespace UB.Web.Services.ProductStock;

public sealed class ProductStockService : IProductStockService
{
    private const string PermissionRoute = "/product-stock";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _menuPermissionService;

    public ProductStockService(
        IDbContextFactory<UBDbContext> dbFactory,
        ICurrentMenuPermissionService menuPermissionService)
    {
        _dbFactory = dbFactory;
        _menuPermissionService = menuPermissionService;
    }

    public async Task<IReadOnlyList<ProductStockLookupItem>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT DISTINCT ProductCategoryID
FROM Product
WHERE ProductCategoryID IS NOT NULL
ORDER BY ProductCategoryID";
        command.TenantScope(db);

        var result = new List<ProductStockLookupItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var id = Convert.ToInt64(reader[0]);
            result.Add(new ProductStockLookupItem
            {
                Id = id,
                Code = id.ToString(),
                Name = id.ToString()
            });
        }
        return result;
    }

    public Task<IReadOnlyList<ProductStockLookupItem>> GetTypesAsync(long categoryId, CancellationToken cancellationToken = default) =>
        GetLookupAsync(@"
SELECT DISTINCT pt.ProductTypeID, pt.IDCode, pt.NameThai
FROM Product p
INNER JOIN ProductType pt ON pt.ProductTypeID = p.ProductTypeID
WHERE p.ProductTypeID IS NOT NULL
  AND pt.IsDelete = 0
  AND (@categoryId = 0 OR p.ProductCategoryID = @categoryId)
ORDER BY pt.IDCode, pt.NameThai, pt.ProductTypeID", categoryId, cancellationToken);

    public Task<IReadOnlyList<ProductStockLookupItem>> GetGroupsAsync(long categoryId, CancellationToken cancellationToken = default) =>
        GetLookupAsync(@"
SELECT DISTINCT pg.MasterID, pg.CodeThai, pg.CodeEng
FROM Product p
INNER JOIN ProductGroup pg ON pg.MasterID = p.ProductGroupID
WHERE p.ProductGroupID IS NOT NULL
  AND pg.IsDelete = 0
  AND (@categoryId = 0 OR p.ProductCategoryID = @categoryId)
ORDER BY pg.CodeThai, pg.CodeEng, pg.MasterID", categoryId, cancellationToken);

    public Task<IReadOnlyList<ProductStockLookupItem>> GetBrandsAsync(long categoryId, CancellationToken cancellationToken = default) =>
        GetLookupAsync(@"
SELECT DISTINCT pb.ProductBrandID, pb.IDCode, pb.NameThai
FROM Product p
INNER JOIN ProductBrand pb ON pb.ProductBrandID = p.ProductBrandID
WHERE p.ProductBrandID IS NOT NULL
  AND pb.IsDelete = 0
  AND (@categoryId = 0 OR p.ProductCategoryID = @categoryId)
ORDER BY pb.IDCode, pb.NameThai, pb.ProductBrandID", categoryId, cancellationToken);

    public async Task<ProductStockResult> GetStockAsync(
        long categoryId,
        long typeId,
        long groupId,
        long brandId,
        string? search = null,
        CancellationToken cancellationToken = default)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);

        if (!IsSqlServer(db))
        {
            throw new NotSupportedException(
                "หน้าตรวจสอบสต๊อกใน Legacy ใช้ dbo.spCheckStock และยังไม่มี Source ของ Stored Procedure สำหรับแปลงเป็น MySQL");
        }

        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "EXEC dbo.spCheckStock @pProductCategoryID, @pProductTypeID, @pProductGroupID, @pProductBrandID";
        command.TenantScope(db);
        AddParameter(command, "@pProductCategoryID", categoryId);
        AddParameter(command, "@pProductTypeID", typeId);
        AddParameter(command, "@pProductGroupID", groupId);
        AddParameter(command, "@pProductBrandID", brandId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);

        // Legacy binds the whole DataTable to the DevExpress GridView. The stored procedure
        // returns dynamic stock-location columns, so do not reduce the result to only the
        // six fixed product columns. Preserve every returned column and its original order.
        var columns = new List<string>(reader.FieldCount);
        for (var i = 0; i < reader.FieldCount; i++)
            columns.Add(reader.GetName(i));

        var ordProductId = FindOrdinal(reader, "ProductID");
        var ordUnitId = FindOrdinal(reader, "UnitID");
        var ordProductCode = FindOrdinal(reader, "ProductCode");
        var ordProductName = FindOrdinal(reader, "ProductName");
        var ordUnitName = FindOrdinal(reader, "UnitName");
        var ordRemark = FindOrdinal(reader, "Remark");

        if (ordProductId < 0 || ordUnitId < 0 || ordProductCode < 0 || ordProductName < 0 || ordUnitName < 0 || ordRemark < 0)
        {
            throw new InvalidOperationException(
                "ผลลัพธ์ของ dbo.spCheckStock ไม่ตรงกับ Legacy frmCheckStock: ต้องมี ProductID, UnitID, ProductCode, ProductName, UnitName และ Remark");
        }

        var result = new List<ProductStockItem>();
        var matches = await FindProductIdsAsync(search, cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var item = new ProductStockItem
            {
                ProductId = GetInt64(reader, ordProductId),
                UnitId = GetInt64(reader, ordUnitId),
                ProductCode = GetString(reader, ordProductCode),
                ProductName = GetString(reader, ordProductName),
                UnitName = GetString(reader, ordUnitName),
                Remark = GetString(reader, ordRemark)
            };

            if (matches is not null && !matches.Contains(item.ProductId)) continue;
            for (var i = 0; i < columns.Count; i++)
                item.Values[columns[i]] = GetDisplayValue(reader, i);

            result.Add(item);
        }

        return new ProductStockResult
        {
            Columns = columns,
            Items = result
        };
    }

    /// <summary>Products whose code / name / barcode contains the text (null = no text filter).</summary>
    private async Task<HashSet<long>?> FindProductIdsAsync(string? search, CancellationToken ct)
    {
        var k = search?.Trim();
        if (string.IsNullOrEmpty(k)) return null;
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var ids = await db.Products.AsNoTracking()
            .Where(x => (x.ProductCode ?? "").Contains(k) || (x.ProductName ?? "").Contains(k) || (x.BarCode ?? "").Contains(k))
            .Select(x => x.ProductId).ToListAsync(ct);
        return ids.ToHashSet();
    }

    private async Task<IReadOnlyList<ProductStockLookupItem>> GetLookupAsync(
        string sql,
        long categoryId,
        CancellationToken cancellationToken)
    {
        await EnsurePermissionAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.TenantScope(db);
        AddParameter(command, "@categoryId", categoryId);

        var result = new List<ProductStockLookupItem>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            result.Add(new ProductStockLookupItem
            {
                Id = Convert.ToInt64(reader[0]),
                Code = GetString(reader, 1),
                Name = GetString(reader, 2)
            });
        }
        return result;
    }

    private async Task EnsurePermissionAsync()
    {
        if (await _menuPermissionService.GetAsync(PermissionRoute) is null)
            throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์เข้าใช้งานหน้าตรวจสอบสต๊อก");
    }

    private static bool IsSqlServer(UBDbContext db) =>
        db.Database.ProviderName?.Contains("SqlServer", StringComparison.OrdinalIgnoreCase) == true;

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static int FindOrdinal(IDataRecord reader, string name)
    {
        for (var i = 0; i < reader.FieldCount; i++)
        {
            if (string.Equals(reader.GetName(i), name, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private static long GetInt64(IDataRecord reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? 0 : Convert.ToInt64(reader.GetValue(ordinal));

    private static string GetString(IDataRecord reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal)) ?? string.Empty;

    private static string GetDisplayValue(IDataRecord reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? string.Empty : Convert.ToString(reader.GetValue(ordinal)) ?? string.Empty;
}
