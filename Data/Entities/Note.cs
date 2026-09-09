namespace UB.Web.Data.Entities;

public sealed class Note
{
    public long NoteId { get; set; }
    public long RefId { get; set; }
    public string? RefTable { get; set; }
    public string? Description { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }
    public int? Seq { get; set; }

    public string? CreateByName { get; set; }
}
