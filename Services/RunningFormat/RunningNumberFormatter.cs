using System.Globalization;
using RunningFormatEntity = UB.Web.Data.Entities.RunningFormat;

namespace UB.Web.Services.RunningFormat;

/// <summary>
/// Shared formatter for RunningFormat codes.
/// Keeps the code-formatting rule in one place so masters and transactions
/// do not implement slightly different prefix/date/separator/number logic.
/// </summary>
public static class RunningNumberFormatter
{
    public static string Build(
        RunningFormatEntity format,
        long nextNo,
        DateTime? now = null)
    {
        var current = now ?? DateTime.Now;
        var result = string.Empty;

        if (!string.Equals(format.FormatFront, "None", StringComparison.OrdinalIgnoreCase))
            result += format.FormatFront ?? string.Empty;

        if (!string.Equals(format.FormatDate, "None", StringComparison.OrdinalIgnoreCase))
        {
            var pattern = (format.FormatDate ?? string.Empty)
                .Replace("mm", "MM", StringComparison.Ordinal);
            var culture = string.Equals(
                format.FormatYear,
                "TH",
                StringComparison.OrdinalIgnoreCase)
                ? new CultureInfo("th-TH")
                : new CultureInfo("en-US");

            result += current.ToString(pattern, culture);
        }

        if (!string.Equals(format.FormatMidle, "None", StringComparison.OrdinalIgnoreCase))
            result += format.FormatMidle ?? string.Empty;

        var count = Math.Clamp(format.RunningCount ?? 0, 0, 10);
        result += count > 0
            ? nextNo.ToString(new string('0', count), CultureInfo.InvariantCulture)
            : nextNo.ToString(CultureInfo.InvariantCulture);

        return result;
    }
}
