namespace UB.Web.Data.Entities;

public sealed class CustomerLookup
{
    public long CustomerId { get; set; }
    public string? CompanyName { get; set; }
    public string? Title { get; set; }
    public string? Firstname { get; set; }
    public string? LastName { get; set; }
}
