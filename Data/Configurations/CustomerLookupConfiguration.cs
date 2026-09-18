using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CustomerLookupConfiguration : IEntityTypeConfiguration<CustomerLookup>
{
    public void Configure(EntityTypeBuilder<CustomerLookup> builder)
    {
        builder.ToTable("Customer");
        builder.HasKey(x => x.CustomerId);

        builder.Property(x => x.CustomerId).HasColumnName("CustomerID");
        builder.Property(x => x.CompanyName).HasColumnName("CompanyName");
        builder.Property(x => x.Title).HasColumnName("Title");
        builder.Property(x => x.Firstname).HasColumnName("Firstname");
        builder.Property(x => x.LastName).HasColumnName("LastName");
    }
}
