using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class BankAccountConfiguration : IEntityTypeConfiguration<BankAccount>
{
    public void Configure(EntityTypeBuilder<BankAccount> builder)
    {
        builder.ToTable("BankAccount");
        builder.HasKey(x => x.BankAccountId);

        builder.Property(x => x.BankAccountId).HasColumnName("BankAccountID");
        builder.Property(x => x.BankId).HasColumnName("BankID");
        builder.Property(x => x.CustomerId).HasColumnName("CustomerID");
        builder.Property(x => x.BankAccountCode).HasColumnName("BankAccountCode").HasMaxLength(20);
        builder.Property(x => x.BankAccountNo).HasColumnName("BankAccountNo").HasMaxLength(50);
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
    }
}
