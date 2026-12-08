using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class ChequeLineConfiguration : IEntityTypeConfiguration<ChequeLine>
{
    public void Configure(EntityTypeBuilder<ChequeLine> b)
    {
        b.ToTable("Cheque");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).HasColumnName("ChequeID").ValueGeneratedNever();
        b.Property(x => x.RefOrderId).HasColumnName("RefOrderID");
        b.Property(x => x.BankDocType).HasColumnName("BankDocType");
        b.Property(x => x.ChequeNo).HasColumnName("ChequeNo");
        b.Property(x => x.ChequeDate).HasColumnName("ChequeDate").HasColumnType("date");
        b.Property(x => x.ChequeBalance).HasColumnName("ChequeBalance").HasColumnType("decimal(18,2)");
        b.Property(x => x.ChequePay).HasColumnName("ChequePay").HasColumnType("decimal(18,2)");
        b.Property(x => x.CashType).HasColumnName("CashType");
        b.Property(x => x.ChequeDateReceive).HasColumnName("ChequeDateReceive").HasColumnType("date");
        b.Property(x => x.ChequeDateDue).HasColumnName("ChequeDateDue").HasColumnType("date");
        b.Property(x => x.ChequeOwnerTh).HasColumnName("ChequeOwnerTH");
        b.Property(x => x.ChequeOwnerEn).HasColumnName("ChequeOwnerEN");
        b.Property(x => x.BankId).HasColumnName("BankID");
        b.Property(x => x.BankBranch).HasColumnName("BankBranch");
        b.Property(x => x.ChequeType).HasColumnName("ChequeType");
        b.Property(x => x.ChequeStep).HasColumnName("ChequeStep");
        b.Property(x => x.ChequeStatus).HasColumnName("ChequeStatus");
        b.Property(x => x.ChequeDatePass).HasColumnName("ChequeDatePass").HasColumnType("date");
        b.Property(x => x.ChequeDateStop).HasColumnName("ChequeDateStop").HasColumnType("date");
        b.Property(x => x.BankAccountId).HasColumnName("BankAccountID");
        b.Property(x => x.Remark).HasColumnName("Remark");
        b.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}
