using UB.Web.Data.Entities;

namespace UB.Web.Models.Quotation;

public sealed class QuotationPrintLine
{
    public int No { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "";
    public long Units { get; set; }
    public decimal Price { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public string Remark { get; set; } = "";
}

public sealed class QuotationPrintModel
{
    public OrderHeader Order { get; set; } = new();
    public string CompanyName { get; set; } = "";
    public string CompanyAddress { get; set; } = "";
    public string CompanyContact { get; set; } = "";
    public string CompanyTaxId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerCode { get; set; } = "";
    public string CustomerAddress { get; set; } = "";
    public string CustomerContact { get; set; } = "";
    public string CustomerTaxId { get; set; } = "";
    public string SaleName { get; set; } = "";
    public string CreditRuleName { get; set; } = "";
    public string VatTypeName { get; set; } = "";
    public string CurrencyName { get; set; } = "";
    public string QuotationRemark { get; set; } = "";
    public decimal AfterDiscount { get; set; }
    public List<QuotationPrintLine> Lines { get; set; } = new();
}
