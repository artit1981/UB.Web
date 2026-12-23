-- Sellflow subscription - phase 1 (plans, tenants, subscriptions)
-- SQL Server 2012 compatible. Safe to run more than once.

IF OBJECT_ID('dbo.SubscriptionPlan') IS NULL
CREATE TABLE dbo.SubscriptionPlan
(
    PlanID        INT           NOT NULL PRIMARY KEY,
    PlanCode      VARCHAR(20)   NOT NULL,
    PlanName      NVARCHAR(100) NOT NULL,
    MaxCustomers  INT           NULL,          -- NULL = unlimited
    MaxProducts   INT           NULL,          -- NULL = unlimited
    PriceMonth    DECIMAL(18,2) NOT NULL DEFAULT 0,
    SortOrder     INT           NOT NULL DEFAULT 0,
    IsActive      BIT           NOT NULL DEFAULT 1
);

IF OBJECT_ID('dbo.Tenant') IS NULL
CREATE TABLE dbo.Tenant
(
    TenantID    INT           NOT NULL PRIMARY KEY,
    TenantName  NVARCHAR(200) NOT NULL,
    OwnerEmail  NVARCHAR(200) NULL,
    CreateTime  DATETIME      NOT NULL DEFAULT GETDATE(),
    IsActive    BIT           NOT NULL DEFAULT 1
);

IF OBJECT_ID('dbo.TenantSubscription') IS NULL
CREATE TABLE dbo.TenantSubscription
(
    SubscriptionID INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantID       INT          NOT NULL,
    PlanID         INT          NOT NULL,
    StartDate      DATE         NOT NULL,
    EndDate        DATE         NULL,           -- NULL = no expiry
    Status         VARCHAR(20)  NOT NULL DEFAULT 'Active',   -- Active | Cancelled
    CreateTime     DATETIME     NOT NULL DEFAULT GETDATE()
);

-- plans (prices are starting values: edit them in this table)
IF NOT EXISTS (SELECT 1 FROM dbo.SubscriptionPlan)
INSERT INTO dbo.SubscriptionPlan (PlanID, PlanCode, PlanName, MaxCustomers, MaxProducts, PriceMonth, SortOrder) VALUES
 (1, 'TRIAL',     N'ทดลองใช้',  10,   10,   0,       1),
 (2, 'STARTER',   N'Starter',   100,  100,  299,     2),
 (3, 'BUSINESS',  N'Business',  500,  500,  699,     3),
 (4, 'PRO',       N'Pro',       2000, 2000, 1499,    4),
 (5, 'UNLIMITED', N'Unlimited', NULL, NULL, 2999,    5);

-- tenant 1 = the existing company (all current data), unlimited, no expiry
IF NOT EXISTS (SELECT 1 FROM dbo.Tenant WHERE TenantID = 1)
INSERT INTO dbo.Tenant (TenantID, TenantName) VALUES (1, N'Default');

IF NOT EXISTS (SELECT 1 FROM dbo.TenantSubscription WHERE TenantID = 1)
INSERT INTO dbo.TenantSubscription (TenantID, PlanID, StartDate, EndDate, Status)
VALUES (1, 5, CAST(GETDATE() AS DATE), NULL, 'Active');
