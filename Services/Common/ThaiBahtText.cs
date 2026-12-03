namespace UB.Web.Services.Common;

/// <summary>Converts an amount to Thai baht words, e.g. 3000.50 → "สามพันบาทห้าสิบสตางค์".</summary>
public static class ThaiBahtText
{
    private static readonly string[] Digits = { "ศูนย์", "หนึ่ง", "สอง", "สาม", "สี่", "ห้า", "หก", "เจ็ด", "แปด", "เก้า" };
    private static readonly string[] Places = { "", "สิบ", "ร้อย", "พัน", "หมื่น", "แสน" };

    public static string Convert(decimal amount)
    {
        if (amount == 0) return "ศูนย์บาทถ้วน";
        var neg = amount < 0; amount = Math.Abs(Math.Round(amount, 2));
        var baht = (long)Math.Floor(amount);
        var satang = (int)Math.Round((amount - baht) * 100);
        var s = (neg ? "ลบ" : "") + (baht > 0 ? ReadNumber(baht) + "บาท" : "");
        s += satang == 0 ? "ถ้วน" : ReadNumber(satang) + "สตางค์";
        return s;
    }

    private static string ReadNumber(long n)
    {
        if (n >= 1_000_000) return ReadNumber(n / 1_000_000) + "ล้าน" + (n % 1_000_000 > 0 ? ReadBelowMillion(n % 1_000_000) : "");
        return ReadBelowMillion(n);
    }

    private static string ReadBelowMillion(long n)
    {
        var digits = n.ToString();
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < digits.Length; i++)
        {
            var d = digits[i] - '0'; var pos = digits.Length - i - 1;
            if (d == 0) continue;
            if (pos == 1) sb.Append(d == 1 ? "" : d == 2 ? "ยี่" : Digits[d]);
            else if (pos == 0) sb.Append(d == 1 && digits.Length > 1 ? "เอ็ด" : Digits[d]);
            else sb.Append(Digits[d]);
            sb.Append(Places[pos]);
        }
        return sb.ToString();
    }
}
