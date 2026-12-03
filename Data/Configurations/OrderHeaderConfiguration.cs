using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UB.Web.Data.Entities;

namespace UB.Web.Data.Configurations;

public sealed class OrderHeaderConfiguration : IEntityTypeConfiguration<OrderHeader>
{
    public void Configure(EntityTypeBuilder<OrderHeader> b)
    {
        b.ToTable("Orders");
        b.HasKey(x => x.OrderId);
        b.Property(x => x.OrderId).HasColumnName("OrderID").ValueGeneratedNever();
        b.Property(x => x.TableId).HasColumnName("TableID");
        b.Property(x => x.OrderCode).HasColumnName("OrderCode");
        b.Property(x => x.PO).HasColumnName("PO");
        b.Property(x => x.OrderDate).HasColumnName("OrderDate");
        b.Property(x => x.ShipingDate).HasColumnName("ShipingDate");
        b.Property(x => x.ExpireDate).HasColumnName("ExpireDate");
        b.Property(x => x.QuotationDays).HasColumnName("QuotationDays");
        b.Property(x => x.CustomerId).HasColumnName("CustomerID");
        b.Property(x => x.EmpId).HasColumnName("EmpID");
        b.Property(x => x.SaleOwnerId).HasColumnName("SaleOwnerID");
        b.Property(x => x.CreditRuleId).HasColumnName("CreditRuleID");
        b.Property(x => x.VatTypeId).HasColumnName("VatTypeID");
        b.Property(x => x.CurrencyId).HasColumnName("CurrencyID");
        b.Property(x => x.ExchangeRate).HasColumnName("ExchangeRate").HasColumnType("decimal(18,4)");
        b.Property(x => x.ShipingById).HasColumnName("ShipingByID");
        b.Property(x => x.ShipingMethodeId).HasColumnName("ShipingMethodeID");
        b.Property(x => x.BillMedthodId).HasColumnName("BillMedthodID");
        b.Property(x => x.ShipingRuleId).HasColumnName("ShipingRuleID");
        b.Property(x => x.PayType).HasColumnName("PayType");
        b.Property(x => x.OrderStatus).HasColumnName("OrderStatus");
        b.Property(x => x.OrderStatus2).HasColumnName("OrderStatus2");
        b.Property(x => x.IsCancel).HasColumnName("IsCancel");
        b.Property(x => x.CancelRemark).HasColumnName("CancelRemark");
        b.Property(x => x.IsNotPass).HasColumnName("IsNotPass");
        foreach (var p in new[] { nameof(OrderHeader.Total), nameof(OrderHeader.DiscountPercen), nameof(OrderHeader.DiscountAmount),
                     nameof(OrderHeader.VatPercen), nameof(OrderHeader.VatAmount), nameof(OrderHeader.GrandTotal),
                     nameof(OrderHeader.PledgeTotal), nameof(OrderHeader.PayTotal), nameof(OrderHeader.TaxTotal) })
            b.Property(p).HasColumnName(p).HasColumnType("decimal(18,2)");
        b.Property(x => x.IsEditVat).HasColumnName("IsEditVat");
        b.Property(x => x.Remark).HasColumnName("Remark");
        b.Property(x => x.SendBy).HasColumnName("SendBy");
        b.Property(x => x.QuotationRemarkId).HasColumnName("QuotationRemarkID");
        b.Property(x => x.CampaignId).HasColumnName("CampaignID");
        b.Property(x => x.IsMass).HasColumnName("IsMass");
        b.Property(x => x.RefBillId).HasColumnName("RefBillID");
        b.Property(x => x.AgencyId).HasColumnName("AgencyID");
        b.Property(x => x.TaxCanYes).HasColumnName("TaxCanYes");
        b.Property(x => x.TaxCondition).HasColumnName("TaxCondition");
        b.Property(x => x.TaxMonthYear).HasColumnName("TaxMonthYear");
        b.Property(x => x.TaxNumber).HasColumnName("TaxNumber");
        b.Property(x => x.TaxRemark).HasColumnName("TaxRemark");
        b.Property(x => x.TaxSection).HasColumnName("TaxSection");
        b.Property(x => x.TaxType).HasColumnName("TaxType");
        b.Property(x => x.InvoiceSuplierId).HasColumnName("InvoiceSuplierID");
        b.Property(x => x.Institute).HasColumnName("Institute");
        b.Property(x => x.StockType).HasColumnName("StockType");
        b.Property(x => x.IsSumStock).HasColumnName("IsSumStock");
        b.Property(x => x.IsMakePO).HasColumnName("IsMakePO");
        b.Property(x => x.MakePOStatus).HasColumnName("MakePOStatus");
        b.Property(x => x.ClaimRemark).HasColumnName("ClaimRemark");
        b.Property(x => x.ClaimResult).HasColumnName("ClaimResult");
        b.Property(x => x.CreateBy).HasColumnName("CreateBy");
        b.Property(x => x.CreateTime).HasColumnName("CreateTime");
        b.Property(x => x.ModifiedBy).HasColumnName("ModifiedBy");
        b.Property(x => x.ModifiedTime).HasColumnName("ModifiedTime");
        b.Property(x => x.IsInActive).HasColumnName("IsInActive");
        b.Property(x => x.IsDelete).HasColumnName("IsDelete");
    }
}

