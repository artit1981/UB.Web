-- Sellflow subscription - phase 2 (members: user -> tenant, company -> tenant)
-- Run after Subscription_Phase1.sql. Safe to run more than once.

IF OBJECT_ID('dbo.TenantUser') IS NULL
CREATE TABLE dbo.TenantUser
(
    UserID     BIGINT NOT NULL PRIMARY KEY,     -- AdminUser.UserID
    TenantID   INT    NOT NULL,
    IsOwner    BIT    NOT NULL DEFAULT 0,
    CreateTime DATETIME NOT NULL DEFAULT GETDATE()
);

IF OBJECT_ID('dbo.TenantCompany') IS NULL
CREATE TABLE dbo.TenantCompany
(
    CompanyID  BIGINT NOT NULL PRIMARY KEY,     -- Company.CompanyID
    TenantID   INT    NOT NULL
);
-- Users / companies that are in neither table belong to tenant 1 (the existing company).
