using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class BankAccount
{
    public long BankAccountId { get; set; }
    public long BankId { get; set; }
    public long CustomerId { get; set; }
    public string? BankAccountCode { get; set; }
    public string? BankAccountNo { get; set; }
    public string? Remark { get; set; }
    public int IsInActive { get; set; }
    public int IsDelete { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }

    [NotMapped] public string? BankCode { get; set; }
    [NotMapped] public string? BankNameThai { get; set; }
    [NotMapped] public string? CustomerName { get; set; }
    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
}
