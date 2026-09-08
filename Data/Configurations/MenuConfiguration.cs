using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class MenuConfiguration : IEntityTypeConfiguration<Menu>
{
    public void Configure(EntityTypeBuilder<Menu> builder)
    {
        builder.ToTable("Menu");

        builder.HasKey(x => x.MenuId);

        builder.Property(x => x.MenuId)
            .HasColumnName("MenuID");

        builder.Property(x => x.ShowMode)
            .HasColumnName("ShowMode");

        builder.Property(x => x.System)
            .HasColumnName("System");

        builder.Property(x => x.Module)
            .HasColumnName("Module");

        builder.Property(x => x.MenuName)
            .HasColumnName("MenuName");

        builder.Property(x => x.MenuDisplay)
            .HasColumnName("MenuDisplay");

        builder.Property(x => x.TableName)
            .HasColumnName("TableName");

        builder.Property(x => x.IsVisible)
            .HasColumnName("IsVisible");

        builder.Property(x => x.IsEnable)
            .HasColumnName("IsEnable");

        builder.Property(x => x.IsAdd)
            .HasColumnName("IsAdd");

        builder.Property(x => x.IsEdit)
            .HasColumnName("IsEdit");

        builder.Property(x => x.IsDelete)
            .HasColumnName("IsDelete");

        builder.Property(x => x.IsPrint)
            .HasColumnName("IsPrint");

        builder.Property(x => x.IsImport)
            .HasColumnName("IsImport");

        builder.Property(x => x.IsCreateQuick)
            .HasColumnName("IsCreateQuick");

        builder.Property(x => x.IsCopy)
            .HasColumnName("IsCopy");

        builder.Property(x => x.IsAssign)
            .HasColumnName("IsAssign");

        builder.Property(x => x.IsConvert)
            .HasColumnName("IsConvert");
    }
}