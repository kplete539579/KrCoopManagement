-- ============================================================================
-- Project: Kr Coop - Cooperative Management System
-- Database: KrCoopDB
-- Target RDBMS: Microsoft SQL Server (Express / Developer / Standard)
-- Compatible with: SSMS 22, ADO.NET, .NET 8 LTS
-- ============================================================================

USE master;
GO

-- 1. Create Database if it does not already exist
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = N'KrCoopDB')
BEGIN
    CREATE DATABASE KrCoopDB;
    PRINT 'Database KrCoopDB created successfully.';
END
ELSE
BEGIN
    PRINT 'Database KrCoopDB already exists. Using existing database.';
END
GO

USE KrCoopDB;
GO

-- ============================================================================
-- 2. DROP TABLES IN REVERSE DEPENDENCY ORDER (Safe re-execution)
-- ============================================================================
IF OBJECT_ID('dbo.LoanPayments', 'U') IS NOT NULL DROP TABLE dbo.LoanPayments;
IF OBJECT_ID('dbo.LoanSchedules', 'U') IS NOT NULL DROP TABLE dbo.LoanSchedules;
IF OBJECT_ID('dbo.Loans', 'U') IS NOT NULL DROP TABLE dbo.Loans;
IF OBJECT_ID('dbo.ContributionTransactions', 'U') IS NOT NULL DROP TABLE dbo.ContributionTransactions;
IF OBJECT_ID('dbo.ContributionAccounts', 'U') IS NOT NULL DROP TABLE dbo.ContributionAccounts;
IF OBJECT_ID('dbo.SavingsTransactions', 'U') IS NOT NULL DROP TABLE dbo.SavingsTransactions;
IF OBJECT_ID('dbo.SavingsAccounts', 'U') IS NOT NULL DROP TABLE dbo.SavingsAccounts;
IF OBJECT_ID('dbo.Members', 'U') IS NOT NULL DROP TABLE dbo.Members;
IF OBJECT_ID('dbo.ReceiptCounter', 'U') IS NOT NULL DROP TABLE dbo.ReceiptCounter;
IF OBJECT_ID('dbo.SystemSettings', 'U') IS NOT NULL DROP TABLE dbo.SystemSettings;
IF OBJECT_ID('dbo.ErrorLogs', 'U') IS NOT NULL DROP TABLE dbo.ErrorLogs;
IF OBJECT_ID('dbo.AuditLogs', 'U') IS NOT NULL DROP TABLE dbo.AuditLogs;
IF OBJECT_ID('dbo.Users', 'U') IS NOT NULL DROP TABLE dbo.Users;
IF OBJECT_ID('dbo.Roles', 'U') IS NOT NULL DROP TABLE dbo.Roles;
GO

-- ============================================================================
-- 3. CORE & SECURITY TABLES: Roles, Users, Audit, Errors, Settings
-- ============================================================================

-- Roles: 5 target roles matching use case specifications
CREATE TABLE dbo.Roles (
    RoleId INT IDENTITY(1,1) PRIMARY KEY,
    RoleName NVARCHAR(50) NOT NULL UNIQUE,
    Description NVARCHAR(255) NULL
);
GO

-- Users: Internal cooperative personnel
CREATE TABLE dbo.Users (
    UserId INT IDENTITY(1,1) PRIMARY KEY,
    Username NVARCHAR(50) NOT NULL UNIQUE,
    PasswordHash NVARCHAR(255) NOT NULL,
    PasswordSalt NVARCHAR(255) NOT NULL,
    FullName NVARCHAR(100) NOT NULL,
    Email NVARCHAR(100) NULL,
    RoleId INT NOT NULL,
    IsActive BIT NOT NULL DEFAULT 1,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    LastLoginAt DATETIME2 NULL,
    CONSTRAINT FK_Users_Roles FOREIGN KEY (RoleId) REFERENCES dbo.Roles(RoleId)
);
GO

