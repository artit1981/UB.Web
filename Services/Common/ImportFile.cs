using System.Data;
using System.Globalization;
using System.Text;
using ExcelDataReader;

namespace UB.Web.Services.Common;

/// <summary>Reads an import file (xls / xlsx / csv) like the legacy frmImport.OpenFile: first sheet, header row removed.</summary>
public static class ImportFile
{
    /// <summary>
    /// Opens xls / xlsx / csv. A csv saved by Excel on a Thai PC is Windows-874 (not UTF-8), so the text is decoded here:
    /// BOM (UTF-8 / UTF-16) → as marked, valid UTF-8 → UTF-8, anything else → Windows-874. It is then handed over as UTF-8.
    /// </summary>
    public static IExcelDataReader OpenReader(Stream file, string fileName)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if (!fileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) return ExcelReaderFactory.CreateReader(file);
        using var ms = new MemoryStream();
        file.CopyTo(ms);
        var bytes = ms.ToArray();
        string text;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        else if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        else if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF) text = Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);
        else
        {
            try { text = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { text = Encoding.GetEncoding(874).GetString(bytes); }
        }
        var utf8 = new MemoryStream(new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(text)).ToArray());
        return ExcelReaderFactory.CreateCsvReader(utf8);
    }

    public static List<DataRow> ReadRows(Stream file, string fileName)
    {
        using var reader = OpenReader(file, fileName);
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
