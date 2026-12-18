namespace UB.Web.Models.Quotation;

/// <summary>A reserve document waiting to be (fully) ordered (legacy frmFindReserve grid).</summary>
public sealed class MakePoReserve
{
    public long OrderId { get; set; }
    public string OrderCode { get; set; } = "";
    public DateTime? OrderDate { get; set; }
    public string CustomerName { get; set; } = "";
    public string EmpName { get; set; } = "";
    public decimal GrandTotal { get; set; }
    public string MakePoStatus { get; set; } = "";
    public bool Selected { get; set; }
}

/// <summary>A reserve line with quantity still to order.</summary>
public sealed class MakePoLine
{
    public long LineId { get; set; }          // reserve ProductListID
    public long ReserveId { get; set; }
    public string ReserveCode { get; set; } = "";
    public long ProductId { get; set; }
    public string ProductCode { get; set; } = "";
    public string ProductName { get; set; } = "";
    public string UnitName { get; set; } = "";
    public long Units { get; set; }
    public long Remaining { get; set; }
    public bool Selected { get; set; } = true;
}

/// <summary>Hands a prepared document from one page to the edit page of the next (same circuit).</summary>
public sealed class OrderDraftStore
{
    private readonly Dictionary<long, OrderHeaderBox> _drafts = new();
    private sealed record OrderHeaderBox(UB.Web.Data.Entities.OrderHeader Order);
    public void Set(long tableId, UB.Web.Data.Entities.OrderHeader order) => _drafts[tableId] = new OrderHeaderBox(order);
    public UB.Web.Data.Entities.OrderHeader? Take(long tableId)
    {
        if (!_drafts.Remove(tableId, out var b)) return null;
        return b.Order;
    }
}
