-- Gives duplicate customer codes (companies + people) a new unused code.
-- The record with the lowest CustomerID keeps its code; the others get the next number
-- after the highest existing code with the same prefix and width (e.g. ACC-00001 -> ACC-00007).
-- Set @Apply = 0 to preview only (default), 1 to update.  Run the check script afterwards.
-- SQL Server 2012 compatible.
USE sellflow;
GO
DECLARE @Apply bit = 0;

IF OBJECT_ID('tempdb..#Dup') IS NOT NULL DROP TABLE #Dup;

-- split every code into prefix + trailing number
;WITH c AS (
    SELECT CustomerID, CustomerCode,
           LEN(CustomerCode) - PATINDEX('%[^0-9]%', REVERSE(CustomerCode) + 'x') + 1 AS PrefixLen
    FROM dbo.Customer
    WHERE IsDelete = 0 AND CustomerType IN ('Accounts','Contacts') AND CustomerCode IS NOT NULL
), p AS (
    SELECT CustomerID, CustomerCode, PrefixLen,
           LEFT(CustomerCode, PrefixLen) AS Prefix,
           SUBSTRING(CustomerCode, PrefixLen + 1, 20) AS Digits
    FROM c
), ranked AS (
    SELECT *, ROW_NUMBER() OVER (PARTITION BY CustomerCode ORDER BY CustomerID) AS rn
    FROM p
)
SELECT CustomerID, CustomerCode AS OldCode, Prefix, LEN(Digits) AS Width,
       ROW_NUMBER() OVER (PARTITION BY Prefix, LEN(Digits) ORDER BY CustomerID) AS Seq,
       CAST(NULL AS varchar(50)) AS NewCode
INTO #Dup
FROM ranked
WHERE rn > 1 AND LEN(Digits) > 0;

-- next number = highest numeric suffix with the same prefix/width + sequence within this run
UPDATE d SET NewCode = d.Prefix + RIGHT(REPLICATE('0', d.Width) + CAST(
        (SELECT ISNULL(MAX(CAST(SUBSTRING(x.CustomerCode, LEN(d.Prefix) + 1, 20) AS bigint)), 0)
         FROM dbo.Customer x
         WHERE x.IsDelete = 0 AND x.CustomerType IN ('Accounts','Contacts')
           AND x.CustomerCode LIKE d.Prefix + REPLICATE('[0-9]', d.Width)
           AND LEN(x.CustomerCode) = LEN(d.Prefix) + d.Width) + d.Seq AS varchar(20)), d.Width)
FROM #Dup d;

SELECT CustomerID, OldCode, NewCode FROM #Dup ORDER BY CustomerID;

IF @Apply = 1
BEGIN
    UPDATE c SET CustomerCode = d.NewCode
    FROM dbo.Customer c JOIN #Dup d ON d.CustomerID = c.CustomerID
    WHERE d.NewCode IS NOT NULL;
    PRINT 'Updated ' + CAST(@@ROWCOUNT AS varchar(10)) + ' record(s).';
END
ELSE PRINT 'Preview only. Set @Apply = 1 to update.';
DROP TABLE #Dup;
