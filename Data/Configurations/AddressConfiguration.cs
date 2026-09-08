using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.ToTable("Address");
        builder.HasKey(x => x.AddressId);

        builder.Property(x => x.AddressId).HasColumnName("AddressID").ValueGeneratedNever();
        builder.Property(x => x.AddressName).HasColumnName("AddressName").HasMaxLength(500);
        builder.Property(x => x.AddressNo).HasColumnName("AddressNo").HasMaxLength(50);
        builder.Property(x => x.GroupNo).HasColumnName("GroupNo").HasMaxLength(50);
        builder.Property(x => x.Building).HasColumnName("Building").HasMaxLength(50);
        builder.Property(x => x.Lane).HasColumnName("Lane").HasMaxLength(50);
        builder.Property(x => x.Street).HasColumnName("Street").HasMaxLength(50);
        builder.Property(x => x.District).HasColumnName("District").HasMaxLength(50);
        builder.Property(x => x.Amphur).HasColumnName("Amphur").HasMaxLength(50);
        builder.Property(x => x.Province).HasColumnName("Province").HasMaxLength(50);
        builder.Property(x => x.PostalCode).HasColumnName("PostalCode").HasMaxLength(50);
        builder.Property(x => x.Country).HasColumnName("Country").HasMaxLength(50);
        builder.Property(x => x.ContactName).HasColumnName("ContactName").HasMaxLength(50);
        builder.Property(x => x.MobilePhone).HasColumnName("MobilePhone").HasMaxLength(50);
        builder.Property(x => x.Phone1).HasColumnName("Phone1").HasMaxLength(50);
        builder.Property(x => x.Phone2).HasColumnName("Phone2").HasMaxLength(50);
        builder.Property(x => x.Phone3).HasColumnName("Phone3").HasMaxLength(50);
        builder.Property(x => x.Fax).HasColumnName("Fax").HasMaxLength(50);
        builder.Property(x => x.Email1).HasColumnName("Email1").HasMaxLength(50);
        builder.Property(x => x.Email2).HasColumnName("Email2").HasMaxLength(50);
        builder.Property(x => x.Email3).HasColumnName("Email3").HasMaxLength(50);
        builder.Property(x => x.Website).HasColumnName("Website").HasMaxLength(50);
        builder.Property(x => x.ImageId).HasColumnName("ImageID");
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}