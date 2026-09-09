namespace UB.Web.Data.Entities;

public sealed class FileAttachment
{
    public long FileId { get; set; }
    public long RefId { get; set; }
    public string? RefTable { get; set; }
    public string? FileName { get; set; }
    public string? FileType { get; set; }
    public decimal? FileSize { get; set; }
    public string? FilePath { get; set; }
    public byte[]? FileData { get; set; }
    public long? CreateBy { get; set; }
    public DateTime? CreateTime { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string? CreateByUserName { get; set; }
}