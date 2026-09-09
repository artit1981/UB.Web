namespace UB.Web.Data.Entities;

using System.ComponentModel.DataAnnotations.Schema;
public sealed class Company
{
    public long CompanyId { get; set; }
    public string? CompanyName { get; set; }
    public string? CompanyNameEng { get; set; }
    public string? Owner { get; set; }
    public string? Branch { get; set; }
    public string? TaxId { get; set; }
    public string? TaxType { get; set; }
    public decimal? TaxRate { get; set; }
    public DateTime? RegisterDate { get; set; }
    public string? Remark { get; set; }
    public string? RegisterNo { get; set; }
    public decimal? RegisterAsset { get; set; }
    public decimal? RegisterNum { get; set; }
    public decimal? RegisterCost { get; set; }
    public decimal? CommitteeNum { get; set; }
    public string? CommitteeName { get; set; }
    public long? AddressId { get; set; }
    public long? HistoryId { get; set; }

    public int? CheckLimitReserve { get; set; }
    public int? CheckLimitSellOrder { get; set; }
    public int? IsApproveQua { get; set; }
    public int? IsApproveReserve { get; set; }
    public int? IsApproveSellOrder { get; set; }
    public int? IsApproveOffer { get; set; }
    public int? IsApproveBuyOrder { get; set; }

    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }

    public int IsMainCompany { get; set; }

    public string? BankAccount { get; set; }
    public string? BankAccount2 { get; set; }

    public int? IsApproveInvoice { get; set; }
    public int? IsApproveShiping { get; set; }
    public int? IsApproveBorrow { get; set; }

    public int? CheckLimitInvoice { get; set; }
    public int? CheckLimitShiping { get; set; }
    public decimal? UnderLimit { get; set; }

    public DateTime? ShippingNotAssign { get; set; }
    public DateTime? ShippingNotSuccess { get; set; }

    public Address? Address { get; set; }

    [NotMapped]
    public History? History { get; set; }

    [NotMapped]
    public string? CreateByUserName { get; set; }

    [NotMapped]
    public string? ModifiedByUserName { get; set; }
}