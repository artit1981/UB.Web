using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class LocationDetailConfiguration : IEntityTypeConfiguration<LocationDetail>
{
    public void Configure(EntityTypeBuilder<LocationDetail> builder)
    {
        builder.ToTable("Product_LocationDTL");
        builder.HasKey(x => x.LocationDetailId);

        builder.Property(x => x.LocationDetailId).HasColumnName("LocationDTLID");
        builder.Property(x => x.RefId).HasColumnName("RefID");
        builder.Property(x => x.IdCode).HasColumnName("IDCode").HasMaxLength(50);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(100);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(255);
    }
}