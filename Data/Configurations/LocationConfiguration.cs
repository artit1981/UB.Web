using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class LocationConfiguration : IEntityTypeConfiguration<Location>
{
    public void Configure(EntityTypeBuilder<Location> builder)
    {
        builder.ToTable("Product_Location");
        builder.HasKey(x => x.LocationId);

        builder.Property(x => x.LocationId).HasColumnName("LocationID");
        builder.Property(x => x.IdCode).HasColumnName("IDCode").HasMaxLength(50);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(100);
        builder.Property(x => x.NameEng).HasColumnName("NameEng").HasMaxLength(100);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(255);
        builder.Property(x => x.EmpId).HasColumnName("EmpID");
        builder.Property(x => x.PrivilegeBy).HasColumnName("PrivilegeBy").HasMaxLength(100);
        builder.Property(x => x.EmpGroupId).HasColumnName("EmpGroupID");
        builder.Property(x => x.AddressId).HasColumnName("AddressID");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}