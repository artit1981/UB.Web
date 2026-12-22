using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using ExcelDataReader;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Product;

/// <summary>One row of the product import file (legacy ProductProperty). Column order of the file = property order below.</summary>
public sealed class ProductImportRow
{
    public int RowNo { get; set; }
    public bool IsSelect { get; set; }
    public string Error { get; set; } = "";

    public string Code { get; set; } = "";
    public string NameThai { get; set; } = "";
    public string NameEng { get; set; } = "";
    public decimal Price { get; set; }
    public string UnitMain { get; set; } = "";
    public string Category { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Type { get; set; } = "";
    public string Group1 { get; set; } = "";
    public string Dimension1 { get; set; } = "";
    public string LocationMain { get; set; } = "";
    public string LocationSub { get; set; } = "";
    public string Weight { get; set; } = "";
    public string Size { get; set; } = "";
    public string Generation { get; set; } = "";
    public string Color { get; set; } = "";
    public string Sku1 { get; set; } = "";
    public string Sku2 { get; set; } = "";
    public string Sku3 { get; set; } = "";
    public string Sku4 { get; set; } = "";
    public string Sku5 { get; set; } = "";
    public string Remark { get; set; } = "";
    public decimal Price1 { get; set; }
    public decimal Price2 { get; set; }
    public decimal Price3 { get; set; }
    public decimal Price4 { get; set; }
    public decimal Price5 { get; set; }
    public decimal Price6 { get; set; }
    /// <summary>"Y" = new product, "N" = update an existing one (found by Code).</summary>
    public string IsNew { get; set; } = "Y";

    // resolved while checking
    internal long ProductId, UnitId, CategoryId, BrandId, TypeId, GroupId, DimensionId, LocationMainId, LocationSubId;
}

public interface IProductImportService
{
    /// <summary>Menu "Import" of the product page: the Import flag of the privilege page.</summary>
    Task<bool> CanImportAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ProductImportRow>> ParseAsync(Stream file, string fileName, CancellationToken ct = default);
    /// <returns>(rows in the file, rows saved)</returns>
    Task<(int Total, int Success)> ImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken ct = default);
    /// <summary>Legacy "Export" of the import wizard: every active product in the import layout (also used as the template).</summary>
    Task<(string[] Headers, List<string[]> Rows)> GetExportAsync(CancellationToken ct = default);
}

/// <summary>
/// Legacy frmImport + ProductImport (MasterType.Product): read an Excel file, check every row against the master data,
/// then save the ticked rows in one transaction and write an ImportLog row. Same tables as the legacy ProductDAO.SaveData.
/// </summary>
public sealed class ProductImportService : IProductImportService
{
    private const string Route = "/product";          // the Import flag is set on the product menu (MenuID 22)
    private const long ProductMenuId = 22;
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;
    private readonly AuthenticationStateProvider _auth;

