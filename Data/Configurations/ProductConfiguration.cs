using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.ToTable("Product");
        builder.HasKey(x => x.ProductId);

        builder.Property(x => x.ProductId).HasColumnName("ProductID");
        builder.Property(x => x.ProductCode).HasColumnName("ProductCode").HasMaxLength(50).IsRequired();
        builder.Property(x => x.ProductName).HasColumnName("ProductName").HasMaxLength(500);
        builder.Property(x => x.ProductNameEng).HasColumnName("ProductNameEng").HasMaxLength(500);
        builder.Property(x => x.CostType).HasColumnName("CostType");
        builder.Property(x => x.TaxType).HasColumnName("TaxType");
        builder.Property(x => x.PriceStandard).HasColumnName("PriceStandard").HasPrecision(18, 2);
        builder.Property(x => x.Price1).HasColumnName("Price1").HasPrecision(18, 2);
        builder.Property(x => x.Price2).HasColumnName("Price2").HasPrecision(18, 2);
        builder.Property(x => x.Price3).HasColumnName("Price3").HasPrecision(18, 2);
        builder.Property(x => x.Price4).HasColumnName("Price4").HasPrecision(18, 2);
        builder.Property(x => x.Price5).HasColumnName("Price5").HasPrecision(18, 2);
        builder.Property(x => x.Price6).HasColumnName("Price6").HasPrecision(18, 2);
        builder.Property(x => x.IsProductSet).HasColumnName("IsProductSet");
        builder.Property(x => x.IsSN).HasColumnName("IsSN");
        builder.Property(x => x.UnitMainId).HasColumnName("UnitMainID");
        builder.Property(x => x.UnitSecondId).HasColumnName("UnitSecondID");
        builder.Property(x => x.ProductBrandId).HasColumnName("ProductBrandID");
        builder.Property(x => x.ProductGroupId).HasColumnName("ProductGroupID");
        builder.Property(x => x.ProductTypeId).HasColumnName("ProductTypeID");
        builder.Property(x => x.ProductGuaranteeId).HasColumnName("ProductGuaranteeID");
        builder.Property(x => x.UnitMainIdBuy).HasColumnName("UnitMainIDBuy");
        builder.Property(x => x.Weight).HasColumnName("Weight").HasMaxLength(50);
        builder.Property(x => x.Size).HasColumnName("Size").HasMaxLength(50);
        builder.Property(x => x.Generation).HasColumnName("Generation").HasMaxLength(50);
        builder.Property(x => x.Color).HasColumnName("Color").HasMaxLength(50);
        builder.Property(x => x.Sku1).HasColumnName("sku1").HasMaxLength(100);
        builder.Property(x => x.Sku2).HasColumnName("sku2").HasMaxLength(100);
        builder.Property(x => x.Sku3).HasColumnName("sku3").HasMaxLength(100);
        builder.Property(x => x.Sku4).HasColumnName("sku4").HasMaxLength(100);
        builder.Property(x => x.Sku5).HasColumnName("sku5").HasMaxLength(100);
        builder.Property(x => x.BarCode).HasColumnName("BarCode").HasMaxLength(100);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(500);
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}