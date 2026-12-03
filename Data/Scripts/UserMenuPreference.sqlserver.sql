-- UB: per-user favourite / recently used menus (SQL Server 2012+, no OPENJSON)
-- Safe to run more than once. The application also creates this table on first use
-- if its database login has permission; run this script if it does not.
IF OBJECT_ID(N'dbo.UserMenuPreference', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.UserMenuPreference
    (
        UserID      BIGINT      NOT NULL,
        MenuID      BIGINT      NOT NULL,
        Kind        VARCHAR(1)  NOT NULL,   -- 'F' = favourite, 'R' = recently used
        UpdatedTime DATETIME    NOT NULL,
        CONSTRAINT PK_UserMenuPreference PRIMARY KEY (UserID, MenuID, Kind)
    );
    CREATE INDEX IX_UserMenuPreference_User_Kind
        ON dbo.UserMenuPreference (UserID, Kind, UpdatedTime);
END
