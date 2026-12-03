using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class Customer
{
    public long CustomerId { get; set; }
    public string? CustomerType { get; set; }
    public string? CustomerCode { get; set; }
    public string? Subject { get; set; }
    public string? Title { get; set; }
    public string? Firstname { get; set; }
    public string? LastName { get; set; }
    public string? CompanyName { get; set; }
    public string? Position { get; set; }
    public string? Rating { get; set; }
    public string? ContactRole { get; set; }
    public long? SourceId { get; set; }
    public long? LeadId { get; set; }
    public string? Branch { get; set; }
    public long? CompanyTypeId { get; set; }
    public long? CompanyRelateId { get; set; }
    public long? IndustryTypeId { get; set; }
    public long? BusinessTypeId { get; set; }
    public long? DecisionMakerId { get; set; }
    public long? NoOfEmployee { get; set; }
    public decimal? AnnualRevenue { get; set; }
    public decimal? EstimatedBudjet { get; set; }
    public int? IsHoldButget { get; set; }
    public long? CreditGroupId { get; set; }
    public decimal? CreditAmount { get; set; }
    public long? BuyingTimeFrame { get; set; }
    public long? CreditRuleId { get; set; }
    public long? CurrencyId { get; set; }
    public long? CriterionPriceId { get; set; }
    public long? VatTypeId { get; set; }
    public string? Remark { get; set; }
    public long? HistoryId { get; set; }
    public string? IsQuick { get; set; }
    public long? TerritoryId { get; set; }
    public long? AddressId { get; set; }
    public long? AddressIdShip { get; set; }
    public long? EmpId { get; set; }
    public long? BillDay { get; set; }
    public long? ChqDay { get; set; }
    public long? CustomerZoneId { get; set; }
    public long? CustomerGroupId { get; set; }
    public int? IsCorporation { get; set; }
    public string? SendBy { get; set; }
    public string? LeadType { get; set; }
    public string? LeadStatus { get; set; }
    public string? DisqualifyStatus { get; set; }
    public long? ContactPersonId { get; set; }
    public DateTime? EsttablishedDate { get; set; }
    public long? RelateAccountId { get; set; }
    public string? IsConvert { get; set; }
    public decimal? Capital { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public long? ModifiedBy { get; set; }
    public DateTime? ModifiedTime { get; set; }
    public int? IsInActive { get; set; }
    public int? IsDelete { get; set; }
    public long? ImportTxId { get; set; }
    public int? IsMainCompany { get; set; }
    public long? BillDayTo { get; set; }
    public long? ChqDayTo { get; set; }
    public string? Institute { get; set; }
    public long? BankAccountId1 { get; set; }
    public long? BankAccountId2 { get; set; }
    public long? BankAccountId3 { get; set; }
    public string? BarCode { get; set; }

    [NotMapped] public Address? Address { get; set; }
    [NotMapped] public Address? ShippingAddress { get; set; }
    [NotMapped] public History? History { get; set; }
    [NotMapped] public List<Note> Notes { get; set; } = [];
    [NotMapped] public string? CreateByUserName { get; set; }
    [NotMapped] public string? ModifiedByUserName { get; set; }
}
