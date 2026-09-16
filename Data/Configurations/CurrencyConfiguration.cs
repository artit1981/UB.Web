using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CurrencyConfiguration : IEntityTypeConfiguration<Currency>
{
    public void Configure(EntityTypeBuilder<Currency> builder)
    {
        builder.ToTable("Currency");
        builder.HasKey(x => x.CurrencyId);

        builder.Property(x => x.CurrencyId).HasColumnName("CurrencyID");
        builder.Property(x => x.CurrencyCode).HasColumnName("CurrencyCode").HasMaxLength(20);
        builder.Property(x => x.NameThai).HasColumnName("NameThai").HasMaxLength(50);
        builder.Property(x => x.NameEng).HasColumnName("NameEng").HasMaxLength(50);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.ExchangeRate).HasColumnName("ExchangeRate");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
