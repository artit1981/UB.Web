using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Models.Employee;
namespace UB.Web.Data.Configurations;
public sealed class EmployeeLookupOptionConfiguration : IEntityTypeConfiguration<EmployeeLookupOption>
{ public void Configure(EntityTypeBuilder<EmployeeLookupOption> builder) { builder.HasNoKey(); builder.Property(x=>x.Id).HasColumnName("Id"); builder.Property(x=>x.Code).HasColumnName("Code"); builder.Property(x=>x.Name).HasColumnName("Name"); } }
