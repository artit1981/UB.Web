using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ProvinceConfiguration : IEntityTypeConfiguration<Province>
{
    public void Configure(EntityTypeBuilder<Province> builder)
    {
        builder.ToTable("Province");
        // The legacy SQL schema does not declare a primary key for Province.
        // It is therefore mapped as keyless and treated as read-only lookup data.
        builder.HasNoKey();

        builder.Property(x => x.ProvinceId).HasColumnName("ProvinceID");
        builder.Property(x => x.ProvinceCode).HasColumnName("ProvinceCode").HasMaxLength(2);
        builder.Property(x => x.ProvinceName).HasColumnName("ProvinceName").HasMaxLength(100);
        builder.Property(x => x.GeoId).HasColumnName("GeoID");
        builder.Property(x => x.ProvinceNameEng).HasColumnName("ProvinceNameEng").HasMaxLength(100);
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
    }
}