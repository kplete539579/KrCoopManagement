-- ============================================================================
-- KrCoop Cooperative Management System
-- Migration 001: Automated Notifications, 3-Day Grace Period & Penalty System
-- Safe / Idempotent script for SQL Server (does not drop or reset existing data)
-- ============================================================================

-- 1. Configurable Penalty Policy Settings in dbo.SystemSettings
IF OBJECT_ID('dbo.SystemSettings', 'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyType')
        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
        VALUES ('PenaltyType', 'Percentage', 'Late payment penalty type: Percentage or Fixed', GETDATE());

    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyRateOrAmount')
        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
        VALUES ('PenaltyRateOrAmount', '2.00', 'Penalty percentage (e.g. 2.00 = 2%) or fixed PHP amount', GETDATE());

    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'GracePeriodDays')
        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
        VALUES ('GracePeriodDays', '3', 'Calendar days after due date before penalty is applied', GETDATE());

    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyBasis')
        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
        VALUES ('PenaltyBasis', 'RemainingBalance', 'Calculation basis: RemainingBalance or OriginalInstallment', GETDATE());
END
GO

-- 2. LoanPenalties Table (Prevents duplicate active penalties per ScheduleId)
IF OBJECT_ID('dbo.LoanPenalties', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.LoanPenalties (
        PenaltyId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MemberId INT NOT NULL,
        LoanId INT NOT NULL,
        ScheduleId INT NOT NULL,
        OriginalAmountDue DECIMAL(18,2) NOT NULL,
        OutstandingBalanceAtAssessment DECIMAL(18,2) NOT NULL,
        PenaltyAmount DECIMAL(18,2) NOT NULL,
        PenaltyDate DATE NOT NULL,
        Status NVARCHAR(20) NOT NULL DEFAULT 'Unpaid', -- Unpaid, Paid, Waived, Reversed
        DatePaid DATETIME2 NULL,
        AdjustmentReason NVARCHAR(500) NULL,
        AdjustedBy INT NULL,
        AdjustedAt DATETIME2 NULL,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_LoanPenalties_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
        CONSTRAINT FK_LoanPenalties_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
        CONSTRAINT FK_LoanPenalties_Schedules FOREIGN KEY (ScheduleId) REFERENCES dbo.LoanSchedules(ScheduleId),
        CONSTRAINT FK_LoanPenalties_AdjustedBy FOREIGN KEY (AdjustedBy) REFERENCES dbo.Users(UserId)
    );

    CREATE UNIQUE INDEX UQ_LoanPenalties_ActiveSchedule
        ON dbo.LoanPenalties(ScheduleId)
        WHERE Status <> 'Reversed';

    CREATE INDEX IX_LoanPenalties_MemberStatus ON dbo.LoanPenalties(MemberId, Status);
END
GO

-- 3. PaymentNotifications Table (Prevents duplicate notifications per ScheduleId + NotificationType)
IF OBJECT_ID('dbo.PaymentNotifications', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.PaymentNotifications (
        NotificationId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        MemberId INT NOT NULL,
        LoanId INT NOT NULL,
        ScheduleId INT NOT NULL,
        NotificationType NVARCHAR(40) NOT NULL,
        Title NVARCHAR(150) NOT NULL,
        Message NVARCHAR(500) NOT NULL,
        AmountDue DECIMAL(18,2) NOT NULL,
        DueDate DATE NOT NULL,
        DaysOffset INT NOT NULL DEFAULT 0,
        PaymentStatus NVARCHAR(40) NOT NULL,
        IsRead BIT NOT NULL DEFAULT 0,
        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
        CONSTRAINT FK_PaymentNotifications_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
        CONSTRAINT FK_PaymentNotifications_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
        CONSTRAINT FK_PaymentNotifications_Schedules FOREIGN KEY (ScheduleId) REFERENCES dbo.LoanSchedules(ScheduleId),
        CONSTRAINT UQ_PaymentNotifications_ScheduleEvent UNIQUE (ScheduleId, NotificationType)
    );

    CREATE INDEX IX_PaymentNotifications_MemberRead ON dbo.PaymentNotifications(MemberId, IsRead, CreatedAt DESC);
END
GO
