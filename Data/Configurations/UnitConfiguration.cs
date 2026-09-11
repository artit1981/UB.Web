using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    public void Configure(EntityTypeBuilder<Unit> builder)
    {
        builder.ToTable("Product_Unit");
        builder.HasKey(x => x.UnitId);

        builder.Property(x => x.UnitId).HasColumnName("UnitID");
        builder.Property(x => x.UnitCode).HasColumnName("UnitCode").HasMaxLength(50);
        builder.Property(x => x.CodeThai).HasColumnName("CodeThai").HasMaxLength(50);
        builder.Property(x => x.CodeEng).HasColumnName("CodeEng").HasMaxLength(50);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
