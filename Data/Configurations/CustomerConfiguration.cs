using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("Customer");
        builder.HasKey(x => x.CustomerId);
        builder.Property(x => x.CustomerId).HasColumnName("CustomerID").ValueGeneratedNever();
        builder.Property(x => x.CustomerType).HasColumnName("CustomerType");
        builder.Property(x => x.CustomerCode).HasColumnName("CustomerCode");
        builder.Property(x => x.Subject).HasColumnName("Subject");
        builder.Property(x => x.Title).HasColumnName("Title");
        builder.Property(x => x.Firstname).HasColumnName("Firstname");
        builder.Property(x => x.LastName).HasColumnName("LastName");
        builder.Property(x => x.CompanyName).HasColumnName("CompanyName");
        builder.Property(x => x.Position).HasColumnName("Position");
        builder.Property(x => x.Rating).HasColumnName("Rating");
        builder.Property(x => x.ContactRole).HasColumnName("ContactRole");
        builder.Property(x => x.SourceId).HasColumnName("SourceID");
        builder.Property(x => x.LeadId).HasColumnName("LeadID");
        builder.Property(x => x.Branch).HasColumnName("Branch");
        builder.Property(x => x.CompanyTypeId).HasColumnName("CompanyTypeID");
        builder.Property(x => x.CompanyRelateId).HasColumnName("CompanyRelateID");
        builder.Property(x => x.IndustryTypeId).HasColumnName("IndustryTypeID");
        builder.Property(x => x.BusinessTypeId).HasColumnName("BusinessTypeID");
        builder.Property(x => x.DecisionMakerId).HasColumnName("DecisionMakerID");
        builder.Property(x => x.NoOfEmployee).HasColumnName("NoOfEmployee");
        builder.Property(x => x.AnnualRevenue).HasColumnName("AnnualRevenue");
        builder.Property(x => x.EstimatedBudjet).HasColumnName("EstimatedBudjet");
        builder.Property(x => x.IsHoldButget).HasColumnName("IsHoldButget");
        builder.Property(x => x.CreditGroupId).HasColumnName("CreditGroupID");
        builder.Property(x => x.CreditAmount).HasColumnName("CreditAmount");
        builder.Property(x => x.BuyingTimeFrame).HasColumnName("BuyingTimeFrame");
        builder.Property(x => x.CreditRuleId).HasColumnName("CreditRuleID");
        builder.Property(x => x.CurrencyId).HasColumnName("CurrencyID");
        builder.Property(x => x.CriterionPriceId).HasColumnName("CriterionPriceID");
        builder.Property(x => x.VatTypeId).HasColumnName("VatTypeID");
        builder.Property(x => x.Remark).HasColumnName("Remark");
        builder.Property(x => x.HistoryId).HasColumnName("HistoryID");
        builder.Property(x => x.IsQuick).HasColumnName("IsQuick");
        builder.Property(x => x.TerritoryId).HasColumnName("TerritoryID");
        builder.Property(x => x.AddressId).HasColumnName("AddressID");
        builder.Property(x => x.AddressIdShip).HasColumnName("AddressIDShip");
        builder.Property(x => x.EmpId).HasColumnName("EmpID");
        builder.Property(x => x.BillDay).HasColumnName("BillDay");
        builder.Property(x => x.ChqDay).HasColumnName("ChqDay");
        builder.Property(x => x.CustomerZoneId).HasColumnName("CustomerZoneID");
        builder.Property(x => x.CustomerGroupId).HasColumnName("CustomerGroupID");
        builder.Property(x => x.IsCorporation).HasColumnName("IsCorporation");
        builder.Property(x => x.SendBy).HasColumnName("SendBy");
        builder.Property(x => x.LeadType).HasColumnName("LeadType");
        builder.Property(x => x.LeadStatus).HasColumnName("LeadStatus");
        builder.Property(x => x.DisqualifyStatus).HasColumnName("DisqualifyStatus");
        builder.Property(x => x.ContactPersonId).HasColumnName("ContactPersonID");
        builder.Property(x => x.EsttablishedDate).HasColumnName("EsttablishedDate");
        builder.Property(x => x.RelateAccountId).HasColumnName("RelateAccountID");
        builder.Property(x => x.IsConvert).HasColumnName("IsConvert");
        builder.Property(x => x.Capital).HasColumnName("Capital");
        builder.Property(x => x.CreateBy).HasColumnName("CreateBy");
        builder.Property(x => x.CreateTime).HasColumnName("CreateTime");
        builder.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        builder.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        builder.Property(x => x.IsInActive).HasColumnName("IsInActive");
        builder.Property(x => x.IsDelete).HasColumnName("IsDelete");
        builder.Property(x => x.ImportTxId).HasColumnName("ImportTXID");
        builder.Property(x => x.IsMainCompany).HasColumnName("IsMainCompany");
        builder.Property(x => x.BillDayTo).HasColumnName("BillDayTo");
        builder.Property(x => x.ChqDayTo).HasColumnName("ChqDayTo");
        builder.Property(x => x.Institute).HasColumnName("Institute");
        builder.Property(x => x.BankAccountId1).HasColumnName("BankAccountID1");
        builder.Property(x => x.BankAccountId2).HasColumnName("BankAccountID2");
        builder.Property(x => x.BankAccountId3).HasColumnName("BankAccountID3");
        builder.Property(x => x.BarCode).HasColumnName("BarCode");
    }
}
