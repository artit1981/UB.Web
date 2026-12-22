using System.Data;
using System.Globalization;
using System.Text;
using ExcelDataReader;

namespace UB.Web.Services.Common;

/// <summary>Reads an import file (xls / xlsx / csv) like the legacy frmImport.OpenFile: first sheet, header row removed.</summary>
public static class ImportFile
{
    public static List<DataRow> ReadRows(Stream file, string fileName)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var reader = fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)
            ? ExcelReaderFactory.CreateCsvReader(file) : ExcelReaderFactory.CreateReader(file);
        var ds = reader.AsDataSet();
        if (ds.Tables.Count == 0) return [];
        return ds.Tables[0].Rows.Cast<DataRow>().Skip(1).ToList();
    }

    public static string Str(DataRow dr, int i, int max = 0)
    {
        if (i >= dr.Table.Columns.Count || dr[i] is DBNull) return "";
        var s = Convert.ToString(dr[i], CultureInfo.InvariantCulture)?.Trim() ?? "";
        return max > 0 && s.Length > max ? s[..max] : s;
    }

    public static decimal Dec(DataRow dr, int i)
    {
        if (i >= dr.Table.Columns.Count || dr[i] is DBNull) return 0;
        if (dr[i] is double d) return (decimal)d;
        return decimal.TryParse(Convert.ToString(dr[i], CultureInfo.InvariantCulture)?.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var v) ? v : 0;
    }
}
