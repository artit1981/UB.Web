using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class RunningFormatConfiguration : IEntityTypeConfiguration<RunningFormat>
{
    public void Configure(EntityTypeBuilder<RunningFormat> builder)
    {
        builder.ToTable("RunningFormat");
        builder.HasKey(x => x.MenuId);

        builder.Property(x => x.MenuId).HasColumnName("MenuID");
        builder.Property(x => x.System).HasColumnName("System").HasMaxLength(50);
        builder.Property(x => x.Module).HasColumnName("Module").HasMaxLength(50);
        builder.Property(x => x.MenuDisplay).HasColumnName("MenuDisplay").HasMaxLength(100);
        builder.Property(x => x.FormatFront).HasColumnName("FormatFront").HasMaxLength(50);
        builder.Property(x => x.FormatDate).HasColumnName("FormatDate").HasMaxLength(50);
        builder.Property(x => x.FormatMidle).HasColumnName("FormatMidle").HasMaxLength(10);
        builder.Property(x => x.RunningCount).HasColumnName("RunningCount");
        builder.Property(x => x.FormatYear).HasColumnName("FormatYear").HasMaxLength(10);
        builder.Property(x => x.LocationDTLID).HasColumnName("LocationDTLID");
        builder.Property(x => x.IsReset).HasColumnName("IsReset");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
