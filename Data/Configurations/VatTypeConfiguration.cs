using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class VatTypeConfiguration : IEntityTypeConfiguration<VatType>
{
    public void Configure(EntityTypeBuilder<VatType> builder)
    {
        builder.ToTable("VatType");
        builder.HasKey(x => x.VatTypeId);
        builder.Property(x => x.VatTypeId).HasColumnName("VatTypeID");
        builder.Property(x => x.Type).HasColumnName("VatType").HasMaxLength(1);
        builder.Property(x => x.VatRate).HasColumnName("VatRate");
        builder.Property(x => x.VatTypeCode).HasColumnName("VatTypeCode").HasMaxLength(20);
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
