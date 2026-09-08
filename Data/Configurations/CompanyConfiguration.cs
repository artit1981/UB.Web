using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("Company");
        builder.HasKey(x => x.CompanyId);

        builder.Property(x => x.CompanyId).HasColumnName("CompanyID").ValueGeneratedNever();
        builder.Property(x => x.CompanyName).HasColumnName("CompanyName").HasMaxLength(100);
        builder.Property(x => x.CompanyNameEng).HasColumnName("CompanyNameEng").HasMaxLength(100);
        builder.Property(x => x.Owner).HasColumnName("Owner").HasMaxLength(100);
        builder.Property(x => x.Branch).HasColumnName("Branch").HasMaxLength(50);
        builder.Property(x => x.TaxId).HasColumnName("TaxID").HasMaxLength(50);
        builder.Property(x => x.TaxType).HasColumnName("TaxType").HasMaxLength(50);
        builder.Property(x => x.TaxRate).HasColumnName("TaxRate").HasPrecision(18, 2);
        builder.Property(x => x.RegisterDate).HasColumnName("RegisterDate");
        builder.Property(x => x.Remark).HasColumnName("Remark").HasMaxLength(100);
        builder.Property(x => x.RegisterNo).HasColumnName("RegisterNo").HasMaxLength(50);
        builder.Property(x => x.RegisterAsset).HasColumnName("RegisterAsset").HasPrecision(18, 2);
        builder.Property(x => x.RegisterNum).HasColumnName("RegisterNum").HasPrecision(18, 0);
        builder.Property(x => x.RegisterCost).HasColumnName("RegisterCost").HasPrecision(18, 2);
        builder.Property(x => x.CommitteeNum).HasColumnName("CommitteeNum").HasPrecision(18, 0);
        builder.Property(x => x.CommitteeName).HasColumnName("CommitteeName").HasMaxLength(1000);

        builder.Property(x => x.AddressId).HasColumnName("AddressID");
        builder.Property(x => x.HistoryId).HasColumnName("HistoryID");

        builder.Property(x => x.CheckLimitReserve).HasColumnName("CheckLimitReserve");
        builder.Property(x => x.CheckLimitSellOrder).HasColumnName("CheckLimitSellOrder");
        builder.Property(x => x.IsApproveQua).HasColumnName("IsApproveQua");
        builder.Property(x => x.IsApproveReserve).HasColumnName("IsApproveReserve");
        builder.Property(x => x.IsApproveSellOrder).HasColumnName("IsApproveSellOrder");
        builder.Property(x => x.IsApproveOffer).HasColumnName("IsApproveOffer");
        builder.Property(x => x.IsApproveBuyOrder).HasColumnName("IsApproveBuyOrder");

        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");

        builder.Property(x => x.IsMainCompany).HasColumnName("IsMainCompany").IsRequired();

        builder.Property(x => x.BankAccount).HasColumnName("BankAccount").HasMaxLength(200);
        builder.Property(x => x.BankAccount2).HasColumnName("BankAccount2").HasMaxLength(200);

        builder.Property(x => x.IsApproveInvoice).HasColumnName("IsApproveInvoice");
        builder.Property(x => x.IsApproveShiping).HasColumnName("IsApproveShiping");
        builder.Property(x => x.IsApproveBorrow).HasColumnName("IsApproveBorrow");
        builder.Property(x => x.CheckLimitInvoice).HasColumnName("CheckLimitInvoice");
        builder.Property(x => x.CheckLimitShiping).HasColumnName("CheckLimitShiping");
        builder.Property(x => x.UnderLimit).HasColumnName("UnderLimit").HasPrecision(18, 2);
        builder.Property(x => x.ShippingNotAssign).HasColumnName("ShippingNotAssign");
        builder.Property(x => x.ShippingNotSuccess).HasColumnName("ShippingNotSuccess");

        builder.HasOne(x => x.Address)
            .WithMany(x => x.Companies)
            .HasForeignKey(x => x.AddressId)
            .HasPrincipalKey(x => x.AddressId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}