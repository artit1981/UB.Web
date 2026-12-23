-- Sellflow subscription - phase 3b: tenant-aware views and stored procedures
-- Generated from the legacy definitions (views vChequeBalance / vInformPricePro / vOrderTotal / vOrderTotalWithCost1 and the sp* report procedures).
-- Every tenant table read is wrapped as (SELECT * FROM T WHERE TenantID = dbo.fnTenantID()); the web app sets CONTEXT_INFO before calling them,
-- the legacy VB program does not, so it keeps seeing tenant 1 only.
-- Run AFTER Subscription_Phase3.sql. Back up first: this ALTERs the existing views / procedures.

/****** Object:  View [dbo].[vChequeBalance]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER VIEW [dbo].[vChequeBalance]
AS
SELECT  ChequeID,RefOrderID,BankDocType,CashType,ChequeOwnerTH,ChequeOwnerEN,Cheque.BankAccountID,Bank.BankCode
,ChequeNo,ChequeDate,ChequeBalance,ChequePay,ChequeType,ChequeStep ,ChequeStatus,Cheque.Remark  
,ChequeDateDue,ChequeDatePass,ChequeDateReceive,ChequeDateStop,Orders.GrandTotal,Orders.OrderCode
FROM (SELECT * FROM Cheque WHERE [TenantID] = dbo.fnTenantID()) AS Cheque 
LEFT OUTER JOIN (SELECT * FROM Orders WHERE [TenantID] = dbo.fnTenantID()) AS Orders ON Orders.OrderID=Cheque.RefOrderID and Orders.IsDelete=0 
LEFT OUTER JOIN (SELECT * FROM BankAccount WHERE [TenantID] = dbo.fnTenantID()) AS BankAccount on BankAccount.BankAccountID=Cheque.BankAccountID
LEFT OUTER JOIN Bank on Bank.BankID=BankAccount.BankID
WHERE Cheque.IsDelete =0   
and BankDocType in('ฝากโดยเช็คธนาคารอื่น','ถอนโดยเช็ค(เช็คจ่าย)','ฝากโดยเช็ค(เช็ครับ)','ฝากโดยการโอน','ถอนโดยการโอน')
GO
/****** Object:  View [dbo].[vInformPricePro]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER VIEW [dbo].[vInformPricePro]
AS

with ProductCost as (
	SELECT ProductID,Cost,CostID
	FROM
	(
	SELECT Product_CostAVG.ProductID,Product_CostAVG.CostID,Product_CostAVG.Cost
	,ROW_NUMBER() OVER(PARTITION BY Product_CostAVG.ProductID ORDER BY Product_CostAVG.CostID DESC) AS rank
	from (SELECT * FROM Product_CostAVG WHERE [TenantID] = dbo.fnTenantID()) AS Product_CostAVG
	where IsDelete=0
	) as tmp
	where rank=1
)

SELECT   0 as IsSelect, Product.ProductID  ,Product.ProductCode,Product.ProductName
,MAX(Product.PriceStandard) AS PriceStandard,isnull( MAX(Cost.Cost),0) AS Cost,MAX(Product.Price1) AS Price1
,MAX(Product.Price2) AS Price2 ,MAX(Product.Price3) AS Price3,MAX(Product.Price4) AS Price4
,MAX(Product.Price5) AS Price5 ,MAX(Product.Price6) AS Price6,Product.Remark as ProductRemark 
,isnull(Cost.CostID,0) as CostID
,ProductGroupID,ProductCategoryID,ProductTypeID,ProductBrandID
,Product.sku1,Product.sku2,Product.sku3,Product.sku4,Product.sku5
,g.CodeThai as ProductGuaranteeCode
FROM (SELECT * FROM Product WHERE [TenantID] = dbo.fnTenantID()) AS Product 
left outer join ProductCost Cost on Cost.ProductID=Product.ProductID  
LEFT OUTER JOIN (SELECT * FROM ProductGuarantee WHERE [TenantID] = dbo.fnTenantID()) AS g ON g.MasterID=Product.ProductGuaranteeID
WHERE Product.IsDelete =0  
GROUP BY Product.ProductID,Product.ProductCode,Product.ProductName,Product.Remark ,CostID
,ProductGroupID,ProductCategoryID,ProductTypeID,ProductBrandID
 ,Product.sku1,Product.sku2,Product.sku3,Product.sku4,Product.sku5,g.CodeThai
;
GO
/****** Object:  View [dbo].[vOrderTotal]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER VIEW [dbo].[vOrderTotal]
AS

SELECT OrderID,CustomerID,CustomerCode,OrderCode,TableID, OrderDate,ProductID
,ProductCode,ProductName,ProductBrandID,Price,Units
,case when VatType='I' then round( (Units * Price) / ((100+VatPercen)/100),2) else Units * Price end Total
,Cost
,SaleOwnerID,[EmpCode],EmpName,CommissionID,TerritoryID
,TargetPerMonth,CustomerGroupID
,CampaignPrice ,CampaignDiscount,CampaignType,CpTypeCont3_1,CpTypeCont3_2
,CampaignPriceBuy ,CampaignDiscountBuy,CampaignTypeBuy,CpTypeCont3_1_Buy,CpTypeCont3_2_Buy,OrderTotal,OrderDiscountAmount,OrderVatAmount,OrderGrandTotal
,VatTypeID,VatTypeCode,VatType
from(
--Calc price with Campaign
SELECT Orders.OrderID,[Orders].CustomerID,Customer.CustomerCode,Orders.OrderCode,Orders.TableID, Orders.OrderDate
,Orders.Total AS OrderTotal
,Orders.DiscountAmount AS OrderDiscountAmount
,Orders.VatAmount AS OrderVatAmount
,Orders.GrandTotal AS OrderGrandTotal
,ProductList.ProductID
,Product.ProductCode,ProductList.ProductName,Product.ProductBrandID
,ProductList.Price as ProductPrice
--Campaign Sell
,case when Campaign.CampaignID=0 then ProductList.Price 
when Campaign.CampaignID>0 and Campaign.CampaignType=3 and Campaign.CpTypeCont3_1>0 then ProductList.Price-Campaign.CpTypeCont3_1
when Campaign.CampaignID>0 and Campaign.CampaignType=3 and Campaign.CpTypeCont3_2>0 then ProductList.Price-(ProductList.Price * (Campaign.CpTypeCont3_2/100))
when Campaign.CampaignID>0 and Campaign.CampaignType=4 and Campaign.CampaignPrice >0 then Campaign.CampaignPrice 
when Campaign.CampaignID>0 and Campaign.CampaignType=4 and Campaign.CampaignDiscount >0 then ProductList.Price-Campaign.CampaignDiscount
else ProductList.Price  end Price
,Campaign.CampaignPrice ,Campaign.CampaignDiscount,Campaign.CampaignType
,Campaign.CpTypeCont3_1,Campaign.CpTypeCont3_2
--Calc cost with Campaign
--Campaign Buy
,case when CampaignBuy.CampaignID=0 then ProductList.Cost 
when CampaignBuy.CampaignID>0 and CampaignBuy.CampaignType=3 and CampaignBuy.CpTypeCont3_1>0 then ProductList.Cost-CampaignBuy.CpTypeCont3_1
when CampaignBuy.CampaignID>0 and CampaignBuy.CampaignType=3 and CampaignBuy.CpTypeCont3_2>0 then ProductList.Cost-(ProductList.Cost * (CampaignBuy.CpTypeCont3_2/100))
when CampaignBuy.CampaignID>0 and CampaignBuy.CampaignType=4 and CampaignBuy.CampaignPrice >0 then CampaignBuy.CampaignPrice 
when CampaignBuy.CampaignID>0 and CampaignBuy.CampaignType=4 and CampaignBuy.CampaignDiscount >0 then ProductList.Cost-CampaignBuy.CampaignDiscount
else ProductList.Cost  end Cost
,CampaignBuy.CampaignPrice as CampaignPriceBuy ,CampaignBuy.CampaignDiscount as CampaignDiscountBuy,CampaignBuy.CampaignType as CampaignTypeBuy
,CampaignBuy.CpTypeCont3_1 as CpTypeCont3_1_Buy,CampaignBuy.CpTypeCont3_2 as CpTypeCont3_2_Buy

,case when Orders.TableID=55 then ProductList.AdjustUnit * -1 else ProductList.AdjustUnit end  Units
,Orders.SaleOwnerID,[EmpCode],[Employee].Title + [Employee].Firstname + ' ' + [Employee].LastName AS EmpName,[Employee].CommissionID,[Employee].TerritoryID
,[Employee].TargetPerMonth
,Customer.CustomerGroupID
,Orders.VatTypeID,VatType.VatType,VatType.VatTypeCode
,Orders.VatPercen
FROM (SELECT * FROM Orders WHERE [TenantID] = dbo.fnTenantID()) AS Orders  
inner join VatType on VatType.VatTypeID=Orders.VatTypeID
inner JOIN (SELECT * FROM ProductList WHERE [TenantID] = dbo.fnTenantID()) AS ProductList ON Orders.OrderID=ProductList.RefID AND ProductList.IsDelete =0  
inner JOIN (SELECT * FROM Product WHERE [TenantID] = dbo.fnTenantID()) AS Product ON Product.ProductID=ProductList.ProductID 
INNER JOIN (SELECT * FROM [Employee] WHERE [TenantID] = dbo.fnTenantID()) AS Employee on [Orders].SaleOwnerID = [Employee].EmpID and [Employee].IsDelete=0
INNER JOIN (SELECT * FROM Customer WHERE [TenantID] = dbo.fnTenantID()) AS Customer on Customer.CustomerID = [Orders].CustomerID
LEFT OUTER JOIN  --Campaign Sell
( 
 Select max( isnull(Campaign.CampaignID,0))CampaignID
 --,Campaign.Subject
 ,min(Campaign.StartDate) StartDate,max(Campaign.ExpireDate)ExpireDate
 ,max(Campaign.CampaignType)CampaignType,max(Campaign.CpTypeCont3_1)CpTypeCont3_1,max(Campaign.CpTypeCont3_2)CpTypeCont3_2
 ,ProductList.ProductID,CustomerList.CustomerID
 ,max(ProductList.Price) as CampaignPrice
 ,max(ProductList.Discount) as CampaignDiscount
  from (SELECT * FROM Campaign WHERE [TenantID] = dbo.fnTenantID()) AS Campaign
  left outer join (SELECT * FROM ProductList WHERE [TenantID] = dbo.fnTenantID()) AS ProductList on ProductList.RefID=Campaign.CampaignID and ProductList.IsDelete =0 and ProductList.RefTable='Campaign' 
  left outer join (SELECT * FROM CustomerList WHERE [TenantID] = dbo.fnTenantID()) AS CustomerList on CustomerList.RefID=Campaign.CampaignID and ProductList.IsDelete =0 and CustomerList.RefTableID= 91  
  where Campaign.TableID= 91  
  group by ProductList.ProductID,CustomerList.CustomerID
  ) Campaign ON Campaign.ProductID=ProductList.ProductID  
			and Campaign.CustomerID=Orders.CustomerID
			and Campaign.StartDate < Orders.OrderDate and Campaign.ExpireDate > Orders.OrderDate
LEFT OUTER JOIN  --Campaign Buy
( 
 Select max( isnull(Campaign.CampaignID,0))CampaignID
 --,Campaign.Subject
 ,min(Campaign.StartDate) StartDate,max(Campaign.ExpireDate)ExpireDate
 ,max(Campaign.CampaignType)CampaignType,max(Campaign.CpTypeCont3_1)CpTypeCont3_1,max(Campaign.CpTypeCont3_2)CpTypeCont3_2
 ,ProductList.ProductID
 --,CustomerList.CustomerID
 ,max(ProductList.Price) as CampaignPrice,max(ProductList.Discount) as CampaignDiscount
  from (SELECT * FROM Campaign WHERE [TenantID] = dbo.fnTenantID()) AS Campaign
  left outer join (SELECT * FROM ProductList WHERE [TenantID] = dbo.fnTenantID()) AS ProductList on ProductList.RefID=Campaign.CampaignID and ProductList.IsDelete =0 and ProductList.RefTable='CampaignBuy' 
  --left outer join CustomerList on CustomerList.RefID=Campaign.CampaignID and ProductList.IsDelete =0 and CustomerList.RefTableID= 115  
  where Campaign.TableID= 115  
  group by ProductList.ProductID
  ) CampaignBuy ON CampaignBuy.ProductID=ProductList.ProductID  
			--and CampaignBuy.CustomerID=Orders.CustomerID
			and CampaignBuy.StartDate <= Orders.OrderDate and CampaignBuy.ExpireDate > Orders.OrderDate
WHERE Orders.IsDelete =0 AND Orders.IsCancel = 0   
and Orders.TableID in(39,41,54,55,111,116)
--and Orders.OrderDate between '2021-12-01' and '2021-12-31'
--and Orders.OrderID= 306362
) as tmp
   --order by [OrderID]
GO
/****** Object:  View [dbo].[vOrderTotalWithCost1]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER VIEW [dbo].[vOrderTotalWithCost1]
AS

--with ProductCost as (

----SELECT Orders.OrderID,Orders.OrderDate,ProductList.ProductID
----,ProductList.Cost,SerialNumber.SerialNumberNo
---- FROM Orders  
----inner JOIN ProductList ON Orders.OrderID=ProductList.RefID AND ProductList.IsDelete =0  
----inner JOIN SerialNumber ON SerialNumber.ProductListID=ProductList.ProductListID AND SerialNumber.IsDelete =0  
----WHERE Orders.IsDelete =0 AND Orders.IsCancel = 0   
--	SELECT ProductID,Cost,CostID
--	FROM
--	(
--	SELECT Product_CostAVG.ProductID,Product_CostAVG.CostID,Product_CostAVG.Cost
--	,ROW_NUMBER() OVER(PARTITION BY Product_CostAVG.ProductID ORDER BY Product_CostAVG.CostID DESC) AS rank
--	from Product_CostAVG
--	where IsDelete=0
--	) as tmp
--	where rank=1
--)

SELECT Orders.OrderID,Orders.OrderCode,Orders.TableID, Orders.OrderDate
--,pCost.OrderDate as CostDate
,ProductList.ProductID
,Product.ProductCode,ProductList.ProductName,Product.ProductBrandID
,ProductList.Price as Price
,ProductList.Cost
--,isnull(pCost.Cost,0) as Cost
,case when Orders.TableID=55 then ProductList.AdjustUnit * -1 else ProductList.AdjustUnit end  Units
,case when Orders.TableID=55 then ProductList.AdjustUnit * Price *-1 else ProductList.AdjustUnit * Price end Total
FROM (SELECT * FROM Orders WHERE [TenantID] = dbo.fnTenantID()) AS Orders  
inner JOIN (SELECT * FROM ProductList WHERE [TenantID] = dbo.fnTenantID()) AS ProductList ON Orders.OrderID=ProductList.RefID AND ProductList.IsDelete =0  
inner JOIN (SELECT * FROM Product WHERE [TenantID] = dbo.fnTenantID()) AS Product ON Product.ProductID=ProductList.ProductID 
--inner JOIN SerialNumber ON SerialNumber.ProductListID=ProductList.ProductListID AND SerialNumber.IsDelete =0 
--left outer join ProductCost pCost on pCost.OrderDate<Orders.OrderDate and pCost.SerialNumberNo=SerialNumber.SerialNumberNo
--left outer join ProductCost pCost on ProductList.ProductID=pCost.ProductID
WHERE Orders.IsDelete =0 AND Orders.IsCancel = 0   
and Orders.TableID in(39,41,54,55)
--and pCost.OrderDate = (select max(OrderDate) from ProductCost where ProductCost.ProductID=ProductList.ProductID and ProductCost.OrderDate<=Orders.OrderDate)
GO
/****** Object:  StoredProcedure [dbo].[spBankBalance]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spBankBalance] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;

SELECT  BankCode,ROUND(sum(AccountAmount)/1000,3) as AccountAmount 
FROM(
	SELECT Bank.BankCode
	,SUM(BankAccountRecord.DR-BankAccountRecord.CR) AS AccountAmount
	FROM (SELECT * FROM BankAccountRecord WHERE [TenantID] = dbo.fnTenantID()) AS BankAccountRecord  
	inner join (SELECT * FROM BankAccount WHERE [TenantID] = dbo.fnTenantID()) AS BankAccount on BankAccount.BankAccountID=BankAccountRecord.BankAccountID
	inner join Bank on Bank.BankID=BankAccount.BankID
	WHERE BankAccountRecord.IsDelete=0
	and BankAccountRecord.RecordDate between @FromDate and @ToDate	
	group by Bank.BankCode
	union all
	SELECT 'เงินสดย่อย' as BankCode
	,isnull( SUM(CashRecord.DR-CashRecord.CR),0) AS AccountAmount
	FROM (SELECT * FROM CashRecord WHERE [TenantID] = dbo.fnTenantID()) AS CashRecord  
	WHERE CashRecord.IsDelete=0
	and CashRecord.RecordDate between @FromDate and @ToDate    
	union all
	 
	SELECT  case when BankAccountID>0 then BankCode else 'NA.' end BankCode
	,case when CashType='D' then ChequeBalance else ChequeBalance * -1 end AccountAmount 
	FROM vChequeBalance  
	WHERE  ChequeDate between @FromDate and   @ToDate     
) as tmp
group by BankCode
order by AccountAmount desc

END
GO
/****** Object:  StoredProcedure [dbo].[spCheckStock]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spCheckStock] 
 @pProductCategoryID  VARCHAR(100) 
 ,@pProductTypeID VARCHAR(100)
 ,@pProductGroupID VARCHAR(100)
 ,@pProductBrandID VARCHAR(100)
AS
BEGIN
 SET NOCOUNT ON;
DECLARE @query VARCHAR(4000)
DECLARE @Locations VARCHAR(2000)
DECLARE @Where  VARCHAR(2000)=''
SELECT  @Locations = COALESCE(@Locations + ',[' + NameThai+ ']',
                         '[' + NameThai + ']')
FROM (SELECT * FROM Product_LocationDTL WHERE [TenantID] = dbo.fnTenantID()) AS Product_LocationDTL
where Product_LocationDTL.LocationDTLID not in (select LocationDTLID from (SELECT * FROM RunningFormat WHERE [TenantID] = dbo.fnTenantID()) AS RunningFormat where MenuID=34)
ORDER BY NameThai

if @pProductCategoryID <> '0'
begin
SET @Where = ' and Product.ProductCategoryID in (' + @pProductCategoryID + ')'   
end
if @pProductTypeID <> '0'
begin
SET @Where  = @Where + ' and Product.ProductTypeID in (' + @pProductTypeID + ')'
end
if @pProductGroupID <> '0' 
begin
SET @Where = @Where + ' and Product.ProductGroupID in (' + @pProductGroupID + ')' 
end
if @pProductBrandID <> '0' 
begin
SET @Where = @Where + ' and Product.ProductBrandID in (' + @pProductBrandID + ')' 
end

SET @query =
'
SELECT pvt.*,a.SumUnit as sumstock FROM
(
  SELECT  Product.ProductCode,Product.ProductName,Product.Remark
,CASE WHEN Product_Unit.CodeThai IS NULL then ProUnit.CodeThai ELSE Product_Unit.CodeThai END UnitName
,Product_LocationDTL.NameThai ,Product_Stock.Units,Product.ProductID
,CASE WHEN Product_Unit.UnitID IS NULL then ProUnit.UnitID ELSE Product_Unit.UnitID END UnitID
FROM (SELECT * FROM Product WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product 
left outer join (SELECT * FROM Product_Unit WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS ProUnit on ProUnit.UnitID=Product.UnitMainID   
Inner join (SELECT * FROM Product_LocationS WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product_LocationS on Product_LocationS.RefID=Product.ProductID and Product_LocationS.IsDelete=0
Inner join (SELECT * FROM Product_LocationDTL WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product_LocationDTL on Product_LocationDTL.LocationDTLID=Product_LocationS.LocationDTLID
left outer join (SELECT * FROM Product_Stock WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product_Stock on Product_Stock.ProductID=Product.ProductID and Product_Stock.IsSumStock=0
and Product_Stock.LocationDTLID=Product_LocationS.LocationDTLID
left outer join (SELECT * FROM Product_Unit WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product_Unit on Product_Unit.UnitID=Product_Stock.UnitID
where Product.IsDelete=0 and Product.IsInActive=0 and 
Product_LocationS.LocationDTLID not in(select LocationDTLID from (SELECT * FROM RunningFormat WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS RunningFormat where MenuID=34) '
 
+ @Where +
'
)t
PIVOT (SUM(Units) FOR NameThai
IN ('+@Locations+')) AS pvt
left outer join (select Product_Stock.ProductID,Product_Stock.UnitID,
sum(Product_Stock.Units) as SumUnit from (SELECT * FROM Product_Stock WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS Product_Stock
where  IsSumStock=1 and Product_Stock.LocationDTLID=(select LocationDTLID from (SELECT * FROM RunningFormat WHERE [TenantID] = '+CAST(dbo.fnTenantID() AS varchar(11))+') AS RunningFormat where MenuID=34)
group by Product_Stock.ProductID,Product_Stock.UnitID) as a
on pvt.ProductID=a.ProductID   and pvt.UnitID=a.UnitID   
order by ProductCode
'
 --print(@query)
EXECUTE (@query)
END
GO
/****** Object:  StoredProcedure [dbo].[spCommission]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spCommission] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;


with Orders as (
SELECT vOrderTotal.SaleOwnerID as EmpID,EmpCode,EmpName,CommissionID,OrderDate,Total 
FROM vOrderTotal
WHERE OrderDate between @FromDate and @ToDate
)

,Comm as (
SELECT [Commission].CommissionID 
,[Commission].CommissionType,[Commission].Subject,[Commission].StartDate,[Commission].ExpireDate
,[CommissionDtl].SEQ,[CommissionDtl].AmountFrom,[CommissionDtl].AmountEnd,[CommissionDtl].ComPercen,[CommissionDtl].ComAmount
,isnull(PreComm.AmountEnd,0) as PreAmountEnd
,isnull(NextComm.AmountEnd,0) as NextAmountEnd
FROM (SELECT * FROM [dbo].[Commission] WHERE [TenantID] = dbo.fnTenantID()) AS Commission 
INNER JOIN (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl on [Commission].[CommissionID]=[CommissionDtl].[CommissionID]
LEFT OUTER JOIN (
			SELECT CommissionID,SEQ,AmountEnd as AmountEnd  FROM (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl 				
			) PreComm on PreComm.CommissionID=[Commission].CommissionID and [CommissionDtl].SEQ-1=PreComm.SEQ
LEFT OUTER JOIN (
			SELECT CommissionID,SEQ,AmountEnd as AmountEnd  FROM (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl  			
			) NextComm on NextComm.CommissionID=[Commission].CommissionID and [CommissionDtl].SEQ+1=NextComm.SEQ
WHERE [Commission].IsDelete=0 

)


SELECT CommissionID,Subject,EmpID,EmpCode,EmpName
,Total as EmpTotal
--,StartDate
--,ExpireDate
--,CommissionType
--,Subject,SEQ,AmountFrom,AmountEnd
--,ComPercen,ComAmount,AmountTocal
,sum(case when AmountTocal > 0 and CommissionType=1 then (AmountTocal * ComPercen)/100
when AmountTocal > 0 and CommissionType=2 then ComAmount
else 0 end )Commisstion
 FROM(

SELECT Orders.CommissionID
,Orders.EmpID,Orders.EmpCode,Orders.EmpName
,SUM([Orders].Total) Total
,comm.StartDate,comm.ExpireDate
,comm.CommissionType
,Comm.Subject,Comm.SEQ,Comm.AmountFrom,Comm.AmountEnd
,Comm.PreAmountEnd,Comm.ComPercen,Comm.ComAmount
,case when SUM([Orders].Total)> 0 and Comm.AmountFrom=0 and  SUM([Orders].Total) < Comm.AmountEnd then  SUM([Orders].Total)
 when SUM([Orders].Total)> Comm.AmountEnd and Comm.NextAmountEnd >0  then  Comm.AmountEnd-Comm.PreAmountEnd  
 when SUM([Orders].Total)> Comm.AmountEnd and Comm.NextAmountEnd =0  then  SUM([Orders].Total)-Comm.PreAmountEnd 
 when SUM([Orders].Total)< Comm.AmountEnd and SUM([Orders].Total)> Comm.AmountFrom then  SUM([Orders].Total)-Comm.PreAmountEnd
 else 0 end AmountTocal
FROM Orders 
LEFT OUTER JOIN Comm on Orders.CommissionID=Comm.CommissionID  AND [Orders].OrderDate between Comm.StartDate and Comm.ExpireDate
GROUP BY  Orders.CommissionID,Orders.EmpID,Orders.EmpCode,Orders.EmpName
,comm.StartDate,comm.ExpireDate,comm.CommissionType
,Comm.Subject,Comm.SEQ,Comm.AmountFrom,Comm.AmountEnd,Comm.PreAmountEnd,Comm.NextAmountEnd,Comm.ComPercen,Comm.ComAmount
) as tmp
group by CommissionID,Subject,EmpID,EmpCode,EmpName,Total
ORDER BY  CommissionID,Subject,EmpID,EmpCode,EmpName 
END
GO
/****** Object:  StoredProcedure [dbo].[spCommissionGroup]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spCommissionGroup] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;


with Orders as (
SELECT vOrderTotal.TerritoryID,[Territory].NameThai as TerritoryName,SaleOwnerID as EmpID,EmpCode,EmpName,[Commission].CommissionID
,OrderDate,Total 
FROM vOrderTotal
--INNER JOIN [dbo].[Territory] on [Territory].TerritoryID = vOrderTotal.TerritoryID and [Territory].IsDelete=0
INNER JOIN (SELECT * FROM [dbo].[Commission] WHERE [TenantID] = dbo.fnTenantID()) AS Commission  on [Commission].TerritoryID = vOrderTotal.TerritoryID and [Commission].IsDelete=0 AND [Commission].IsInActive = 0
INNER JOIN (SELECT * FROM [dbo].[Territory] WHERE [TenantID] = dbo.fnTenantID()) AS Territory on [Territory].TerritoryID = vOrderTotal.TerritoryID and [Territory].IsDelete=0
WHERE OrderDate between @FromDate and @ToDate 
--Territory.CommissionID>0 and 
)

,Comm as (
 
SELECT [Commission].CommissionID
,[Commission].CommissionType,[Commission].Subject,[Commission].StartDate,[Commission].ExpireDate
,[CommissionDtl].SEQ,[CommissionDtl].AmountFrom,[CommissionDtl].AmountEnd,[CommissionDtl].ComPercen,[CommissionDtl].ComAmount
,isnull(PreComm.AmountEnd,0) as PreAmountEnd
,isnull(NextComm.AmountEnd,0) as NextAmountEnd

FROM (SELECT * FROM [dbo].[Commission] WHERE [TenantID] = dbo.fnTenantID()) AS Commission 
INNER JOIN (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl on [Commission].[CommissionID]=[CommissionDtl].[CommissionID]
LEFT OUTER JOIN (
			SELECT CommissionID,SEQ,AmountEnd as AmountEnd  FROM (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl		
			) PreComm on PreComm.CommissionID=[Commission].CommissionID and [CommissionDtl].SEQ-1=PreComm.SEQ
LEFT OUTER JOIN (
			SELECT CommissionID,SEQ,AmountEnd as AmountEnd  FROM (SELECT * FROM [dbo].[CommissionDtl] WHERE [TenantID] = dbo.fnTenantID()) AS CommissionDtl  			
			) NextComm on NextComm.CommissionID=[Commission].CommissionID and [CommissionDtl].SEQ+1=NextComm.SEQ
WHERE [Commission].IsDelete=0 
 
)

,CommByGroup as (
SELECT TerritoryID,TerritoryName 
,max(OrderTotal)GroupTotal
--,StartDate
--,ExpireDate
--,CommissionType
,CommissionID
,Subject
--,SEQ,AmountFrom,AmountEnd
--,ComPercen,ComAmount,AmountTocal
,sum(case when AmountTocal > 0 and CommissionType=1 then (AmountTocal * ComPercen)/100
when AmountTocal > 0 and CommissionType=2 then ComAmount
else 0 end )Commisstion
 FROM(
	SELECT Orders.TerritoryID,Orders.TerritoryName ,SUM([Orders].Total) OrderTotal
	,comm.StartDate,comm.ExpireDate,CommissionType
	,Comm.CommissionID,Comm.Subject,Comm.SEQ,Comm.AmountFrom,Comm.AmountEnd,Comm.PreAmountEnd,Comm.ComPercen,Comm.ComAmount
	,case when SUM([Orders].Total)> 0 and Comm.AmountFrom=0 and  SUM([Orders].Total) < Comm.AmountEnd then  SUM([Orders].Total)
	 when SUM([Orders].Total)> Comm.AmountEnd and Comm.NextAmountEnd >0  then  Comm.AmountEnd-Comm.PreAmountEnd  
	 when SUM([Orders].Total)> Comm.AmountEnd and Comm.NextAmountEnd =0  then  SUM([Orders].Total)-Comm.PreAmountEnd 
	 when SUM([Orders].Total)< Comm.AmountEnd and SUM([Orders].Total)> Comm.AmountFrom then  SUM([Orders].Total)-Comm.PreAmountEnd 
	 else 0 end AmountTocal
	FROM Orders 
	LEFT OUTER JOIN Comm on Orders.CommissionID=Comm.CommissionID  AND [Orders].OrderDate between Comm.StartDate and Comm.ExpireDate
	GROUP BY  Orders.TerritoryID,Orders.TerritoryName 
	,comm.StartDate,comm.ExpireDate,CommissionType
	,Comm.CommissionID,Comm.Subject,Comm.SEQ,Comm.AmountFrom,Comm.AmountEnd,Comm.PreAmountEnd,Comm.NextAmountEnd,Comm.ComPercen,Comm.ComAmount
) as tmp 
group by TerritoryID,TerritoryName 
--,OrderTotal
--,StartDate
--,ExpireDate
--,CommissionType
,CommissionID
,Subject
--,SEQ,AmountFrom,AmountEnd
--,ComPercen,ComAmount,AmountTocal
)

--select * from CommByGroup


 
SELECT Orders.CommissionID,Subject,Orders.TerritoryID,Orders.TerritoryName, Orders.EmpID,Orders.EmpCode,Orders.EmpName
,CommByGroup.GroupTotal,SUM([Orders].Total) EmpTotal
,(SUM([Orders].Total) /CommByGroup.GroupTotal) as TotalRatio 
,CommByGroup.Commisstion
,CommByGroup.Commisstion * (SUM([Orders].Total) /CommByGroup.GroupTotal) as EmpComm
FROM Orders 
LEFT OUTER JOIN CommByGroup on Orders.TerritoryID=CommByGroup.TerritoryID  and Orders.CommissionID =CommByGroup.CommissionID 
GROUP BY   Orders.TerritoryID,Orders.TerritoryName,Orders.EmpID,Orders.EmpCode,Orders.EmpName ,CommByGroup.GroupTotal,CommByGroup.Commisstion
,Orders.CommissionID,Subject
ORDER BY   Orders.TerritoryID,Orders.TerritoryName,Orders.EmpID

END
GO
/****** Object:  StoredProcedure [dbo].[spOverdueTX]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spOverdueTX] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;

with OverdueTX as (
SELECT Orders.OrderID  , Orders.OrderCode ,Orders.CustomerID ,Orders.OrderDate,Orders.ExpireDate  
,Orders.OrderStatus,Orders.GrandTotal,Orders.Total as PayTotal  
,Menu.TableName,Menu.MenuDisplay,RefReceiptID,RefBillID
,CASE WHEN Customer.CompanyName <>'' THEN Customer.CompanyName ELSE Customer.Title + Customer.Firstname + ' ' + Customer.LastName END Customer
,Employee.Title + Employee.Firstname + ' ' + Employee.LastName AS EMPNAME
,Orders.SaleOwnerID as EmpID
,DATEDIFF(day, Orders.ExpireDate,getdate()  ) AS OverDays

FROM (SELECT * FROM Orders WHERE [TenantID] = dbo.fnTenantID()) AS Orders     
left outer join Menu on Orders.TableID=menu.MenuID
LEFT OUTER JOIN (SELECT * FROM Customer WHERE [TenantID] = dbo.fnTenantID()) AS Customer ON Orders.CustomerID=Customer.CustomerID
LEFT OUTER JOIN (SELECT * FROM Employee WHERE [TenantID] = dbo.fnTenantID()) AS Employee ON Orders.SaleOwnerID=Employee.EmpID 
WHERE Orders.IsDelete =0 
AND Orders.IsCancel = 0   
and Orders.TableID in(39,41) --invoice,Shaiping
AND Orders.OrderDate Between @FromDate AND @ToDate 
AND ExpireDate <= @ToDate  AND Orders.IsInActive = 0  AND Orders.IsCancel= 0  
AND Orders.OrderDate <= @ToDate  
)

SELECT Orders.OrderID  , Orders.OrderCode ,Orders.CustomerID ,Orders.OrderDate,Orders.ExpireDate  
,Orders.OrderStatus,Orders.GrandTotal,PayTotal  
,TableName,MenuDisplay,Customer,EMPNAME,EmpID
,OverDays
FROM OverdueTX Orders     
WHERE Orders.RefReceiptID>0  AND Orders.RefReceiptID not in(select RefOrderID from (SELECT * FROM Cheque WHERE [TenantID] = dbo.fnTenantID()) AS Cheque where Cheque.IsDelete=0 )  	 
union all
SELECT Orders.OrderID  , Orders.OrderCode ,Orders.CustomerID ,Orders.OrderDate,Orders.ExpireDate  
,Orders.OrderStatus,Orders.GrandTotal,PayTotal
,TableName,MenuDisplay,Customer,EMPNAME,EmpID
,OverDays
FROM OverdueTX Orders     
WHERE Orders.RefReceiptID=0
AND Orders.RefBillID>0  AND Orders.RefBillID not in(select RefOrderID from (SELECT * FROM Cheque WHERE [TenantID] = dbo.fnTenantID()) AS Cheque where Cheque.IsDelete=0 )   
union all
SELECT Orders.OrderID  , Orders.OrderCode ,Orders.CustomerID ,Orders.OrderDate,Orders.ExpireDate  
,Orders.OrderStatus,Orders.GrandTotal,PayTotal
,TableName,MenuDisplay,Customer,EMPNAME,EmpID
,OverDays
FROM OverdueTX Orders     
WHERE Orders.RefReceiptID=0
AND Orders.RefBillID=0  
AND OrderStatus In ('Open')
ORDER BY OrderCode

END
GO
/****** Object:  StoredProcedure [dbo].[spSellGrowth]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spSellGrowth] 
 @FromDate date 
 ,@ToDate date
 ,@EmpID nvarchar(1000)
AS
BEGIN
SET NOCOUNT ON;
with orders as (
SELECT ROW_NUMBER ( )  OVER(ORDER BY OrderYear,Ordermonth) AS RowNo
,Ordermonth,OrderYear,ROUND(SUM(TotalAmount)/1000,3)TotalAmount
FROM (
	SELECT 	month(Orders.OrderDate) as Ordermonth,year(Orders.OrderDate) as OrderYear
	,SUM(Orders.Total) AS TotalAmount
	FROM vOrderTotal as Orders  	
	WHERE Orders.OrderDate between DATEADD(month, -1, @FromDate) and @ToDate
	and Orders.SaleOwnerID IN(select number from intlist_to_tbl(@EmpID))
	group by month(Orders.OrderDate),year(Orders.OrderDate)
) as tmp
group by Ordermonth,OrderYear 

)

select o.Ordermonth,o.OrderYear,o.TotalAmount ,op.TotalAmount as PreviousTotalAmount
,case when op.TotalAmount > 0 then ((o.TotalAmount-op.TotalAmount) / o.TotalAmount)*100 else 0 end GrowthRate
from orders o
inner join orders op on o.RowNo=op.RowNo+1
order by OrderYear, Ordermonth
END
GO
/****** Object:  StoredProcedure [dbo].[spSellTargetMonthly]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spSellTargetMonthly] 
 @FromDate date 
 ,@ToDate date
 ,@EmpID nvarchar(1000)
AS
BEGIN
SET NOCOUNT ON;

SELECT Ordermonth,OrderYear
,ROUND(SUM(TotalAmount)/1000,3)TotalAmount
,ROUND(SUM(TargetPerMonth)/1000,3)TargetPerMonth
FROM (

	SELECT 	month(Orders.OrderDate) as Ordermonth,year(Orders.OrderDate) as OrderYear
	,Orders.EmpCode,Orders.TargetPerMonth
	,SUM(Orders.Total) AS TotalAmount
	FROM vOrderTotal as Orders  	
	WHERE Orders.OrderDate between @FromDate and @ToDate 
	and Orders.SaleOwnerID IN(select number from intlist_to_tbl(@EmpID))
	group by month(Orders.OrderDate),year(Orders.OrderDate),Orders.EmpCode,Orders.TargetPerMonth
) as tmp
group by Ordermonth,OrderYear 
order by OrderYear, Ordermonth

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellByBrand]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellByBrand] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;

with SellByBrand as (
	SELECT ROW_NUMBER() OVER(PARTITION BY Orders.ProductBrandID  ORDER BY SUM(Orders.Total) DESC) AS rowrank
	,Orders.ProductBrandID,ProductBrand.NameThai as ProductBrand
	,Orders.ProductCode,Orders.ProductName
	,SUM(Orders.Units) AS TotalUnits
	,SUM(Orders.Total) AS TotalAmount
	,SUM(Orders.Cost) AS TotalCost
	,SUM((Orders.Price-Orders.Cost) * Orders.Units) AS TotalGain
	FROM vOrderTotal as Orders  
	inner JOIN (SELECT * FROM ProductBrand WHERE [TenantID] = dbo.fnTenantID()) AS ProductBrand ON Orders.ProductBrandID=ProductBrand.ProductBrandID
	--WHERE Orders.TableID in(39,41)
	--and year(Orders.OrderDate)in(2021,2022)
	--and month(Orders.OrderDate) in(1,2,3,4,5,6)
	WHERE Orders.OrderDate between @FromDate and @ToDate	
	and Orders.ProductBrandID>0
	group by Orders.ProductBrandID,ProductBrand.NameThai,Orders.ProductName,Orders.ProductCode
) 

SELECT   ProductBrand,ProductCode,ProductName,ROUND(TotalAmount/1000000,3)TotalAmount
,ROUND(TotalCost/1000000,3)TotalCost,ROUND(TotalUnits,3)TotalUnits,ROUND(TotalGain/1000000,3)TotalGain
FROM(
	SELECT ProductBrandID,ProductBrand,ProductCode,ProductName,TotalUnits,TotalAmount,TotalCost,TotalGain,rowrank
	FROM SellByBrand
) as tmp
where rowrank<=3
and ProductBrandID in(select top 5 ProductBrandID from SellByBrand group by ProductBrandID order by SUM(TotalAmount) desc )
order by  ProductBrand,ProductName,TotalAmount desc

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellByCatalog]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellByCatalog] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;

SELECT top 5 ProductCategory,ROUND(TotalAmount/1000000,3)TotalAmount FROM(
SELECT 
Product.ProductCategoryID,ProductCategory.NameThai as ProductCategory
,SUM(Orders.Total) AS TotalAmount
FROM vOrderTotal as Orders  
inner JOIN (SELECT * FROM Product WHERE [TenantID] = dbo.fnTenantID()) AS Product ON Product.ProductID=Orders.ProductID 
inner JOIN (SELECT * FROM ProductCategory WHERE [TenantID] = dbo.fnTenantID()) AS ProductCategory ON Product.ProductCategoryID=ProductCategory.CategoryID
--WHERE Orders.TableID in(39,41)
WHERE Orders.OrderDate between @FromDate and @ToDate	
and Product.ProductCategoryID>0
group by Product.ProductCategoryID,ProductCategory.NameThai
) as tmp
order by TotalAmount desc

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellByCusGroup]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellByCusGroup] 
 @FromDate date 
 ,@ToDate date
 ,@EmpID nvarchar(1000)
AS
BEGIN
SET NOCOUNT ON;

SELECT top 5 CustomerGroup,ROUND(TotalAmount/1000,3)TotalAmount FROM(
SELECT CustomerGroup.CodeThai as CustomerGroup
,SUM(Orders.Total) AS TotalAmount
FROM vOrderTotal as Orders  
inner JOIN (SELECT * FROM CustomerGroup WHERE [TenantID] = dbo.fnTenantID()) AS CustomerGroup ON CustomerGroup.MasterID=Orders.CustomerGroupID
WHERE Orders.OrderDate between @FromDate and @ToDate	
and Orders.SaleOwnerID IN(select number from intlist_to_tbl(@EmpID))
group by CustomerGroup.CodeThai 
) as tmp
order by TotalAmount desc

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellByProduct]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellByProduct] 
 @FromDate date 
 ,@ToDate date
 ,@EmpID nvarchar(1000)
AS
BEGIN
SET NOCOUNT ON;

SELECT top 5 ProductName,ROUND(TotalAmount/1000,3)TotalAmount FROM(
SELECT 
Product.ProductCode as ProductName
,SUM(Orders.Total) AS TotalAmount
FROM vOrderTotal as Orders  
inner JOIN (SELECT * FROM Product WHERE [TenantID] = dbo.fnTenantID()) AS Product ON Product.ProductID=Orders.ProductID 
WHERE Orders.OrderDate between @FromDate and @ToDate	
and Orders.SaleOwnerID IN(select number from intlist_to_tbl(@EmpID))
group by Product.ProductCode
) as tmp
order by TotalAmount desc

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellByYear]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellByYear] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;

SELECT OrderYear,ROUND(Cost/1000000,3)Cost
,ROUND(Profit/1000000,3)Profit
,ROUND(TotalAmount/1000000,3)TotalAmount
FROM (
	SELECT 
	year(Orders.OrderDate) as OrderYear
	,SUM(Orders.Cost * Orders.Units) AS Cost
	,SUM((Orders.Price-Orders.Cost) * Orders.Units) AS Profit
	,SUM(Orders.Price *  Orders.Units) AS TotalAmount
	FROM vOrderTotal as Orders  	
	WHERE Orders.OrderDate between @FromDate and @ToDate	
	group by 
	year(Orders.OrderDate)
) as tmp
order by OrderYear 

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalSellProfitByYear]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalSellProfitByYear] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;


SELECT OrderYear,ROUND(TotalGain/1000000,3)TotalGain,ROUND(TotalAmount/1000000,3)TotalAmount FROM(
SELECT 
year(Orders.OrderDate) as OrderYear
,SUM((Orders.Price-Orders.Cost) * Orders.Units) AS TotalGain
,SUM(Orders.Total) AS TotalAmount
FROM vOrderTotal as Orders 
WHERE Orders.OrderDate between @FromDate and @ToDate	
group by 
year(Orders.OrderDate)
) as tmp
order by OrderYear 

END
GO
/****** Object:  StoredProcedure [dbo].[spTotalTeamSell]    Script Date: 12/23/2026 1:32:18 PM ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
ALTER PROCEDURE [dbo].[spTotalTeamSell] 
 @FromDate date 
 ,@ToDate date
AS
BEGIN
SET NOCOUNT ON;
 
	SELECT  Orders.TerritoryID
	,SUM(Orders.Total/1000) AS TotalAmount
	FROM vOrderTotal as Orders  	
	WHERE Orders.OrderDate between @FromDate and @ToDate 	
	group by Orders.TerritoryID
 
END
GO
