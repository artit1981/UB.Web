using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class BillLineConfiguration : IEntityTypeConfiguration<BillLine>
{
    public void Configure(EntityTypeBuilder<BillLine> b)
    {
        b.ToTable("OrdersDetail");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("OrdersDetailID").ValueGeneratedNever();
        b.Property(x => x.BillId).HasColumnName("BillID");
        b.Property(x => x.TableId).HasColumnName("TableID");
        b.Property(x => x.OrderId).HasColumnName("OrderID");
        b.Property(x => x.OrderCode).HasColumnName("OrderCode");
        b.Property(x => x.OrderDate).HasColumnName("OrderDate").HasColumnType("date");
        b.Property(x => x.CusName).HasColumnName("CusName");
        b.Property(x => x.EmpName).HasColumnName("EmpName");
        b.Property(x => x.GrandTotal).HasColumnName("GrandTotal").HasColumnType("decimal(18,2)");
        b.Property(x => x.BillTotal).HasColumnName("BillTotal").HasColumnType("decimal(18,2)");
        b.Property(x => x.Remark).HasColumnName("Remark");
        b.Property(x => x.BillType).HasColumnName("BillType");
        b.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