public sealed class OrderLineConfiguration : IEntityTypeConfiguration<OrderLine>
{
    public void Configure(EntityTypeBuilder<OrderLine> b)
    {
        b.ToTable("ProductList");
        b.HasKey(x => x.ProductListId);
        b.Property(x => x.ProductListId).HasColumnName("ProductListID").ValueGeneratedNever();
        b.Property(x => x.Seq).HasColumnName("SEQ");
        b.Property(x => x.RefId).HasColumnName("RefID");
        b.Property(x => x.RefTable).HasColumnName("RefTable");
        b.Property(x => x.ProductId).HasColumnName("ProductID");
        b.Property(x => x.ProductName).HasColumnName("ProductName");
        b.Property(x => x.ProductNameExt).HasColumnName("ProductNameExt");
        b.Property(x => x.UnitId).HasColumnName("UnitID");
        b.Property(x => x.UnitMainId).HasColumnName("UnitMainID");
        b.Property(x => x.RateUnit).HasColumnName("RateUnit").HasColumnType("decimal(18,4)");
        b.Property(x => x.AdjustUnit).HasColumnName("AdjustUnit").HasColumnType("decimal(18,4)");
        b.Property(x => x.Units).HasColumnName("Units").HasColumnType("decimal(18,4)");
        b.Property(x => x.KeepMin).HasColumnName("KeepMin").HasColumnType("decimal(18,4)");
        b.Property(x => x.Price).HasColumnName("Price").HasColumnType("decimal(18,2)");
        b.Property(x => x.PriceMain).HasColumnName("PriceMain").HasColumnType("decimal(18,2)");
        b.Property(x => x.RealPrice).HasColumnName("RealPrice").HasColumnType("decimal(18,2)");
        b.Property(x => x.Cost).HasColumnName("Cost").HasColumnType("decimal(18,2)");
        b.Property(x => x.Discount).HasColumnName("Discount").HasColumnType("decimal(18,2)");
        b.Property(x => x.Total).HasColumnName("Total").HasColumnType("decimal(18,2)");
        b.Property(x => x.Remark).HasColumnName("Remark");
        b.Property(x => x.LocationDtlId).HasColumnName("LocationDTLID");
        b.Property(x => x.IsShow).HasColumnName("IsShow");
        b.Property(x => x.IsMerge).HasColumnName("IsMerge");
        b.Property(x => x.IsConfirm).HasColumnName("IsConfirm");
        b.Property(x => x.IsDelete).HasColumnName("IsDelete");
        b.Property(x => x.ProductListRefId).HasColumnName("ProductListRefID");
        b.Property(x => x.ProductListRefId2).HasColumnName("ProductListRefID2");
        b.Property(x => x.ProductListRefId3).HasColumnName("ProductListRefID3");
        b.Property(x => x.ProductListRefId4).HasColumnName("ProductListRefID4");
        b.Property(x => x.ProductListRefId5).HasColumnName("ProductListRefID5");
        b.Property(x => x.ProductListUnitRef1).HasColumnName("ProductListUnitRef1");
        b.Property(x => x.ProductListUnitRef2).HasColumnName("ProductListUnitRef2");
        b.Property(x => x.ProductListUnitRef3).HasColumnName("ProductListUnitRef3");
        b.Property(x => x.ProductListUnitRef4).HasColumnName("ProductListUnitRef4");
        b.Property(x => x.ProductListUnitRef5).HasColumnName("ProductListUnitRef5");
        b.Property(x => x.ClaimRemark).HasColumnName("ClaimRemark");
        b.Property(x => x.ClaimResult).HasColumnName("ClaimResult");
    }
}
