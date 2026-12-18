using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace KrCoop.Data
{
    /// <summary>
    /// Local SQLite offline-first database (%LocalAppData%\KrCoop\krcoop_local.db).
    /// Uses WAL journaling for crash/power-loss durability and Windows DPAPI for sensitive payloads.
    /// </summary>
    public static class LocalDb
    {
        private static readonly object _initLock = new();
        private static bool _initialized;

        public static string DbDirectory =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KrCoop");

        public static string DbPath => Path.Combine(DbDirectory, "krcoop_local.db");

        public static string ConnectionString =>
            new SqliteConnectionStringBuilder
            {
                DataSource = DbPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Cache = SqliteCacheMode.Shared
            }.ToString();

        public static void Initialize()
        {
            if (_initialized) return;
            lock (_initLock)
            {
                if (_initialized) return;

                Directory.CreateDirectory(DbDirectory);
                using var conn = GetOpenConnection();

                // WAL mode survives crashes and unexpected power loss cleanly
                using (var pragma = conn.CreateCommand())
                {
                    pragma.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA foreign_keys=ON;";
                    pragma.ExecuteNonQuery();
                }

                string schema = @"
                    CREATE TABLE IF NOT EXISTS SyncMetadata (
                        Key TEXT PRIMARY KEY,
                        Value TEXT NOT NULL,
                        UpdatedAt TEXT NOT NULL
                    );

                    CREATE TABLE IF NOT EXISTS SyncQueue (
                        QueueId INTEGER PRIMARY KEY AUTOINCREMENT,
                        OperationId TEXT NOT NULL UNIQUE,
                        EntityType TEXT NOT NULL,
                        EntityId TEXT NOT NULL,
                        Operation TEXT NOT NULL,
                        Payload TEXT NOT NULL,
                        Timestamp TEXT NOT NULL,
                        UserId INTEGER NOT NULL,
                        RoleName TEXT NOT NULL,
                        TerminalId TEXT NOT NULL,
                        RetryCount INTEGER NOT NULL DEFAULT 0,
                        Status TEXT NOT NULL DEFAULT 'pending',
                        ErrorMessage TEXT NULL,
                        NextRetryAt TEXT NULL
                    );

                    CREATE TABLE IF NOT EXISTS LocalIdMap (
                        EntityType TEXT NOT NULL,
                        LocalId INTEGER NOT NULL,
                        ServerId INTEGER NOT NULL,
                        OfficialNo TEXT NULL,
                        MappedAt TEXT NOT NULL,
                        PRIMARY KEY (EntityType, LocalId)
                    );

                    CREATE TABLE IF NOT EXISTS LocalRoles (
                        RoleId INTEGER PRIMARY KEY,
                        RoleName TEXT NOT NULL UNIQUE,
                        Description TEXT NULL
                    );

                    CREATE TABLE IF NOT EXISTS LocalUsers (
                        UserId INTEGER PRIMARY KEY,
                        Username TEXT NOT NULL UNIQUE,
                        PasswordHash TEXT NOT NULL,
                        PasswordSalt TEXT NOT NULL,
                        FullName TEXT NOT NULL,
                        Email TEXT NULL,
                        RoleId INTEGER NOT NULL,
                        RoleName TEXT NOT NULL,
                        IsActive INTEGER NOT NULL DEFAULT 1,
                        LastOnlineLogin TEXT NULL
                    );

                    CREATE TABLE IF NOT EXISTS LocalMembers (
                        MemberId INTEGER PRIMARY KEY,
                        LocalUuid TEXT NULL,
                        MemberNo TEXT NOT NULL,
                        FirstName TEXT NOT NULL,
                        MiddleName TEXT NULL,
                        LastName TEXT NOT NULL,
                        Suffix TEXT NULL,
                        BirthDate TEXT NOT NULL,
                        Gender TEXT NOT NULL,
                        CivilStatus TEXT NOT NULL,
                        ContactNo TEXT NOT NULL,
                        Email TEXT NULL,
                        Address TEXT NOT NULL,
                        Occupation TEXT NULL,
                        MonthlyIncome REAL NOT NULL DEFAULT 0,
                        MembershipStatus TEXT NOT NULL DEFAULT 'Active',
                        DateJoined TEXT NOT NULL,
                        CreatedAt TEXT NOT NULL,
                        CreatedBy INTEGER NOT NULL DEFAULT 1,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced',
                        UpdatedAt TEXT NOT NULL DEFAULT '',
                        Version INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE IF NOT EXISTS LocalSavingsAccounts (
                        SavingsAccountId INTEGER PRIMARY KEY,
                        MemberId INTEGER NOT NULL,
                        AccountNumber TEXT NOT NULL,
                        Balance REAL NOT NULL DEFAULT 0,
                        Status TEXT NOT NULL DEFAULT 'Active',
                        MemberNo TEXT NULL,
                        FullName TEXT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced'
                    );

                    CREATE TABLE IF NOT EXISTS LocalContributionAccounts (
                        ContributionAccountId INTEGER PRIMARY KEY,
                        MemberId INTEGER NOT NULL,
                        AccountNumber TEXT NOT NULL,
                        TotalContributed REAL NOT NULL DEFAULT 0,
                        MemberNo TEXT NULL,
                        FullName TEXT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced'
                    );

                    CREATE TABLE IF NOT EXISTS LocalLoans (
                        LoanId INTEGER PRIMARY KEY,
                        LocalUuid TEXT NULL,
                        MemberId INTEGER NOT NULL,
                        LoanNumber TEXT NOT NULL,
                        MemberNo TEXT NULL,
                        FullName TEXT NULL,
                        LoanType TEXT NOT NULL,
                        PrincipalAmount REAL NOT NULL,
                        InterestRate REAL NOT NULL,
                        TermMonths INTEGER NOT NULL,
                        MonthlyAmortization REAL NOT NULL,
                        TotalPayable REAL NOT NULL,
                        TotalPaid REAL NOT NULL DEFAULT 0,
                        RemainingBalance REAL NOT NULL DEFAULT 0,
                        Status TEXT NOT NULL DEFAULT 'Pending',
                        ApplicationDate TEXT NOT NULL,
                        ApprovedDate TEXT NULL,
                        ReleaseDate TEXT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced',
                        Version INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE IF NOT EXISTS LocalLoanSchedules (
                        ScheduleId INTEGER PRIMARY KEY,
                        LoanId INTEGER NOT NULL,
                        InstallmentNo INTEGER NOT NULL,
                        DueDate TEXT NOT NULL,
                        PrincipalDue REAL NOT NULL,
                        InterestDue REAL NOT NULL,
                        TotalDue REAL NOT NULL,
                        AmountPaid REAL NOT NULL DEFAULT 0,
                        Status TEXT NOT NULL DEFAULT 'Unpaid',
                        PaidDate TEXT NULL
                    );

                    CREATE TABLE IF NOT EXISTS LocalAuditLogs (
                        LogId INTEGER PRIMARY KEY AUTOINCREMENT,
                        Username TEXT NOT NULL,
                        Action TEXT NOT NULL,
                        Module TEXT NOT NULL,
                        Details TEXT NULL,
                        Timestamp TEXT NOT NULL,
                        Synced INTEGER NOT NULL DEFAULT 1
                    );

                    CREATE TABLE IF NOT EXISTS LocalSystemSettings (
                        SettingKey TEXT PRIMARY KEY,
                        SettingValue TEXT NOT NULL,
                        Description TEXT NULL,
                        UpdatedAt TEXT NOT NULL
                    );

                    CREATE TABLE IF NOT EXISTS LocalSavingsTransactions (
                        TransactionId INTEGER PRIMARY KEY,
                        SavingsAccountId INTEGER NOT NULL,
                        TransactionType TEXT NOT NULL,
                        Amount REAL NOT NULL,
                        BalanceAfter REAL NOT NULL,
                        ReferenceNo TEXT NOT NULL,
                        Remarks TEXT NULL,
                        TransactedBy INTEGER NOT NULL,
                        TransactedByName TEXT NULL,
                        TransactionDate TEXT NOT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced'
                    );

                    CREATE TABLE IF NOT EXISTS LocalContributionTransactions (
                        TransactionId INTEGER PRIMARY KEY,
                        ContributionAccountId INTEGER NOT NULL,
                        Amount REAL NOT NULL,
                        TotalAfter REAL NOT NULL,
                        OfficialReceiptNo TEXT NOT NULL,
                        Remarks TEXT NULL,
                        TransactedBy INTEGER NOT NULL,
                        TransactedByName TEXT NULL,
                        TransactionDate TEXT NOT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced'
                    );

                    CREATE TABLE IF NOT EXISTS LocalLoanPayments (
                        PaymentId INTEGER PRIMARY KEY,
                        LoanId INTEGER NOT NULL,
                        OfficialReceiptNo TEXT NOT NULL,
                        PaymentDate TEXT NOT NULL,
                        TotalAmountPaid REAL NOT NULL,
                        PrincipalPaid REAL NOT NULL,
                        InterestPaid REAL NOT NULL,
                        PenaltyPaid REAL NOT NULL,
                        PaymentMode TEXT NOT NULL,
                        ReceivedBy INTEGER NOT NULL,
                        LoanNumber TEXT NULL,
                        MemberNo TEXT NULL,
                        MemberFullName TEXT NULL,
                        TellerName TEXT NULL,
                        SyncStatus TEXT NOT NULL DEFAULT 'Synced'
                    );
                ";

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = schema;
                    cmd.ExecuteNonQuery();
                }

                bool hasNextRetryAt = false;
                using (var pragmaCols = conn.CreateCommand())
                {
                    pragmaCols.CommandText = "PRAGMA table_info(SyncQueue);";
                    using var reader = pragmaCols.ExecuteReader();
                    while (reader.Read())
                    {
                        if (string.Equals(reader.GetString(1), "NextRetryAt", StringComparison.OrdinalIgnoreCase))
                        {
                            hasNextRetryAt = true;
                            break;
                        }
                    }
                }

                if (!hasNextRetryAt)
                {
                    using var alter = conn.CreateCommand();
                    alter.CommandText = "ALTER TABLE SyncQueue ADD COLUMN NextRetryAt TEXT NULL;";
                    alter.ExecuteNonQuery();
                }

                _initialized = true;
            }
        }

        public static SqliteConnection GetOpenConnection()
        {
            var conn = new SqliteConnection(ConnectionString);
            conn.Open();
            return conn;
        }

        public static string GetMetadata(string key, string fallback = "")
        {
            Initialize();
            using var conn = GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT Value FROM SyncMetadata WHERE Key = @k;";
            cmd.Parameters.AddWithValue("@k", key);
            return cmd.ExecuteScalar()?.ToString() ?? fallback;
        }

        public static void SetMetadata(string key, string value)
        {
            Initialize();
            using var conn = GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO SyncMetadata (Key, Value, UpdatedAt) VALUES (@k, @v, @ts)
                ON CONFLICT(Key) DO UPDATE SET Value = @v, UpdatedAt = @ts;";
            cmd.Parameters.AddWithValue("@k", key);
            cmd.Parameters.AddWithValue("@v", value);
            cmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }

        public static int GetPendingSyncCount()
        {
            try
            {
                Initialize();
                using var conn = GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT COUNT(*) FROM SyncQueue WHERE Status IN ('pending', 'syncing', 'failed', 'conflict');";
                return Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            }
            catch
            {
                return 0;
            }
        }

        public static string ProtectString(string plainText)
        {
            if (string.IsNullOrEmpty(plainText)) return "";
            try
            {
                byte[] data = Encoding.UTF8.GetBytes(plainText);
                byte[] encrypted = ProtectedData.Protect(data, null, DataProtectionScope.CurrentUser);
                return Convert.ToBase64String(encrypted);
            }
            catch
            {
                return plainText;
            }
        }

        public static string UnprotectString(string cipherText)
        {
            if (string.IsNullOrEmpty(cipherText)) return "";
            try
            {
                byte[] data = Convert.FromBase64String(cipherText);
                byte[] decrypted = ProtectedData.Unprotect(data, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(decrypted);
            }
            catch
            {
                return cipherText;
            }
        }
    }
}
