using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> builder)
    {
        builder.ToTable("Activity");
        builder.HasNoKey();
        builder.Property(x => x.ActivityDate).HasColumnName("ActivityDate");
        builder.Property(x => x.MenuId).HasColumnName("MenuID");
        builder.Property(x => x.UserId).HasColumnName("UserID");
        builder.Property(x => x.Action).HasColumnName("Action");
        builder.Property(x => x.ComputerName).HasColumnName("ComputerName");
        builder.Property(x => x.Remark).HasColumnName("Remark");
    }
}
