using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Province
{
    public int? ProvinceId { get; set; }
    public string? ProvinceCode { get; set; }
    public string? ProvinceName { get; set; }
    public int? GeoId { get; set; }
    public string? ProvinceNameEng { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public string? Remark { get; set; }

    [NotMapped]
    public string? CreateByUserName { get; set; }

    [NotMapped]
    public string? ModifiedByUserName { get; set; }
}