namespace UB.Web.Models.Quotation;

/// <summary>Legacy table TaxOrder: one withholding-tax line of a document (income type, amount, rate, tax).</summary>
public sealed class TaxOrderLine
{
    public long Id { get; set; }              // TaxOrderID (0 = new)
    public long TaxTypeId { get; set; }       // master TaxType (12 = other, text in OtherTax)
    public decimal TaxTotal { get; set; }     // income amount
    public decimal TaxRate { get; set; }      // %
    public decimal TaxAmount { get; set; }    // withheld tax
    public string OtherTax { get; set; } = "";
    public const long OtherTypeId = 12;
}