    public ProductImportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission, AuthenticationStateProvider auth)
    { _dbFactory = dbFactory; _permission = permission; _auth = auth; }

    public async Task<bool> CanImportAsync(CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route);
        return p is not null && p.IsVisible && p.IsEnable && p.CanImport;
    }

    private async Task RequireAsync()
    {
        if (!await CanImportAsync()) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์นำเข้าข้อมูลสินค้า");
    }

    private async Task<long> UserIdAsync()
    {
        var s = await _auth.GetAuthenticationStateAsync();
        var v = s.User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? s.User.FindFirst("UserId")?.Value;
        return long.TryParse(v, out var id) ? id : 0;
    }

    // ---------------------------------------------------------------- read the file
    public async Task<IReadOnlyList<ProductImportRow>> ParseAsync(Stream file, string fileName, CancellationToken ct = default)
    {
        await RequireAsync();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        DataTable table;
        using (var reader = fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
                   ? ExcelReaderFactory.CreateCsvReader(file) : ExcelReaderFactory.CreateReader(file))
        {
            var ds = reader.AsDataSet();
            if (ds.Tables.Count == 0) return [];
            table = ds.Tables[0];
        }

        var rows = new List<ProductImportRow>();
        // legacy: the first row is the header; rows without a Thai name (column 2) are ignored
        for (var i = 1; i < table.Rows.Count; i++)
        {
            var dr = table.Rows[i];
            if (Str(dr, 1) == "") continue;
            rows.Add(new ProductImportRow
            {
                IsSelect = true,
                Code = Str(dr, 0), NameThai = Str(dr, 1), NameEng = Str(dr, 2), Price = Dec(dr, 3),
                UnitMain = Str(dr, 4, 50), Category = Str(dr, 5, 50), Brand = Str(dr, 6, 50), Type = Str(dr, 7, 50),
                Group1 = Str(dr, 8, 50), Dimension1 = Str(dr, 9, 50), LocationMain = Str(dr, 10, 50), LocationSub = Str(dr, 11, 50),
                Weight = Str(dr, 12, 50), Size = Str(dr, 13, 50), Generation = Str(dr, 14, 50), Color = Str(dr, 15, 50),
                Sku1 = Str(dr, 16, 50), Sku2 = Str(dr, 17, 50), Sku3 = Str(dr, 18, 50), Sku4 = Str(dr, 19, 50), Sku5 = Str(dr, 20, 50),
                Remark = Str(dr, 21, 500),
                Price1 = Dec(dr, 22), Price2 = Dec(dr, 23), Price3 = Dec(dr, 24), Price4 = Dec(dr, 25), Price5 = Dec(dr, 26), Price6 = Dec(dr, 27),
                IsNew = Str(dr, 28)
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

    private static string Str(DataRow dr, int i, int max = 0)
    {
        if (i >= dr.Table.Columns.Count || dr[i] is DBNull) return "";
        var s = Convert.ToString(dr[i], CultureInfo.InvariantCulture)?.Trim() ?? "";
        return max > 0 && s.Length > max ? s[..max] : s;
    }

    private static decimal Dec(DataRow dr, int i)
    {
        if (i >= dr.Table.Columns.Count || dr[i] is DBNull) return 0;
        if (dr[i] is double d) return (decimal)d;
        return decimal.TryParse(Convert.ToString(dr[i], CultureInfo.InvariantCulture)?.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }

    // ---------------------------------------------------------------- check a row (legacy GetPropertyError)
    private static async Task<long> FindAsync(UBDbContext db, string sql, string value, CancellationToken ct)
        => (await db.Database.SqlQueryRaw<long>(sql, value).ToListAsync(ct)).FirstOrDefault();

    private static async Task<long> FindLocationAsync(UBDbContext db, string name, CancellationToken ct)
    {
        // legacy looks up NameThai; the legacy export writes IDCode, so both are accepted
        var id = await FindAsync(db, "SELECT TOP 1 CAST(LocationDTLID AS bigint) AS Value FROM Product_LocationDTL WHERE NameThai = {0}", name, ct);
        return id > 0 ? id : await FindAsync(db, "SELECT TOP 1 CAST(LocationDTLID AS bigint) AS Value FROM Product_LocationDTL WHERE IDCode = {0}", name, ct);
    }

    private static async Task<string> CheckAsync(UBDbContext db, ProductImportRow r, CancellationToken ct)
    {
        var err = new StringBuilder();
        void Add(string m) => err.Append(" | ").Append(m);

        if (r.IsNew == "") r.IsNew = "Y";
        else if (r.IsNew != "Y" && r.IsNew != "N") Add("ข้อมูล IsNew ไม่ถูกต้อง[Y,N]");
        var isNew = r.IsNew == "Y";

        if (r.Code == "") Add("กรุณาระบุข้อมูลรหัสสินค้า");
        else if (r.Code == "อัตโนมัติ") Add("ไม่รองรับรหัส \"อัตโนมัติ\" ในการนำเข้า กรุณาระบุรหัสสินค้า");
        else
        {
            r.ProductId = await FindAsync(db, "SELECT TOP 1 CAST(ProductID AS bigint) AS Value FROM Product WHERE IsDelete = 0 AND ProductCode = {0}", r.Code, ct);
            if (isNew && r.ProductId > 0) Add("รหัสสินค้าซ้ำ");
            if (!isNew && r.ProductId == 0) Add("ไม่พบรหัสสินค้า : " + r.Code);
        }
        if (r.NameThai == "" && isNew) Add("กรุณาระบุชื่อสินค้า");
        if (r.Price <= 0 && isNew) Add("กรุณาระบุราคา");

        if (r.UnitMain == "") { if (isNew) Add("กรุณาระบุข้อมูลหน่วยนับหลัก"); r.UnitId = 0; }
        else
        {
            r.UnitId = await FindAsync(db, "SELECT TOP 1 CAST(UnitID AS bigint) AS Value FROM Product_Unit WHERE CodeThai = {0}", r.UnitMain, ct);
            if (r.UnitId == 0) Add("ไม่พบหน่วยนับหลักในระบบ");
        }

        async Task<long> Opt(string value, string sql, string msg)
        {
            if (value == "") return 0;
            var id = await FindAsync(db, sql, value, ct);
            if (id <= 0) Add(msg);
            return id;
        }
        r.CategoryId = await Opt(r.Category, "SELECT TOP 1 CAST(CategoryID AS bigint) AS Value FROM ProductCategory WHERE NameThai = {0}", "ไม่พบหมวดสินค้าในระบบ");
        r.BrandId = await Opt(r.Brand, "SELECT TOP 1 CAST(ProductBrandID AS bigint) AS Value FROM ProductBrand WHERE NameThai = {0}", "ไม่พบยี่ห้อสินค้าในระบบ");
        r.TypeId = await Opt(r.Type, "SELECT TOP 1 CAST(ProductTypeID AS bigint) AS Value FROM ProductType WHERE NameThai = {0}", "ไม่พบประเภทสินค้าในระบบ");
        r.GroupId = await Opt(r.Group1, "SELECT TOP 1 CAST(MasterID AS bigint) AS Value FROM ProductGroup WHERE CodeThai = {0}", "ไม่พบกลุ่มสินค้าในระบบ");
        r.DimensionId = await Opt(r.Dimension1, "SELECT TOP 1 CAST(MasterID AS bigint) AS Value FROM ProductDimension WHERE CodeThai = {0}", "ไม่พบมิติสินค้าในระบบ");

        if (r.LocationMain != "")
        {
            r.LocationMainId = await FindLocationAsync(db, r.LocationMain, ct);
            if (r.LocationMainId <= 0) Add("ไม่พบตำแหน่งเก็บสินค้าในระบบ : " + r.LocationMain);
        }
        if (r.LocationSub != "")
        {
            r.LocationSubId = await FindLocationAsync(db, r.LocationSub, ct);
            if (r.LocationSubId <= 0) Add("ไม่พบตำแหน่งเก็บสินค้าในระบบ : " + r.LocationSub);
        }
        return err.Length == 0 ? "" : err.ToString(3, err.Length - 3);
    }

    // ---------------------------------------------------------------- save
    private sealed class LocRow { public long LocationId { get; set; } }

    public async Task<(int Total, int Success)> ImportAsync(IReadOnlyList<ProductImportRow> rows, CancellationToken ct = default)
    {
        await RequireAsync();
        var uid = await UserIdAsync();
        if (uid <= 0) throw new UnauthorizedAccessException("ไม่พบข้อมูลผู้ใช้งานปัจจุบัน");
        if (rows.Count == 0) return (0, 0);

        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        await using var tr = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var ok = 0;
        try
        {
            var now = DateTime.Now;
            var importId = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(ImportTXID), 0) + 1 AS bigint) AS Value FROM ImportLog WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
            await db.Database.ExecuteSqlRawAsync("INSERT INTO ImportLog (ImportTXID, TableID, ImportRow, UserID, ImportDate) VALUES ({0}, {1}, 0, {2}, {3})",
                new object[] { importId, ProductMenuId, uid, now }, ct);

            var created = false;
            foreach (var r in rows.Where(x => x.IsSelect))
            {
                if (r.IsNew == "Y")
                {
                    // the same code may appear twice in one file
                    var dup = await FindAsync(db, "SELECT TOP 1 CAST(ProductID AS bigint) AS Value FROM Product WHERE IsDelete = 0 AND ProductCode = {0}", r.Code, ct);
                    if (dup > 0) throw new InvalidOperationException($"แถว {r.RowNo}: รหัสสินค้าซ้ำ ({r.Code})");
                    await InsertAsync(db, r, importId, uid, now, ct);
                    created = true;
                }
                else await UpdateAsync(db, r, uid, now, ct);
                ok++;
            }
            if (created) await db.Database.ExecuteSqlRawAsync("UPDATE RunningFormat SET IsReset = 0 WHERE MenuID = {0}", new object[] { ProductMenuId }, ct);   // legacy UpdateLastID
            await db.Database.ExecuteSqlRawAsync("INSERT INTO Activity (ActivityDate, MenuID, UserID, Action, ComputerName, Remark) VALUES ({0}, {1}, {2}, 'Import', {3}, '')",
                new object[] { now, ProductMenuId, uid, Environment.MachineName }, ct);
            await tr.CommitAsync(ct);
        }
        catch { await tr.RollbackAsync(ct); throw; }
        return (rows.Count, ok);
    }

    private static async Task InsertAsync(UBDbContext db, ProductImportRow r, long importId, long uid, DateTime now, CancellationToken ct)
    {
        var id = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(ProductID), 0) + 1 AS bigint) AS Value FROM Product WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
        var cols = new List<(string Name, object? Value)>
        {
            ("ProductID", id), ("ProductCode", r.Code), ("ProductName", r.NameThai), ("ProductNameEng", r.NameEng),
            ("CostType", 1), ("PriceStandard", r.Price), ("Price1", r.Price1), ("Price2", r.Price2), ("Price3", r.Price3),
            ("Price4", r.Price4), ("Price5", r.Price5), ("Price6", r.Price6),
            ("TaxType", 0), ("IsSN", 0), ("IsProductSet", 0),
            ("UnitMainID", r.UnitId), ("UnitMainIDBuy", r.UnitId), ("UnitSecondID", r.UnitId), ("ProductFomulaID", 0),
            ("ProductCategoryID", r.CategoryId), ("ProductBrandID", r.BrandId), ("ProductTypeID", r.TypeId), ("ProductGroupID", r.GroupId),
            ("ProductGroup1", 0), ("ProductGroup2", 0), ("ProductGroup3", 0), ("ProductGroup4", 0), ("ProductGroup5", 0),
            ("ProductDimension1", r.DimensionId), ("ProductDimension2", 0), ("ProductDimension3", 0), ("ProductDimension4", 0), ("ProductDimension5", 0),
            ("Weight", r.Weight), ("Size", r.Size), ("Generation", r.Generation), ("Color", r.Color),
            ("Remark", r.Remark), ("CreateBy", uid), ("CreateTime", now), ("IsInActive", 0), ("IsDelete", 0),
            ("ImportTXID", importId), ("ProductGuaranteeID", 0),
            ("sku1", r.Sku1), ("sku2", r.Sku2), ("sku3", r.Sku3), ("sku4", r.Sku4), ("sku5", r.Sku5), ("BarCode", "")
        };
        var sql = $"INSERT INTO Product ({string.Join(",", cols.Select(c => c.Name))}) VALUES ({string.Join(",", cols.Select((_, i) => "{" + i + "}"))})";
        await db.Database.ExecuteSqlRawAsync(sql, cols.Select(c => c.Value ?? DBNull.Value).ToArray(), ct);

        await SaveLocationsAsync(db, id, r, ct);
        if (r.UnitId > 0) await AddUnitsAsync(db, id, r.UnitId, ct);
    }

    /// <summary>Update only the cells that were filled in (legacy: empty cells keep the existing value).</summary>
    private static async Task UpdateAsync(UBDbContext db, ProductImportRow r, long uid, DateTime now, CancellationToken ct)
    {
        var sets = new List<(string Col, object Value)>();
        void S(string col, string v) { if (v != "") sets.Add((col, v)); }
        void N(string col, decimal v) { if (v > 0) sets.Add((col, v)); }
        void K(string col, long v) { if (v > 0) sets.Add((col, v)); }
        S("ProductCode", r.Code); S("ProductName", r.NameThai); S("ProductNameEng", r.NameEng); S("Remark", r.Remark);
        N("PriceStandard", r.Price); N("Price1", r.Price1); N("Price2", r.Price2); N("Price3", r.Price3); N("Price4", r.Price4); N("Price5", r.Price5); N("Price6", r.Price6);
        K("UnitMainID", r.UnitId); K("UnitMainIDBuy", r.UnitId); K("UnitSecondID", r.UnitId);
        K("ProductCategoryID", r.CategoryId); K("ProductTypeID", r.TypeId); K("ProductBrandID", r.BrandId); K("ProductGroupID", r.GroupId); K("ProductDimension1", r.DimensionId);
        S("Weight", r.Weight); S("Size", r.Size); S("Generation", r.Generation); S("Color", r.Color);
        S("sku1", r.Sku1); S("sku2", r.Sku2); S("sku3", r.Sku3); S("sku4", r.Sku4); S("sku5", r.Sku5);
        sets.Add(("ModifiedBy", uid)); sets.Add(("ModifiedTime", now));

        var sql = "UPDATE Product SET " + string.Join(", ", sets.Select((s, i) => s.Col + " = {" + i + "}")) + " WHERE ProductID = {" + sets.Count + "}";
        await db.Database.ExecuteSqlRawAsync(sql, sets.Select(s => s.Value).Append(r.ProductId).ToArray(), ct);

        if (r.LocationMainId > 0 || r.LocationSubId > 0)
        {
            await db.Database.ExecuteSqlRawAsync("UPDATE Product_LocationS SET IsDelete = 1 WHERE RefID = {0} AND IsDelete = 0", new object[] { r.ProductId }, ct);
            await SaveLocationsAsync(db, r.ProductId, r, ct);
        }
        if (r.UnitId > 0)
        {
            var has = (await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Product_UOM WHERE RefID = {0} AND IsDelete = 0", r.ProductId).ToListAsync(ct)).First();
            if (has == 0) await AddUnitsAsync(db, r.ProductId, r.UnitId, ct);
        }
    }

    /// <summary>Legacy GetLocationDTL: SEQ 1 = main location (IsMain 'Y'), SEQ 2 = sub location (IsMain '1').</summary>
    private static async Task SaveLocationsAsync(UBDbContext db, long productId, ProductImportRow r, CancellationToken ct)
    {
        async Task One(long detailId, long seq, string isMain)
        {
            if (detailId <= 0) return;
            var loc = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(RefID, 0) AS bigint) AS Value FROM Product_LocationDTL WHERE LocationDTLID = {0}", detailId).ToListAsync(ct)).FirstOrDefault();
            var id = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(ID), 0) + 1 AS bigint) AS Value FROM Product_LocationS WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Product_LocationS (ID, SEQ, RefID, LocationID, LocationDTLID, KeepMin, KeepMax, IsDelete, IsInActive, IsMain) VALUES ({0}, {1}, {2}, {3}, {4}, 0, 0, 0, 0, {5})",
                new object[] { id, seq, productId, loc, detailId, isMain }, ct);
        }
        await One(r.LocationMainId, 1, "Y");
        await One(r.LocationSubId, 2, "1");
    }

    /// <summary>Legacy GetUnitDAOs: one buy row (B) and one sell row (S) with rate 1.</summary>
    private static async Task AddUnitsAsync(UBDbContext db, long productId, long unitId, CancellationToken ct)
    {
        foreach (var kind in new[] { "B", "S" })
        {
            var id = (await db.Database.SqlQueryRaw<long>("SELECT CAST(ISNULL(MAX(UOMID), 0) + 1 AS bigint) AS Value FROM Product_UOM WITH (UPDLOCK, HOLDLOCK)").ToListAsync(ct)).First();
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Product_UOM (UOMID, SEQ, RefID, BuyOrSell, UnitID, Rate, Remark, IsDelete, IsInActive) VALUES ({0}, 1, {1}, {2}, {3}, 1, '', 0, 0)",
                new object[] { id, productId, kind, unitId }, ct);
        }
    }

    // ---------------------------------------------------------------- export (template)
    private sealed class ExportRow
    {
        public string? Code { get; set; } public string? NameThai { get; set; } public string? NameEng { get; set; } public decimal Price { get; set; }
        public string? UnitMain { get; set; } public string? ProductCategory { get; set; } public string? ProductBrand { get; set; } public string? ProductType { get; set; }
        public string? ProductGroup1 { get; set; } public string? ProductDimension1 { get; set; } public string? LocationMain { get; set; } public string? LocationSub { get; set; }
        public string? Weight { get; set; } public string? Size { get; set; } public string? Generation { get; set; } public string? Color { get; set; }
        public string? Sku1 { get; set; } public string? Sku2 { get; set; } public string? Sku3 { get; set; } public string? Sku4 { get; set; } public string? Sku5 { get; set; }
        public string? Remark { get; set; }
        public decimal Price1 { get; set; } public decimal Price2 { get; set; } public decimal Price3 { get; set; } public decimal Price4 { get; set; } public decimal Price5 { get; set; } public decimal Price6 { get; set; }
    }

    public async Task<(string[] Headers, List<string[]> Rows)> GetExportAsync(CancellationToken ct = default)
    {
        await RequireAsync();
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var data = await db.Database.SqlQueryRaw<ExportRow>(
            "SELECT p.ProductCode AS Code, p.ProductName AS NameThai, p.ProductNameEng AS NameEng, CAST(ISNULL(p.PriceStandard, 0) AS decimal(18,2)) AS Price, " +
            "u.CodeThai AS UnitMain, c.NameThai AS ProductCategory, b.NameThai AS ProductBrand, t.NameThai AS ProductType, pg.CodeThai AS ProductGroup1, d.CodeThai AS ProductDimension1, " +
            "ld.IDCode AS LocationMain, ld2.IDCode AS LocationSub, p.Weight AS Weight, p.Size AS Size, p.Generation AS Generation, p.Color AS Color, " +
            "p.sku1 AS Sku1, p.sku2 AS Sku2, p.sku3 AS Sku3, p.sku4 AS Sku4, p.sku5 AS Sku5, p.Remark AS Remark, " +
            "CAST(ISNULL(p.Price1, 0) AS decimal(18,2)) AS Price1, CAST(ISNULL(p.Price2, 0) AS decimal(18,2)) AS Price2, CAST(ISNULL(p.Price3, 0) AS decimal(18,2)) AS Price3, " +
            "CAST(ISNULL(p.Price4, 0) AS decimal(18,2)) AS Price4, CAST(ISNULL(p.Price5, 0) AS decimal(18,2)) AS Price5, CAST(ISNULL(p.Price6, 0) AS decimal(18,2)) AS Price6 " +
            "FROM Product p " +
            "LEFT OUTER JOIN Product_Unit u ON u.UnitID = p.UnitMainID " +
            "LEFT OUTER JOIN ProductCategory c ON c.CategoryID = p.ProductCategoryID " +
            "LEFT OUTER JOIN ProductBrand b ON b.ProductBrandID = p.ProductBrandID " +
            "LEFT OUTER JOIN ProductType t ON t.ProductTypeID = p.ProductTypeID " +
            "LEFT OUTER JOIN ProductGroup pg ON pg.MasterID = p.ProductGroup1 " +
            "LEFT OUTER JOIN ProductDimension d ON d.MasterID = p.ProductDimension1 " +
            "LEFT OUTER JOIN Product_LocationS pl ON pl.RefID = p.ProductID AND pl.SEQ = 1 AND pl.IsMain = 'Y' AND pl.IsDelete = 0 " +
            "LEFT OUTER JOIN Product_LocationDTL ld ON ld.LocationDTLID = pl.LocationDTLID " +
            "LEFT OUTER JOIN Product_LocationS pl2 ON pl2.RefID = p.ProductID AND pl2.SEQ = 2 AND pl2.IsMain = '1' AND pl2.IsDelete = 0 " +
            "LEFT OUTER JOIN Product_LocationDTL ld2 ON ld2.LocationDTLID = pl2.LocationDTLID " +
            "WHERE p.IsDelete = 0 AND p.IsInActive = 0 ORDER BY p.ProductCode").ToListAsync(ct);

        string[] headers = ["Code", "NameThai", "NameEng", "Price", "UnitMain", "ProductCategory", "ProductBrand", "ProductType", "ProductGroup1", "ProductDimension1",
            "LocationMain", "LocationSub", "Weight", "Size", "Generation", "Color", "sku1", "sku2", "sku3", "sku4", "sku5", "Remark",
            "Price1", "Price2", "Price3", "Price4", "Price5", "Price6", "IsNew"];
        string M(decimal v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        var rows = data.Select(x => new[]
        {
            x.Code ?? "", x.NameThai ?? "", x.NameEng ?? "", M(x.Price), x.UnitMain ?? "", x.ProductCategory ?? "", x.ProductBrand ?? "", x.ProductType ?? "",
            x.ProductGroup1 ?? "", x.ProductDimension1 ?? "", x.LocationMain ?? "", x.LocationSub ?? "", x.Weight ?? "", x.Size ?? "", x.Generation ?? "", x.Color ?? "",
            x.Sku1 ?? "", x.Sku2 ?? "", x.Sku3 ?? "", x.Sku4 ?? "", x.Sku5 ?? "", x.Remark ?? "",
            M(x.Price1), M(x.Price2), M(x.Price3), M(x.Price4), M(x.Price5), M(x.Price6), "N"
        }).ToList();
        return (headers, rows);
    }
}
