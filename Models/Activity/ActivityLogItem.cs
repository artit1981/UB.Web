namespace UB.Web.Models.Activity;

public sealed class ActivityLogItem
{
    public DateTime ActivityDate { get; set; }
    public string? Action { get; set; }
    public string? MenuDisplay { get; set; }
    public string? UserName { get; set; }
    public string? ComputerName { get; set; }
    public string? Remark { get; set; }
}

public sealed class ActivityUserOption
{
    public long UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
}

public sealed class ActivityMenuOption
{
    public long MenuId { get; set; }
    public string MenuDisplay { get; set; } = string.Empty;
}