-- Activity Logs (Audit Trail): Tracks all critical operations
CREATE TABLE dbo.AuditLogs (
    LogId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NULL,
    Username NVARCHAR(50) NOT NULL,
    Action NVARCHAR(100) NOT NULL,       -- e.g. 'LOGIN', 'MEMBER_CREATE', 'SAVINGS_DEPOSIT'
    Module NVARCHAR(50) NOT NULL,       -- e.g. 'Security', 'Member Registry', 'Savings'
    Details NVARCHAR(MAX) NULL,
    IpAddress NVARCHAR(50) NULL DEFAULT '127.0.0.1',
    Timestamp DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_AuditLogs_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId)
);
GO

-- System Error Logs: For Super Admin troubleshooting
CREATE TABLE dbo.ErrorLogs (
    ErrorId INT IDENTITY(1,1) PRIMARY KEY,
    UserId INT NULL,
    Username NVARCHAR(50) NULL,
    ErrorMessage NVARCHAR(MAX) NOT NULL,
    StackTrace NVARCHAR(MAX) NULL,
    SourceModule NVARCHAR(100) NULL,
    OccurredAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ErrorLogs_Users FOREIGN KEY (UserId) REFERENCES dbo.Users(UserId)
);
GO

-- System Settings: Managed by Admin / Super Admin
CREATE TABLE dbo.SystemSettings (
    SettingKey NVARCHAR(50) PRIMARY KEY,
    SettingValue NVARCHAR(255) NOT NULL,
    Description NVARCHAR(255) NULL,
    UpdatedAt DATETIME2 NOT NULL DEFAULT GETDATE()
);
GO

-- Receipt Number Sequence Generator (Guarantees atomic, gapless OR numbers)
CREATE TABLE dbo.ReceiptCounter (
    YearNumber INT PRIMARY KEY,
    LastSequence INT NOT NULL DEFAULT 0
);
GO

-- ============================================================================
-- 4. MODULE 1: MEMBER REGISTRY
-- ============================================================================
CREATE TABLE dbo.Members (
    MemberId INT IDENTITY(1,1) PRIMARY KEY,
    MemberNo NVARCHAR(20) NOT NULL UNIQUE, -- Format: MEM-YYYY-XXXX
    FirstName NVARCHAR(50) NOT NULL,
    MiddleName NVARCHAR(50) NULL,
    LastName NVARCHAR(50) NOT NULL,
    Suffix NVARCHAR(10) NULL,
    BirthDate DATE NOT NULL,
    Gender NVARCHAR(10) NOT NULL CHECK (Gender IN ('Male', 'Female')),
    CivilStatus NVARCHAR(20) NOT NULL CHECK (CivilStatus IN ('Single', 'Married', 'Widowed', 'Separated')),
    ContactNo NVARCHAR(20) NOT NULL,
    Email NVARCHAR(100) NULL,
    Address NVARCHAR(255) NOT NULL,
    Occupation NVARCHAR(100) NULL,
    MonthlyIncome DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (MonthlyIncome >= 0.00),
    -- Archived members are NEVER deleted; their status is updated to 'Archived'
    MembershipStatus NVARCHAR(20) NOT NULL DEFAULT 'Active' CHECK (MembershipStatus IN ('Active', 'Inactive', 'Archived')),
    DateJoined DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CreatedBy INT NULL,
    CONSTRAINT FK_Members_Users FOREIGN KEY (CreatedBy) REFERENCES dbo.Users(UserId)
);
GO

-- ============================================================================
-- 5. MODULE 2: SAVINGS (Deposits and Withdrawals)
-- ============================================================================
CREATE TABLE dbo.SavingsAccounts (
    SavingsAccountId INT IDENTITY(1,1) PRIMARY KEY,
    MemberId INT NOT NULL UNIQUE,
    AccountNumber NVARCHAR(20) NOT NULL UNIQUE, -- Format: SAV-YYYY-XXXX
    Balance DECIMAL(18,2) NOT NULL DEFAULT 0.00,
    Status NVARCHAR(20) NOT NULL DEFAULT 'Active' CHECK (Status IN ('Active', 'Dormant', 'Closed')),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_SavingsAccounts_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    -- Balance must never drop below 0.00
    CONSTRAINT CK_Savings_NonNegativeBalance CHECK (Balance >= 0.00)
);
GO

