using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CreditRoleConfiguration : IEntityTypeConfiguration<CreditRole>
{
    public void Configure(EntityTypeBuilder<CreditRole> builder)
    {
        builder.ToTable("CreditRole");
        builder.HasKey(x => x.CreditRoleId);

        builder.Property(x => x.CreditRoleId).HasColumnName("CreditRoleID");
        builder.Property(x => x.CreditRoleCode).HasColumnName("CreditRoleCode").HasMaxLength(50);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(100);
        builder.Property(x => x.NameEng).HasColumnName("NameEng").HasMaxLength(100);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(200);
        builder.Property(x => x.CreditDay).HasColumnName("CreditDay");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
