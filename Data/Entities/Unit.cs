using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Unit
{
    public long UnitId { get; set; }
    public string? UnitCode { get; set; }
    public string? CodeThai { get; set; }
    public string? CodeEng { get; set; }
    public string? Remark { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }

    [NotMapped]
    public string? CreateByUserName { get; set; }

    [NotMapped]
    public string? ModifiedByUserName { get; set; }
}
