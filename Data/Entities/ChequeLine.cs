namespace UB.Web.Data.Entities;

/// <summary>Legacy table Cheque: a payment line (cash / transfer / cheque / card) of a receipt.</summary>
public sealed class ChequeLine
{
    public long Id { get; set; }                 // ChequeID
    public long RefOrderId { get; set; }
    public string? BankDocType { get; set; }     // legacy display name of the doc type
    public string? ChequeNo { get; set; }
    public DateTime? ChequeDate { get; set; }
    public decimal ChequeBalance { get; set; }
    public decimal ChequePay { get; set; }
    public string? CashType { get; set; }        // D / W
    public DateTime? ChequeDateReceive { get; set; }
    public DateTime? ChequeDateDue { get; set; }
    public string? ChequeOwnerTh { get; set; }
    public string? ChequeOwnerEn { get; set; }
    public long BankId { get; set; }
    public string? BankBranch { get; set; }
    public long ChequeType { get; set; } = 1;
    public string? ChequeStep { get; set; }
    public string? ChequeStatus { get; set; }
    public DateTime? ChequeDatePass { get; set; }
    public DateTime? ChequeDateStop { get; set; }
    public long BankAccountId { get; set; }
    public string? Remark { get; set; }
    public int IsDelete { get; set; }
}
