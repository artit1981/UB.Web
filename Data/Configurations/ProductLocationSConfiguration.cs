using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ProductLocationSConfiguration : IEntityTypeConfiguration<ProductLocationS>
{
    public void Configure(EntityTypeBuilder<ProductLocationS> builder)
    {
        builder.ToTable("Product_LocationS");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).HasColumnName("ID");
        builder.Property(x => x.Seq).HasColumnName("SEQ");
        builder.Property(x => x.RefId).HasColumnName("RefID");
        builder.Property(x => x.LocationId).HasColumnName("LocationID");
        builder.Property(x => x.LocationDetailId).HasColumnName("LocationDTLID");
        builder.Property(x => x.KeepMin).HasColumnName("KeepMin");
        builder.Property(x => x.KeepMax).HasColumnName("KeepMax");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.IsInactive).HasColumnName("IsInActive");
        builder.Property(x => x.IsMain).HasColumnName("IsMain").HasMaxLength(10);
    }
}
