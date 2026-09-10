namespace UB.Web.Models.Company;

public sealed class CompanySelectionItem
{
    public long CompanyId { get; set; }

    public string CompanyName { get; set; } = string.Empty;

    public string Branch { get; set; } = string.Empty;
}
