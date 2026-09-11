using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class TerritoryConfiguration : IEntityTypeConfiguration<Territory>
{
    public void Configure(EntityTypeBuilder<Territory> builder)
    {
        builder.ToTable("Territory");
        builder.HasKey(x => x.TerritoryId);
        builder.Property(x => x.TerritoryId).HasColumnName("TerritoryID");
        builder.Property(x => x.ManagerId).HasColumnName("ManagerID");
        builder.Property(x => x.CommissionId).HasColumnName("CommissionID");
        builder.Property(x => x.Code).HasColumnName("TerritoryCode");
        builder.Property(x => x.NameThai).HasColumnName("NameThai");
        builder.Property(x => x.NameEng).HasColumnName("NameEng");
        builder.Property(x => x.Remark).HasColumnName("Remark");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy").HasConversion<int?>();
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
