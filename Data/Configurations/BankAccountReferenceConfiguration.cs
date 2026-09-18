using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class BankAccountReferenceConfiguration : IEntityTypeConfiguration<BankAccountReference>
{
    public void Configure(EntityTypeBuilder<BankAccountReference> builder)
    {
        builder.ToTable("BankAccount");
        builder.HasNoKey();
        builder.Property(x => x.BankId).HasColumnName("BankID");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
