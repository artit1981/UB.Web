using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class EmployeeConfiguration
    : IEntityTypeConfiguration<Employee>
{
    public void Configure(
        EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employee");

        builder.HasKey(x => x.EmpId);

        builder.Property(x => x.EmpId)
            .HasColumnName("EmpID");

        builder.Property(x => x.EmpCode)
            .HasColumnName("EmpCode");

        builder.Property(x => x.StartDate)
            .HasColumnName("StartDate");

        builder.Property(x => x.WorkingStatus)
            .HasColumnName("WorkingStatus");

        builder.Property(x => x.Title)
            .HasColumnName("Title");

        builder.Property(x => x.Firstname)
            .HasColumnName("Firstname");

        builder.Property(x => x.LastName)
            .HasColumnName("LastName");

        builder.Property(x => x.TitleEng)
            .HasColumnName("TitleEng");

        builder.Property(x => x.FirstnameEng)
            .HasColumnName("FirstnameEng");

        builder.Property(x => x.LastNameEng)
            .HasColumnName("LastNameEng");

        builder.Property(x => x.NickName)
            .HasColumnName("NickName");

        builder.Property(x => x.Remark)
            .HasColumnName("Remark");

        builder.Property(x => x.CreateBy)
            .HasColumnName("CreateBy");

        builder.Property(x => x.CreateTime)
            .HasColumnName("CreateTime");

        builder.Property(x => x.ModifiedBy)
            .HasColumnName("ModifiedBy");

        builder.Property(x => x.ModifiedTime)
            .HasColumnName("ModifiedTime");

        builder.Property(x => x.IsInActive)
            .HasColumnName("IsInActive");

        builder.Property(x => x.IsDelete)
            .HasColumnName("IsDelete");

        builder.Property(x => x.AddressId)
            .HasColumnName("AddressID");

        builder.Property(x => x.PositionId)
            .HasColumnName("PositionID");

        builder.Property(x => x.TerritoryId)
            .HasColumnName("TerritoryID");

        builder.Property(x => x.HistoryId)
            .HasColumnName("HistoryID");

        builder.Property(x => x.EmpGroupId)
            .HasColumnName("EmpGroupID");

        builder.Property(x => x.ViewLevel)
            .HasColumnName("ViewLevel");

        builder.Property(x => x.Commission)
            .HasColumnName("Commission");

        builder.Property(x => x.CommissionId)
            .HasColumnName("CommissionID");

        builder.Property(x => x.TargetPerMonth)
            .HasColumnName("TargetPerMonth");
    }
}