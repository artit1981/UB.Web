namespace UB.Web.Data.Entities;

public sealed class Activity
{
    public DateTime ActivityDate { get; set; }
    public long MenuId { get; set; }
    public long UserId { get; set; }
    public string? Action { get; set; }
    public string? ComputerName { get; set; }
    public string? Remark { get; set; }
}
