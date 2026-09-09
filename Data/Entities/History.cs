using System.ComponentModel.DataAnnotations.Schema;

namespace UB.Web.Data.Entities;

public sealed class History
{
    public long HistoryId { get; set; }
    public long? ImageId { get; set; }
    public string? IdentityCard { get; set; }
    public string? IdentityCardIssueAt { get; set; }
    public DateTime? IdentityCardDate { get; set; }
    public DateTime? IdentityCardExpire { get; set; }
    public string? Gender { get; set; }
    public DateTime? BirthDate { get; set; }
    public decimal? Height { get; set; }
    public decimal? Weight { get; set; }
    public string? BloodGroups { get; set; }
    public string? Race { get; set; }
    public string? Nationality { get; set; }
    public string? Religion { get; set; }
    public string? TaxId { get; set; }
    public string? MaritalStatus { get; set; }
    public string? MaritalName { get; set; }
    public string? MilitaryStatus { get; set; }
    public int? IsDelete { get; set; }

    // Used only by the web form while saving a new/replaced photo.
    [NotMapped]
    public byte[]? PendingImageData { get; set; }

    [NotMapped]
    public string? PendingImageName { get; set; }

    [NotMapped]
    public string? PendingImageType { get; set; }

    [NotMapped]
    public decimal? PendingImageSize { get; set; }

    [NotMapped]
    public bool RemoveImage { get; set; }
}
