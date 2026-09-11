using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ProductBrandConfiguration : IEntityTypeConfiguration<ProductBrand>
{
    public void Configure(EntityTypeBuilder<ProductBrand> builder)
    {
        builder.ToTable("ProductBrand");
        builder.HasKey(x => x.ProductBrandId);

        builder.Property(x => x.ProductBrandId).HasColumnName("ProductBrandID");
        builder.Property(x => x.IdCode).HasColumnName("IDCode").HasMaxLength(50);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(50);
        builder.Property(x => x.NameEng).HasColumnName("NameEng").HasMaxLength(50);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
