-- Sellflow subscription - phase 4: payment requests (transfer / PromptPay + slip, approved by the platform admin)
-- SQL Server 2012 compatible. Safe to run more than once.

IF OBJECT_ID('dbo.PaymentRequest') IS NULL
CREATE TABLE dbo.PaymentRequest
(
    RequestID   INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
    TenantID    INT           NOT NULL,
    PlanID      INT           NOT NULL,
    Months      INT           NOT NULL,
    Amount      DECIMAL(18,2) NOT NULL,
    Status      VARCHAR(20)   NOT NULL DEFAULT 'Pending',   -- Pending | Approved | Rejected
    SlipName    NVARCHAR(200) NULL,
    SlipType    VARCHAR(100)  NULL,
    SlipData    VARBINARY(MAX) NULL,
    Note        NVARCHAR(500) NULL,
    AdminNote   NVARCHAR(500) NULL,
    CreateTime  DATETIME      NOT NULL DEFAULT GETDATE(),
    DecidedTime DATETIME      NULL,
    DecidedBy   NVARCHAR(100) NULL
);
