namespace UB.Web.Data.Entities;

/// <summary>Legacy table OrdersDetail: one document (invoice, delivery note, credit note...) listed on a Bill / Receipt.</summary>
public sealed class BillLine
{
    public long Id { get; set; }              // OrdersDetailID
    public long BillId { get; set; }
    public int TableId { get; set; }          // TableID of the listed document (int in the legacy table)
    public long OrderId { get; set; }
    public string? OrderCode { get; set; }
    public DateTime? OrderDate { get; set; }
    public string? CusName { get; set; }
    public string? EmpName { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal BillTotal { get; set; }
    public string? Remark { get; set; }
    public string? BillType { get; set; }
    public int IsDelete { get; set; }
}
