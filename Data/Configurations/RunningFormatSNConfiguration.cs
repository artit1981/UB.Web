using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class RunningFormatSNConfiguration : IEntityTypeConfiguration<RunningFormatSN>
{
    public void Configure(EntityTypeBuilder<RunningFormatSN> builder)
    {
        builder.ToTable("RunningFormatSN");
        builder.HasNoKey();
        builder.Property(x => x.FormatFront).HasColumnName("FormatFront").HasMaxLength(50);
        builder.Property(x => x.FormatDate).HasColumnName("FormatDate").HasMaxLength(50);
        builder.Property(x => x.FormatMidle).HasColumnName("FormatMidle").HasMaxLength(10);
        builder.Property(x => x.RunningCount).HasColumnName("RunningCount");
        builder.Property(x => x.FormatYear).HasColumnName("FormatYear").HasMaxLength(10);
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Ignore(x => x.LastNo);
        builder.Ignore(x => x.CreateByUserName);
        builder.Ignore(x => x.ModifiedByUserName);
    }
}