CREATE TABLE dbo.SavingsTransactions (
    TransactionId INT IDENTITY(1,1) PRIMARY KEY,
    SavingsAccountId INT NOT NULL,
    TransactionType NVARCHAR(20) NOT NULL CHECK (TransactionType IN ('Deposit', 'Withdrawal')),
    Amount DECIMAL(18,2) NOT NULL CHECK (Amount > 0.00),
    BalanceAfter DECIMAL(18,2) NOT NULL CHECK (BalanceAfter >= 0.00),
    ReferenceNo NVARCHAR(50) NOT NULL UNIQUE,
    Remarks NVARCHAR(255) NULL,
    TransactedBy INT NOT NULL,
    TransactionDate DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_SavingsTx_Account FOREIGN KEY (SavingsAccountId) REFERENCES dbo.SavingsAccounts(SavingsAccountId),
    CONSTRAINT FK_SavingsTx_Users FOREIGN KEY (TransactedBy) REFERENCES dbo.Users(UserId)
);
GO

-- ============================================================================
-- 6. MODULE 3: CONTRIBUTIONS (Share Capital)
-- ============================================================================
CREATE TABLE dbo.ContributionAccounts (
    ContributionAccountId INT IDENTITY(1,1) PRIMARY KEY,
    MemberId INT NOT NULL UNIQUE,
    AccountNumber NVARCHAR(20) NOT NULL UNIQUE, -- Format: CAP-YYYY-XXXX
    TotalContributed DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (TotalContributed >= 0.00),
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ContributionAccounts_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId)
);
GO

CREATE TABLE dbo.ContributionTransactions (
    TransactionId INT IDENTITY(1,1) PRIMARY KEY,
    ContributionAccountId INT NOT NULL,
    Amount DECIMAL(18,2) NOT NULL CHECK (Amount > 0.00),
    TotalAfter DECIMAL(18,2) NOT NULL CHECK (TotalAfter >= 0.00),
    OfficialReceiptNo NVARCHAR(30) NOT NULL UNIQUE, -- Format: OR-YYYY-XXXXXX
    Remarks NVARCHAR(255) NULL,
    TransactedBy INT NOT NULL,
    TransactionDate DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_ContribTx_Account FOREIGN KEY (ContributionAccountId) REFERENCES dbo.ContributionAccounts(ContributionAccountId),
    CONSTRAINT FK_ContribTx_Users FOREIGN KEY (TransactedBy) REFERENCES dbo.Users(UserId)
);
GO

-- ============================================================================
-- 7. MODULE 4: LOANS & AMORTIZATION SCHEDULE
-- ============================================================================
CREATE TABLE dbo.Loans (
    LoanId INT IDENTITY(1,1) PRIMARY KEY,
    MemberId INT NOT NULL,
    LoanNo NVARCHAR(20) NOT NULL UNIQUE, -- Format: LN-YYYY-XXXX
    PrincipalAmount DECIMAL(18,2) NOT NULL CHECK (PrincipalAmount > 0.00),
    AnnualInterestRate DECIMAL(5,2) NOT NULL CHECK (AnnualInterestRate >= 0.00), -- e.g. 6.00 for 6%
    TermMonths INT NOT NULL CHECK (TermMonths > 0),
    PaymentFrequency NVARCHAR(20) NOT NULL CHECK (PaymentFrequency IN ('Monthly', 'Semi-Monthly', 'Weekly')),
    TotalInterest DECIMAL(18,2) NOT NULL DEFAULT 0.00,
    TotalPayable DECIMAL(18,2) NOT NULL DEFAULT 0.00,
    OutstandingBalance DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (OutstandingBalance >= 0.00),
    ApplicationDate DATE NOT NULL DEFAULT CAST(GETDATE() AS DATE),
    Purpose NVARCHAR(255) NOT NULL,
    Status NVARCHAR(20) NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Approved', 'Rejected', 'Released', 'Completed')),
    ReviewedBy INT NULL,
    ReviewedAt DATETIME2 NULL,
    ApprovedBy INT NULL,
    ApprovedAt DATETIME2 NULL,
    ReleasedBy INT NULL,
    ReleasedAt DATETIME2 NULL,
    RejectionReason NVARCHAR(255) NULL,
    CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
    CONSTRAINT FK_Loans_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
    CONSTRAINT FK_Loans_ReviewedBy FOREIGN KEY (ReviewedBy) REFERENCES dbo.Users(UserId),
    CONSTRAINT FK_Loans_ApprovedBy FOREIGN KEY (ApprovedBy) REFERENCES dbo.Users(UserId),
    CONSTRAINT FK_Loans_ReleasedBy FOREIGN KEY (ReleasedBy) REFERENCES dbo.Users(UserId)
);
GO

