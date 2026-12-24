-- Sellflow subscription - phase 3c: five more tenant tables (masters whose table name comes from Menu.TableName)
-- ShipingMethod, ShipingBy, ShipingRule, BillMethod, QuotationRemark
-- SQL Server 2012 compatible. Safe to run more than once. Run AFTER Subscription_Phase3.sql (needs dbo.fnTenantID).
-- Without it, a member opening the quotation / bill forms or these master pages gets a TenantIsolationException.
USE sellflow;
GO
DECLARE @t TABLE (Name SYSNAME);
INSERT INTO @t (Name) VALUES ('ShipingMethod'), ('ShipingBy'), ('ShipingRule'), ('BillMethod'), ('QuotationRemark');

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
