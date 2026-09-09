using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class HistoryConfiguration : IEntityTypeConfiguration<History>
{
    public void Configure(EntityTypeBuilder<History> builder)
    {
        // Legacy table has no declared primary key in BS.sql.
        builder.HasNoKey();
        builder.ToTable("History");

        builder.Property(x => x.HistoryId).HasColumnName("HistoryID");
        builder.Property(x => x.ImageId).HasColumnName("ImageID");
        builder.Property(x => x.IdentityCard).HasColumnName("IdentityCard").HasMaxLength(50);
        builder.Property(x => x.IdentityCardIssueAt).HasColumnName("IdentityCardIssueAt").HasMaxLength(50);
        builder.Property(x => x.IdentityCardDate).HasColumnName("IdentityCardDate");
        builder.Property(x => x.IdentityCardExpire).HasColumnName("IdentityCardExpire");
        builder.Property(x => x.Gender).HasColumnName("Gender").HasMaxLength(50);
        builder.Property(x => x.BirthDate).HasColumnName("BirthDate");
        builder.Property(x => x.Height).HasColumnName("Height").HasPrecision(18, 2);
        builder.Property(x => x.Weight).HasColumnName("Weight").HasPrecision(18, 2);
        builder.Property(x => x.BloodGroups).HasColumnName("BloodGroups").HasMaxLength(10);
        builder.Property(x => x.Race).HasColumnName("Race").HasMaxLength(50);
        builder.Property(x => x.Nationality).HasColumnName("Nationality").HasMaxLength(50);
        builder.Property(x => x.Religion).HasColumnName("Religion").HasMaxLength(50);
        builder.Property(x => x.TaxId).HasColumnName("TaxID").HasMaxLength(50);
        builder.Property(x => x.MaritalStatus).HasColumnName("MaritalStatus").HasMaxLength(50);
        builder.Property(x => x.MaritalName).HasColumnName("MaritalName").HasMaxLength(50);
        builder.Property(x => x.MilitaryStatus).HasColumnName("MilitaryStatus").HasMaxLength(50);
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
