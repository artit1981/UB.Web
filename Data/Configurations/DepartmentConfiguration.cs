using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.ToTable("Department");
        builder.HasKey(x => x.DepartmentId);

        builder.Property(x => x.DepartmentId).HasColumnName("DepartmentID");
        builder.Property(x => x.ManagerId).HasColumnName("ManagerID");
        builder.Property(x => x.Code).HasColumnName("IDCode");
        builder.Property(x => x.NameThai).HasColumnName("NameThai");
        builder.Property(x => x.NameEng).HasColumnName("NameEng");
        builder.Property(x => x.Remark).HasColumnName("Remark");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