CREATE TABLE dbo.LoanSchedules (
    ScheduleId INT IDENTITY(1,1) PRIMARY KEY,
    LoanId INT NOT NULL,
    InstallmentNo INT NOT NULL,
    DueDate DATE NOT NULL,
    PrincipalDue DECIMAL(18,2) NOT NULL CHECK (PrincipalDue >= 0.00),
    InterestDue DECIMAL(18,2) NOT NULL CHECK (InterestDue >= 0.00),
    TotalDue DECIMAL(18,2) NOT NULL CHECK (TotalDue >= 0.00),
    AmountPaid DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (AmountPaid >= 0.00),
    Status NVARCHAR(20) NOT NULL DEFAULT 'Pending' CHECK (Status IN ('Pending', 'Partially Paid', 'Paid')),
    PaidAt DATETIME2 NULL,
    CONSTRAINT FK_LoanSchedules_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
    CONSTRAINT UQ_Loan_Installment UNIQUE (LoanId, InstallmentNo)
);
GO

-- ============================================================================
-- 8. MODULE 5: COLLECTIONS (Loan Repayments & Receipts)
-- ============================================================================
CREATE TABLE dbo.LoanPayments (
    PaymentId INT IDENTITY(1,1) PRIMARY KEY,
    LoanId INT NOT NULL,
    ScheduleId INT NULL,
    OfficialReceiptNo NVARCHAR(30) NOT NULL UNIQUE, -- Format: OR-YYYY-XXXXXX
    AmountPaid DECIMAL(18,2) NOT NULL CHECK (AmountPaid > 0.00),
    PrincipalPaid DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (PrincipalPaid >= 0.00),
    InterestPaid DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (InterestPaid >= 0.00),
    PenaltyPaid DECIMAL(18,2) NOT NULL DEFAULT 0.00 CHECK (PenaltyPaid >= 0.00),
    PaymentDate DATETIME2 NOT NULL DEFAULT GETDATE(),
    CollectedBy INT NOT NULL,
    Remarks NVARCHAR(255) NULL,
    CONSTRAINT FK_LoanPayments_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
    CONSTRAINT FK_LoanPayments_Schedule FOREIGN KEY (ScheduleId) REFERENCES dbo.LoanSchedules(ScheduleId),
    CONSTRAINT FK_LoanPayments_Users FOREIGN KEY (CollectedBy) REFERENCES dbo.Users(UserId)
);
GO

-- ============================================================================
-- 9. SEED DATA: Roles, Users, System Settings, Initial Members
-- ============================================================================

-- Roles
INSERT INTO dbo.Roles (RoleName, Description) VALUES
('Super Admin', 'Programmer: Manages admin accounts, database backup/restore, deploy SQL updates, error logs'),
('Admin', 'Owner: User account/role management, audit logs, system settings'),
('Cooperative Manager', 'Member profiles, monitoring of loans and collections, financial reports'),
('Loan Officer', 'Credit committee: Loan application review, amortization calculation, approve/reject, release'),
('Accountant / Teller', 'Savings deposits/withdrawals, contributions, loan payment collections, receipts, financial reports');
GO

-- Seed Accounts for all 5 roles:
-- Default Password for ALL seed accounts is: Admin123!
-- PBKDF2 Parameters: HMAC-SHA256, 100,000 iterations, 16-byte salt, 32-byte key
-- Salt (Base64): QUFBQUFBQUFBQUFBQUFBQQ==
-- Hash (Base64): Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=

