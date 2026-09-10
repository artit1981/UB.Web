namespace UB.Web.Models.Company;

public sealed class CurrentCompany
{
    public long CompanyId { get; init; }

    public string CompanyName { get; init; } = string.Empty;

    public string CompanyNameEng { get; init; } = string.Empty;

    public string Owner { get; init; } = string.Empty;

    public string Branch { get; init; } = string.Empty;

    public string TaxId { get; init; } = string.Empty;

    public string TaxType { get; init; } = string.Empty;

    public decimal? TaxRate { get; init; }

    public long? AddressId { get; init; }

    public string AddressName { get; init; } = string.Empty;

    public string AddressNo { get; init; } = string.Empty;

    public string GroupNo { get; init; } = string.Empty;

    public string Building { get; init; } = string.Empty;

    public string Lane { get; init; } = string.Empty;

    public string Street { get; init; } = string.Empty;

    public string District { get; init; } = string.Empty;

    public string Amphur { get; init; } = string.Empty;

    public string Province { get; init; } = string.Empty;

    public string PostalCode { get; init; } = string.Empty;

    public string Country { get; init; } = string.Empty;

    public string ContactName { get; init; } = string.Empty;

    public string MobilePhone { get; init; } = string.Empty;

    public string Phone1 { get; init; } = string.Empty;

    public string Phone2 { get; init; } = string.Empty;

    public string Phone3 { get; init; } = string.Empty;

    public string Fax { get; init; } = string.Empty;

    public string Email1 { get; init; } = string.Empty;

    public string Email2 { get; init; } = string.Empty;

    public string Email3 { get; init; } = string.Empty;

    public string Website { get; init; } = string.Empty;

    public string BankAccount { get; init; } = string.Empty;

    public string BankAccount2 { get; init; } = string.Empty;

    public decimal? UnderLimit { get; init; }

    public int IsMainCompany { get; init; }
}
