-- Sellflow subscription - phase 3: tenant isolation (one database, TenantID per row)
-- SQL Server 2012 compatible. Safe to run more than once. Run AFTER Subscription_Phase1/2.sql, with a backup of the database.
--
-- Every tenant table gets  TenantID INT NOT NULL DEFAULT dbo.fnTenantID()
--   * existing rows become tenant 1 (the existing company)
--   * the web app sets CONTEXT_INFO = member id on each command, so new rows are stamped with the member automatically
--   * the legacy VB program does not set it, so its rows are tenant 1
-- After running it, set  "Subscription": { "IsolationEnabled": true }  in appsettings.json.

IF OBJECT_ID('dbo.fnTenantID') IS NOT NULL DROP FUNCTION dbo.fnTenantID;
GO
CREATE FUNCTION dbo.fnTenantID() RETURNS INT
AS
BEGIN
    DECLARE @id INT;
    SET @id = CONVERT(INT, SUBSTRING(CONTEXT_INFO(), 1, 4));
    IF @id IS NULL OR @id <= 0 SET @id = 1;
    RETURN @id;
END
GO

DECLARE @t TABLE (Name SYSNAME);
INSERT INTO @t (Name) VALUES
('Activity'),
('Address'),
('Admin_User'),
('ApproveTX'),
('ApproveUser'),
('ApproveUserDtl'),
('AttachFile'),
('BankAccount'),
('BankAccountRecord'),
('BusinessType'),
('CashItem'),
('CashRecord'),
('Cheque'),
('Commission'),
('CommissionDtl'),
('Company'),
('CompanyType'),
('CreditBalance'),
('CreditGroup'),
('CreditRole'),
('CreditRule'),
('CriterionPrice'),
('Customer'),
('CustomerGroup'),
('CustomerZone'),
('Department'),
('EmpGroup'),
('Employee'),
('History'),
('ImportLog'),
('IndustryType'),
('InformPrice'),
('InformPriceBuy'),
('Note'),
('NotifiData'),
('NotifiLog'),
('Orders'),
('OrdersDetail'),
('OrdersRef'),
('Position'),
('Prefix'),
('Privilege'),
('Product'),
('Product_CostAVG'),
('Product_Location'),
('Product_LocationDTL'),
('Product_LocationS'),
('Product_Stock'),
('Product_Stock_Log'),
('Product_Stock_Process'),
('Product_UOM'),
('Product_Unit'),
('ProductBrand'),
('ProductCategory'),
('ProductDimension'),
('ProductGroup'),
('ProductList'),
('ProductType'),
('RunningFormat'),
('RunningFormatSN'),
('SerialNumber'),
('ShippingRec2'),
('Source'),
('TaxOrder'),
('Territory'),
('ProductGuarantee'),
('Campaign'),
('CustomerList');

DECLARE @name SYSNAME, @sql NVARCHAR(MAX);
DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Name FROM @t ORDER BY Name;
OPEN c; FETCH NEXT FROM c INTO @name;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF OBJECT_ID('dbo.' + @name, 'U') IS NULL
        PRINT 'SKIPPED (table not found): ' + @name;
    ELSE
    BEGIN
        IF COL_LENGTH('dbo.' + @name, 'TenantID') IS NULL
        BEGIN
            SET @sql = N'ALTER TABLE dbo.[' + @name + N'] ADD TenantID INT NOT NULL CONSTRAINT [DF_' + @name + N'_TenantID] DEFAULT (dbo.fnTenantID())';
            EXEC (@sql);
            PRINT 'ADDED TenantID: ' + @name;
        END
        IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_' + @name + '_TenantID' AND object_id = OBJECT_ID('dbo.' + @name))
        BEGIN
            SET @sql = N'CREATE INDEX [IX_' + @name + N'_TenantID] ON dbo.[' + @name + N'] (TenantID)';
            EXEC (@sql);
        END
    END
    FETCH NEXT FROM c INTO @name;
END
CLOSE c; DEALLOCATE c;
GO

-- RunningFormat is keyed by MenuID alone: every member needs its own row per menu, so the key becomes (MenuID, TenantID)
IF OBJECT_ID('dbo.RunningFormat', 'U') IS NOT NULL
   AND NOT EXISTS (SELECT 1 FROM sys.indexes i INNER JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
                   INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                   WHERE i.is_primary_key = 1 AND i.object_id = OBJECT_ID('dbo.RunningFormat') AND c.name = 'TenantID')
BEGIN
    DECLARE @pk SYSNAME, @sql2 NVARCHAR(MAX);
    SELECT @pk = name FROM sys.key_constraints WHERE parent_object_id = OBJECT_ID('dbo.RunningFormat') AND type = 'PK';
    IF @pk IS NOT NULL
    BEGIN
        SET @sql2 = N'ALTER TABLE dbo.RunningFormat DROP CONSTRAINT [' + @pk + N']';
        EXEC (@sql2);
    END
    ALTER TABLE dbo.RunningFormat ADD CONSTRAINT PK_RunningFormat_Tenant PRIMARY KEY (MenuID, TenantID);
END
GO

-- Tenant 1 keeps everything it had. Tables / views / stored procedures that are NOT listed above are refused for new members by the web app
-- (the error names the object) and must be added to TenantSql.ScopedTables and to this script.
