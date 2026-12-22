using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace UB.Web.Services.Common;

/// <summary>
/// Minimal one-sheet .xlsx writer (no extra package). Text cells are real text, so codes such as 000123 or Thai text are not changed
/// when the file is opened and saved again in Excel; columns listed in <paramref name="numberColumns"/> are written as numbers.
/// </summary>
public static class XlsxWriter
{
    public static byte[] Build(string sheetName, IReadOnlyList<string> headers, IEnumerable<IReadOnlyList<string>> rows, ISet<int>? numberColumns = null)
    {
        numberColumns ??= new HashSet<int>();
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            Add(zip, "[Content_Types].xml", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>
""");
            Add(zip, "_rels/.rels", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
""");
            Add(zip, "xl/workbook.xml", $"""
<?xml version="1.0" encoding="UTF-8" standalone="yes"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="{Esc(sheetName)}" sheetId="1" r:id="rId1"/></sheets></workbook>
""");
            Add(zip, "xl/_rels/workbook.xml.rels", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
""");
            // style 1 = bold header
            Add(zip, "xl/styles.xml", """
<?xml version="1.0" encoding="UTF-8" standalone="yes"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="2"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="2"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="0" borderId="0" xfId="0" applyFont="1"/></cellXfs></styleSheet>
""");

            var sb = new StringBuilder("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
            var r = 1;
            sb.Append("<row r=\"").Append(r++).Append("\">");
            for (var c = 0; c < headers.Count; c++) sb.Append(Text(c, 1, headers[c], 1));
            sb.Append("</row>");
            foreach (var row in rows)
            {
                var rn = r++;
                sb.Append("<row r=\"").Append(rn).Append("\">");
                for (var c = 0; c < row.Count; c++)
                {
                    var v = row[c] ?? "";
                    if (v == "") continue;
                    if (numberColumns.Contains(c) && decimal.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var d))
                        sb.Append("<c r=\"").Append(Ref(c, rn)).Append("\"><v>").Append(d.ToString(CultureInfo.InvariantCulture)).Append("</v></c>");
                    else sb.Append(Text(c, rn, v, 0));
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            Add(zip, "xl/worksheets/sheet1.xml", sb.ToString());
        }
        return ms.ToArray();
    }

    private static string Text(int col, int row, string v, int style)
        => $"<c r=\"{Ref(col, row)}\" t=\"inlineStr\"{(style > 0 ? " s=\"" + style + "\"" : "")}><is><t xml:space=\"preserve\">{Esc(v)}</t></is></c>";

    private static string Ref(int col, int row)
    {
        var s = "";
        for (var n = col + 1; n > 0; n = (n - 1) / 26) s = (char)('A' + (n - 1) % 26) + s;
        return s + row;
    }

    private static string Esc(string v)
        => SecurityElement.Escape(new string(v.Where(ch => ch == '\t' || ch == '\n' || ch == '\r' || ch >= ' ').ToArray())) ?? "";

    private static void Add(ZipArchive zip, string name, string content)
    {
        var e = zip.CreateEntry(name);
        using var w = new StreamWriter(e.Open(), new UTF8Encoding(false));
        w.Write(content.TrimStart());
    }
}
