using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CreditGroupConfiguration : IEntityTypeConfiguration<CreditGroup>
{
    public void Configure(EntityTypeBuilder<CreditGroup> builder)
    {
        builder.ToTable("CreditGroup");
        builder.HasKey(x => x.CreditGroupId);

        builder.Property(x => x.CreditGroupId).HasColumnName("CreditGroupID");
        builder.Property(x => x.CreditGroupCode).HasColumnName("CreditGroupCode").HasMaxLength(50);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(100);
        builder.Property(x => x.NameEng).HasColumnName("NameEng").HasMaxLength(100);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(200);
        builder.Property(x => x.CreditAmount).HasColumnName("CreditAmount").HasColumnType("decimal(18,2)");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
