using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class VatType
{
    public long VatTypeId { get; set; }
    public string? Type { get; set; }
    public decimal VatRate { get; set; }
    public string? VatTypeCode { get; set; }
    public string? NameThai { get; set; }
    public string? NameEng { get; set; }
    public string? Remark { get; set; }
    public int IsInActive { get; set; }
    public int IsDelete { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }

    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
}
