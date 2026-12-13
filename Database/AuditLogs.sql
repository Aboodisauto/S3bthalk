-- ============================================================
-- AuditLogs: security-event trail for abuse / unauthorized-access review.
-- Records authentication failures and successes, authorization denials
-- (401/403) and rate-limited requests. Actor/target ids are plain ints
-- (no FK) on purpose: an audit row must survive deletion of the person
-- it describes, and ActorEmail/TargetEmail snapshot the identity at the
-- time of the event.
-- Safe to re-run: creates the table and indexes only when missing.
-- ============================================================
USE [S3bthalkDB];
GO

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;

BEGIN TRAN;

IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AuditLogs (
        id              int IDENTITY(1,1) NOT NULL,
        CreatedAt       datetime NOT NULL CONSTRAINT DF_AuditLogs_CreatedAt DEFAULT (GETDATE()),
        EventType       nvarchar(50) NOT NULL,          -- LoginSucceeded / LoginFailed / AuthenticationFailed / AuthorizationDenied / RateLimited
        Outcome         nvarchar(20) NOT NULL,          -- Success / Failure / Denied
        StatusCode      int NOT NULL,
        Reason          nvarchar(200) NULL,             -- UnknownEmail / WrongPassword / InactiveStaff / Unauthenticated / policy name / RateLimited...
        ActorPersonId   int NULL,
        ActorEmail      nvarchar(50) NULL,
        TargetEmail     nvarchar(50) NULL,              -- attempted email on login events
        TargetType      nvarchar(100) NULL,             -- Student / Course / endpoint display name fallback
        TargetId        int NULL,
        SourceIp        nvarchar(45) NULL,
        UserAgent       nvarchar(500) NULL,
        HttpMethod      nvarchar(10) NOT NULL,
        RequestPath     nvarchar(500) NOT NULL,
        Details         nvarchar(1000) NULL,
        CONSTRAINT PK_AuditLogs PRIMARY KEY CLUSTERED (id ASC)
    );
    PRINT 'Created dbo.AuditLogs.';
END
ELSE
    PRINT 'dbo.AuditLogs already exists; skipped CREATE TABLE.';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE NONCLUSTERED INDEX IX_AuditLogs_CreatedAt ON dbo.AuditLogs (CreatedAt DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_EventType_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE NONCLUSTERED INDEX IX_AuditLogs_EventType_CreatedAt ON dbo.AuditLogs (EventType, CreatedAt DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_Actor_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE NONCLUSTERED INDEX IX_AuditLogs_Actor_CreatedAt ON dbo.AuditLogs (ActorPersonId, CreatedAt DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_TargetEmail_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE NONCLUSTERED INDEX IX_AuditLogs_TargetEmail_CreatedAt ON dbo.AuditLogs (TargetEmail, CreatedAt DESC);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_AuditLogs_SourceIp_CreatedAt' AND object_id = OBJECT_ID(N'dbo.AuditLogs'))
    CREATE NONCLUSTERED INDEX IX_AuditLogs_SourceIp_CreatedAt ON dbo.AuditLogs (SourceIp, CreatedAt DESC);

COMMIT;

-- Review queries (run manually in SSMS):
-- Recent security events, newest first:
--   SELECT TOP (100) * FROM dbo.AuditLogs ORDER BY CreatedAt DESC, id DESC;
-- Brute-force suspects: many failures from one IP in the last hour:
--   SELECT SourceIp, COUNT(*) AS Failures FROM dbo.AuditLogs
--   WHERE EventType = N'LoginFailed' AND CreatedAt >= DATEADD(hour, -1, GETDATE())
--   GROUP BY SourceIp HAVING COUNT(*) >= 5 ORDER BY Failures DESC;
-- Repeated failures against one account:
--   SELECT TargetEmail, COUNT(*) AS Failures FROM dbo.AuditLogs
--   WHERE EventType = N'LoginFailed' AND CreatedAt >= DATEADD(hour, -24, GETDATE())
--   GROUP BY TargetEmail HAVING COUNT(*) >= 5 ORDER BY Failures DESC;
-- Who hit forbidden resources:
--   SELECT * FROM dbo.AuditLogs WHERE EventType = N'AuthorizationDenied' ORDER BY CreatedAt DESC;
