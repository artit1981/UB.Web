using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class PrivilegeConfiguration : IEntityTypeConfiguration<Privilege>
{
    public void Configure(EntityTypeBuilder<Privilege> builder)
    {
        builder.ToTable("Privilege");

        builder.HasKey(x => x.PrivilegeId);

        builder.Property(x => x.PrivilegeId)
            .HasColumnName("PrivilegeID");

        builder.Property(x => x.PrivilegeCode)
            .HasColumnName("PrivilegeCode");

        builder.Property(x => x.Remark)
            .HasColumnName("Remark");

        builder.Property(x => x.MenuId)
            .HasColumnName("MenuID");

        builder.Property(x => x.PrivilegeData)
            .HasColumnName("PrivilegeData");

        builder.Property(x => x.IsInActive)
            .HasColumnName("IsInActive");

        builder.Property(x => x.IsDelete)
            .HasColumnName("IsDelete");

        builder.Property(x => x.CreateBy)
            .HasColumnName("CreateBy");

        builder.Property(x => x.CreateTime)
            .HasColumnName("CreateTime");

        builder.Property(x => x.ModifiedBy)
            .HasColumnName("ModifiedBy");

        builder.Property(x => x.ModifiedTime)
            .HasColumnName("ModifiedTime");

        builder.HasOne(x => x.Menu)
            .WithMany(x => x.Privileges)
            .HasForeignKey(x => x.MenuId)
            .HasPrincipalKey(x => x.MenuId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}