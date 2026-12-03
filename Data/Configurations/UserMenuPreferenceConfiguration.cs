using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class UserMenuPreferenceConfiguration : IEntityTypeConfiguration<UserMenuPreference>
{
    public void Configure(EntityTypeBuilder<UserMenuPreference> builder)
    {
        builder.ToTable("UserMenuPreference");
        builder.HasKey(x => new { x.UserId, x.MenuId, x.Kind });

        builder.Property(x => x.UserId).HasColumnName("UserID").ValueGeneratedNever();
        builder.Property(x => x.MenuId).HasColumnName("MenuID").ValueGeneratedNever();
        builder.Property(x => x.Kind).HasColumnName("Kind").HasMaxLength(1).IsRequired();
        builder.Property(x => x.UpdatedTime).HasColumnName("UpdatedTime");
    }
}
