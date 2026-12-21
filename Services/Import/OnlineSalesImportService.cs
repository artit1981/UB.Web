using System.Data;
using System.Globalization;
using System.Text;
using ExcelDataReader;
using Microsoft.EntityFrameworkCore;
using UB.Web.Data.Context;
using UB.Web.Services.Common;

namespace UB.Web.Services.Import;

public sealed class OnlineSalesRow
{
    public bool IsSelect { get; set; }
    public DateTime? TxDate { get; set; }
    public string TxNo { get; set; } = "";
    public string TxDesc { get; set; } = "";
    public string ExternalCode { get; set; } = "";
    public decimal TxAmount { get; set; }
    public long OrderId { get; set; }
    public string InternalCode { get; set; } = "";
    public string OrderStatus { get; set; } = "";
    public decimal GrandTotal { get; set; }
    public decimal DiffAmount { get; set; }
    public decimal DiffPercen { get; set; }
}

public interface IOnlineSalesImportService
{
    /// <summary>company = "Shopee" (csv) or "Lazada" (xls/xlsx). Throws InvalidOperationException with the legacy message when the layout is wrong.</summary>
    Task<IReadOnlyList<OnlineSalesRow>> ParseAsync(string company, Stream file, string fileName, CancellationToken ct = default);
}

/// <summary>
/// Legacy frmImportOrderOnline + ShopeeImport / LazadaImport: reads the marketplace payout file, finds our document by the
/// customer PO number (Invoice / Shiping / InvoiceOnline / InvoiceAbb) and lets the user create a ReceiptCut from the matches.
/// </summary>
public sealed class OnlineSalesImportService : IOnlineSalesImportService
{
    private const string Route = "/import-online-sales";
    private readonly IDbContextFactory<UBDbContext> _dbFactory;
    private readonly ICurrentMenuPermissionService _permission;

    public OnlineSalesImportService(IDbContextFactory<UBDbContext> dbFactory, ICurrentMenuPermissionService permission)
    {
        _dbFactory = dbFactory; _permission = permission;
    }

    private sealed class PoRow { public long OrderId { get; set; } public string? OrderCode { get; set; } public decimal GrandTotal { get; set; } public string? OrderStatus { get; set; } }

    public async Task<IReadOnlyList<OnlineSalesRow>> ParseAsync(string company, Stream file, string fileName, CancellationToken ct = default)
    {
        var p = await _permission.GetAsync(Route);
        if (p is null || !p.CanAdd) throw new UnauthorizedAccessException("คุณไม่มีสิทธิ์ใช้งานหน้านี้");
        var rows = company == "Shopee" ? ReadShopee(file) : ReadLazada(file);
        foreach (var r in rows)
        {
            if (r.ExternalCode != "")
            {
                var o = await FindByPoAsync(r.ExternalCode, ct);
                r.OrderId = o.OrderId; r.InternalCode = (o.OrderCode ?? "").Trim(); r.GrandTotal = o.GrandTotal; r.OrderStatus = (o.OrderStatus ?? "").Trim();
            }
            r.IsSelect = r.OrderId > 0;
            r.DiffAmount = r.TxAmount - r.GrandTotal;
            r.DiffPercen = r.DiffAmount != 0 && r.GrandTotal > 0 ? r.DiffAmount / r.GrandTotal * 100 : 0;
        }
        return rows;
    }

    // legacy GetOrderFromPO: first Orders row with this PO among Invoice 39 / Shiping 41 / InvoiceOnline 111 / InvoiceAbb 116
    private async Task<PoRow> FindByPoAsync(string po, CancellationToken ct)
    {
        await using var db = await _dbFactory.CreateDbContextAsync(ct);
        var r = (await db.Database.SqlQueryRaw<PoRow>(
            "SELECT TOP 1 CAST(OrderID AS bigint) AS OrderId, OrderCode, CAST(ISNULL(GrandTotal, 0) AS decimal(18,4)) AS GrandTotal, OrderStatus " +
            "FROM Orders WHERE IsCancel = 0 AND IsDelete = 0 AND PO = {0} AND TableID IN (39, 41, 111, 116) ORDER BY OrderID", po.Trim()).ToListAsync(ct)).FirstOrDefault();
        return r ?? new PoRow();
    }

    private static decimal Num(object? v) => decimal.TryParse(Convert.ToString(v, CultureInfo.InvariantCulture)?.Replace(",", "").Replace("\"", "").Trim(), NumberStyles.Any, CultureInfo.InvariantCulture, out var d) ? d : 0;

    private static DateTime? Dt(object? v)
    {
        if (v is DateTime d) return d;
        var s = Convert.ToString(v, CultureInfo.InvariantCulture)?.Replace("\"", "").Trim();
        if (string.IsNullOrEmpty(s)) return null;
        string[] fmts = { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "dd-MM-yyyy" };
        if (DateTime.TryParseExact(s, fmts, CultureInfo.InvariantCulture, DateTimeStyles.None, out var x)) return x;
        return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out x) ? x : null;
    }

    // Shopee csv: first 7 lines are headers, then 6 columns: date, payer, amount, description ("... #PO"), status, unit
    private static List<OnlineSalesRow> ReadShopee(Stream file)
    {
        var list = new List<OnlineSalesRow>();
        using var reader = new StreamReader(file, Encoding.UTF8);
        var lines = new List<string>();
        string? line;
        while ((line = reader.ReadLine()) != null) lines.Add(line);
        var cols = lines.Skip(7).Select(l => l.Split(',')).Where(p => p.Length > 1 || p[0].Trim() != "").ToList();
        if (cols.Count > 0 && cols.Any(p => p.Length != 6)) throw new InvalidOperationException("จำนวนแถวของข้อมูลไม่ถูกต้อง (6 แถว)");
        foreach (var c in cols)
        {
            var desc = c[3].Trim();
            if (desc == "") continue;
            var po = desc.Substring(desc.IndexOf('#') + 1).Trim();   // legacy: text after '#', or the whole text when there is none
            list.Add(new OnlineSalesRow { TxDate = Dt(c[0]), TxNo = c[1].Trim(), TxAmount = Num(c[2]), TxDesc = desc, ExternalCode = po });
        }
        return list;
    }

    // Lazada xls/xlsx: header row, then 22 columns; col 0 date, 4 description, 7 amount, 13 PO. Rows are grouped by date/PO/description and summed.
    private static List<OnlineSalesRow> ReadLazada(Stream file)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        DataTable data;
        using (var reader = ExcelReaderFactory.CreateReader(file))
            data = reader.AsDataSet().Tables[0];
        if (data.Columns.Count != 22) throw new InvalidOperationException("จำนวนแถวของข้อมูลไม่ถูกต้อง (22 แถว)");
        var raw = new List<OnlineSalesRow>();
        for (var i = 1; i < data.Rows.Count; i++)     // row 0 = header
        {
            var dr = data.Rows[i];
            var po = Convert.ToString(dr[13])?.Trim() ?? "";
            if (po == "") continue;
            raw.Add(new OnlineSalesRow { TxDate = Dt(dr[0]), TxNo = po, TxDesc = (Convert.ToString(dr[4]) ?? "").Trim(), ExternalCode = po, TxAmount = Num(dr[7]) });
        }
        return raw.GroupBy(x => new { x.TxDate, x.TxNo, x.TxDesc, x.ExternalCode })
                  .Select(g => new OnlineSalesRow { TxDate = g.Key.TxDate, TxNo = g.Key.TxNo, TxDesc = g.Key.TxDesc, ExternalCode = g.Key.ExternalCode, TxAmount = g.Sum(x => x.TxAmount) }).ToList();
    }
}
