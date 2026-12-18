using System.Globalization;
using System.Text;

namespace UB.Web.Services.ProductStock;

/// <summary>Code 128 (subset B, with checksum – like the legacy BarcodeDrawFactory.Code128WithChecksum) rendered as an inline SVG.</summary>
public static class Code128
{
    // bar/space widths of the 107 symbols: values 0-102 data, 103-105 start A/B/C, 106 stop
    private static readonly string[] Patterns =
    [
        "212222","222122","222221","121223","121322","131222","122213","122312","132212","221213","221312","231212","112232","122132","122231","113222",
        "123122","123221","223211","221132","221231","213212","223112","312131","311222","321122","321221","312212","322112","322211","212123","212321",
        "232121","111323","131123","131321","112313","132113","132311","211313","231113","231311","112133","112331","132131","113123","113321","133121",
        "313121","211331","231131","213113","213311","213131","311123","311321","331121","312113","312311","332111","314111","221411","431111","111224",
        "111422","121124","121421","141122","141221","112214","112412","122114","122411","142112","142211","241211","221114","413111","241112","134111",
        "111242","121142","121241","114212","124112","124211","411212","421112","421211","212141","214121","412121","111143","111341","131141","114113",
        "114311","411113","411311","113141","114131","311141","411131","211412","211214","211232","2331112"
    ];

    /// <summary>Can the text be encoded (printable ASCII only)?</summary>
    public static bool CanEncode(string text) => text.Length > 0 && text.All(c => c is >= ' ' and <= '~');

    /// <summary>SVG of the bars only (module = 1 unit); null when the text has characters Code 128-B cannot carry.</summary>
    public static string? ToSvg(string text, int height = 40, double moduleWidth = 1.6)
    {
        if (!CanEncode(text)) return null;
        var values = new List<int> { 104 };
        values.AddRange(text.Select(c => c - 32));
        var sum = 104;
        for (var i = 1; i < values.Count; i++) sum += values[i] * i;
        values.Add(sum % 103);
        values.Add(106);

        const int quiet = 10;
        var x = quiet;
        var bars = new StringBuilder();
        foreach (var v in values)
        {
            var bar = true;
            foreach (var ch in Patterns[v])
            {
                var w = ch - '0';
                if (bar) bars.Append(CultureInfo.InvariantCulture, $"<rect x=\"{x}\" y=\"0\" width=\"{w}\" height=\"{height}\"/>");
                x += w; bar = !bar;
            }
        }
        var total = x + quiet;
        return string.Create(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{total * moduleWidth:0.#}\" height=\"{height}\" viewBox=\"0 0 {total} {height}\" preserveAspectRatio=\"none\" shape-rendering=\"crispEdges\" fill=\"#000\">{bars}</svg>");
    }
}
