using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class RunningFormat
{
    public long MenuId { get; set; }
    public string? System { get; set; }
    public string? Module { get; set; }
    public string? MenuDisplay { get; set; }
    public string? FormatFront { get; set; }
    public string? FormatDate { get; set; }
    public string? FormatMidle { get; set; }
    public int? RunningCount { get; set; }
    public string? FormatYear { get; set; }
    public long? LocationDTLID { get; set; }
    public int? IsReset { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }

    [NotMapped] public long LastNo { get; set; }
    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
    [NotMapped] public string? PreviewCode { get; set; }
}
