namespace UB.Web.Data.Entities;

public sealed class Address
{
    public long AddressId { get; set; }
    public string? AddressName { get; set; }
    public string? AddressNo { get; set; }
    public string? GroupNo { get; set; }
    public string? Building { get; set; }
    public string? Lane { get; set; }
    public string? Street { get; set; }
    public string? District { get; set; }
    public string? Amphur { get; set; }
    public string? Province { get; set; }
    public string? PostalCode { get; set; }
    public string? Country { get; set; }
    public string? ContactName { get; set; }
    public string? MobilePhone { get; set; }
    public string? Phone1 { get; set; }
    public string? Phone2 { get; set; }
    public string? Phone3 { get; set; }
    public string? Fax { get; set; }
    public string? Email1 { get; set; }
    public string? Email2 { get; set; }
    public string? Email3 { get; set; }
    public string? Website { get; set; }
    public long? ImageId { get; set; }
    public string? Remark { get; set; }
    public int? IsDelete { get; set; }

    public ICollection<Company> Companies { get; set; } = [];
}