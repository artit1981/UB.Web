namespace UB.Web.Data.Entities;

public sealed class RunningFormatSN
{
    public string? FormatFront { get; set; }
    public string? FormatDate { get; set; }
    public string? FormatMidle { get; set; }
    public int RunningCount { get; set; }
    public string? FormatYear { get; set; }
    public long LastNo { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public string? CreateByUserName { get; set; }
    public string? ModifiedByUserName { get; set; }
}
