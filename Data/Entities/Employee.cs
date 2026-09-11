using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Employee
{
    public long EmpId { get; set; }

    public string? EmpCode { get; set; }

    public string? Title { get; set; }

    public string? TitleEng { get; set; }

    public string? Firstname { get; set; }

    public string? LastName { get; set; }

    public string? FirstnameEng { get; set; }

    public string? LastNameEng { get; set; }

    public string? NickName { get; set; }

    public DateTime? StartDate { get; set; }

    public string? WorkingStatus { get; set; }

    public long? EmpGroupId { get; set; }

    public long? PositionId { get; set; }

    public int? ViewLevel { get; set; }

    public long? TerritoryId { get; set; }

    public long? AddressId { get; set; }

    public long? HistoryId { get; set; }

    public string? Remark { get; set; }

    public long? CreateBy { get; set; }

    public DateTime? CreateTime { get; set; }

    public long? ModifiedBy { get; set; }

    public DateTime? ModifiedTime { get; set; }

    public int? IsInActive { get; set; }

    public int? IsDelete { get; set; }

    public decimal? Commission { get; set; }

    public long? CommissionId { get; set; }

    public decimal? TargetPerMonth { get; set; }

    [NotMapped]
    public string? CreateByUserName { get; set; }

    [NotMapped]
    public string? ModifiedByUserName { get; set; }

    [NotMapped]
    public Address? Address { get; set; }

    [NotMapped]
    public History? History { get; set; }

    public ICollection<AdminUser> Users { get; set; } = [];
}