using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class AdminUserConfiguration : IEntityTypeConfiguration<AdminUser>
{
    public void Configure(EntityTypeBuilder<AdminUser> builder)
    {
        builder.ToTable("Admin_User");

        builder.HasKey(x => x.UserId);

        builder.Property(x => x.UserId)
            .HasColumnName("UserID");

        builder.Property(x => x.UserName)
            .HasColumnName("UserName");

        builder.Property(x => x.Password)
            .HasColumnName("Password");

        builder.Property(x => x.EmpId)
            .HasColumnName("EmpID");

        builder.Property(x => x.PrivilegeId)
            .HasColumnName("PrivilegeID");

        builder.Property(x => x.Remark)
            .HasColumnName("Remark");

        builder.Property(x => x.CreateBy)
            .HasColumnName("CreateBy");

        builder.Property(x => x.CreateTime)
            .HasColumnName("CreateTime");

        builder.Property(x => x.IsInActive)
            .HasColumnName("IsInActive");

        builder.Property(x => x.IsDelete)
            .HasColumnName("IsDelete");

        builder.HasOne(x => x.Employee)
            .WithMany(x => x.Users)
            .HasForeignKey(x => x.EmpId)
            .HasPrincipalKey(x => x.EmpId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.Privilege)
            .WithMany()
            .HasForeignKey(x => x.PrivilegeId)
            .HasPrincipalKey(x => x.PrivilegeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}