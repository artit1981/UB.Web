-- Read-only check: customer codes used by more than one company/person.
-- Companies (Accounts) and people (Contacts) now share one code sequence, so a duplicate
-- blocks saving that record until its code is changed. Agency (suppliers) is separate.
USE sellflow;
GO
SELECT c.CustomerCode, COUNT(*) AS Qty,
       STUFF((SELECT ', ' + CAST(x.CustomerID AS varchar(20)) + ' (' + x.CustomerType + ')'
              FROM dbo.Customer x
              WHERE x.IsDelete = 0 AND x.CustomerType IN ('Accounts','Contacts') AND x.CustomerCode = c.CustomerCode
              FOR XML PATH('')), 1, 2, '') AS Records
FROM dbo.Customer c
WHERE c.IsDelete = 0 AND c.CustomerType IN ('Accounts','Contacts') AND c.CustomerCode IS NOT NULL
GROUP BY c.CustomerCode
HAVING COUNT(*) > 1
ORDER BY c.CustomerCode;