INSERT INTO dbo.Users (Username, PasswordHash, PasswordSalt, FullName, Email, RoleId, IsActive) VALUES
('superadmin',  'Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=', 'QUFBQUFBQUFBQUFBQUFBQQ==', 'Super Admin Programmer', 'programmer@krcoop.local', 1, 1),
('admin',       'Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=', 'QUFBQUFBQUFBQUFBQUFBQQ==', 'Cooperative Board Admin', 'admin@krcoop.local', 2, 1),
('manager',     'Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=', 'QUFBQUFBQUFBQUFBQUFBQQ==', 'Maria Santos (Manager)', 'manager@krcoop.local', 3, 1),
('loanofficer', 'Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=', 'QUFBQUFBQUFBQUFBQUFBQQ==', 'Juan Dela Cruz (Loan Officer)', 'loans@krcoop.local', 4, 1),
('teller',      'Vyfnn9TGvI7LKVnMK9IwZ/h4lq0Alz2q/eiS+ppLKgE=', 'QUFBQUFBQUFBQUFBQUFBQQ==', 'Ana Reyes (Teller/Accountant)', 'teller@krcoop.local', 5, 1);
GO

-- System Settings
INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description) VALUES
('AppVersion', '1.0.0', 'Current desktop application build version'),
('DatabaseVersion', '1.0.0', 'Current database schema release version'),
('CooperativeName', 'Kr Cooperative Financial & Credit Federation', 'Official registered cooperative trade name'),
('CurrencySymbol', 'PHP', 'Standard currency denomination (Philippine Peso)'),
('DefaultAnnualInterestRate', '6.00', 'Standard annual interest rate percentage for regular loans'),
('MinSavingsOpeningDeposit', '500.00', 'Minimum initial deposit required to open a savings account'),
('MinShareCapitalContribution', '1000.00', 'Minimum initial share capital contribution for membership');
GO

-- Initialize Receipt Counter for the current year
INSERT INTO dbo.ReceiptCounter (YearNumber, LastSequence) VALUES (YEAR(GETDATE()), 0);
GO

-- Initial Sample Members (for immediate testing in future phases)
INSERT INTO dbo.Members (MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender, CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedBy) VALUES
('MEM-2026-0001', 'Roberto', 'Carlos', 'Dizon', NULL, '1988-05-14', 'Male', 'Married', '09171234567', 'roberto.dizon@example.com', 'Barangay San Jose, City Proper', 'Agronomist / Farmer', 35000.00, 'Active', '2026-01-10', 1),
('MEM-2026-0002', 'Elena', 'Bautista', 'Mercado', NULL, '1992-09-22', 'Female', 'Single', '09289876543', 'elena.mercado@example.com', 'Poblacion Uno, Market Site', 'Small Business Owner', 42000.00, 'Active', '2026-01-15', 1);
GO

-- Initialize their Savings & Contribution Accounts automatically
INSERT INTO dbo.SavingsAccounts (MemberId, AccountNumber, Balance, Status) VALUES
(1, 'SAV-2026-0001', 2500.00, 'Active'),
(2, 'SAV-2026-0002', 5000.00, 'Active');
GO

INSERT INTO dbo.ContributionAccounts (MemberId, AccountNumber, TotalContributed) VALUES
(1, 'CAP-2026-0001', 5000.00),
(2, 'CAP-2026-0002', 10000.00);
GO

-- Initial Audit Log entry
INSERT INTO dbo.AuditLogs (UserId, Username, Action, Module, Details) VALUES
(1, 'superadmin', 'DATABASE_INITIALIZATION', 'System', 'KrCoopDB schema initialized with seed roles, administrator accounts, and sample members.');
GO

PRINT '=======================================================';
PRINT 'KrCoopDB database created and seeded successfully!';
PRINT 'Default user credentials created:';
PRINT '  - superadmin  / Admin123! (Super Admin)';
PRINT '  - admin       / Admin123! (Admin)';
PRINT '  - manager     / Admin123! (Cooperative Manager)';
PRINT '  - loanofficer / Admin123! (Loan Officer)';
PRINT '  - teller      / Admin123! (Accountant / Teller)';
PRINT '=======================================================';
GO