namespace UB.Web.Data.Entities;

/// <summary>
/// Per-user menu shortcut. Kind "F" = favourite, "R" = recently used.
/// UpdatedTime is when it was favourited (F) or last opened (R).
/// </summary>
public sealed class UserMenuPreference
{
    public const string Favorite = "F";
    public const string Recent = "R";

    public long UserId { get; set; }
    public long MenuId { get; set; }
    public string Kind { get; set; } = Recent;
    public DateTime UpdatedTime { get; set; }
}
