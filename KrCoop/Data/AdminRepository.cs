using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Data
{
    public class AdminRepository
    {
        // ==========================================
        // 1. USERS: Get All Users
        // ==========================================
        public DataTable GetAllUsers(string search = "")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAllUsersFromLocalDb(search);

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT U.UserId, U.Username, U.FullName, U.Email,
                               R.RoleId, R.RoleName,
                               U.IsActive, U.CreatedAt
                        FROM dbo.Users U
                        INNER JOIN dbo.Roles R ON U.RoleId = R.RoleId
                        WHERE (@Search = '' 
                               OR U.Username LIKE @LikeSearch 
                               OR U.FullName LIKE @LikeSearch 
                               OR U.Email LIKE @LikeSearch 
                               OR R.RoleName LIKE @LikeSearch)
                        ORDER BY U.UserId ASC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached users.");
                return GetAllUsersFromLocalDb(search);
            }
        }

        // ==========================================
        // 2. USERS: Create Staff User (Salted Hash)
        // ==========================================
        public void CreateUser(string username, string rawPassword, string fullName, string email, int roleId)
        {
            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(rawPassword))
                throw new ArgumentException("Username and Password are required.");

            // Uses out parameters matching PasswordHasher
            PasswordHasher.HashPassword(rawPassword, out string salt, out string hash);

            using (var conn = Db.GetOpenConnection())
            {
                // Verify uniqueness
                string checkSql = "SELECT COUNT(*) FROM dbo.Users WHERE Username = @Username;";
                using (var checkCmd = new SqlCommand(checkSql, conn))
                {
                    checkCmd.Parameters.AddWithValue("@Username", username.Trim());
                    if (Convert.ToInt32(checkCmd.ExecuteScalar()) > 0)
                        throw new InvalidOperationException($"Username '{username}' is already taken.");
                }

                string insertSql = @"
                    INSERT INTO dbo.Users (RoleId, Username, PasswordHash, PasswordSalt, FullName, Email, IsActive, CreatedAt)
                    VALUES (@RoleId, @Username, @Hash, @Salt, @FullName, @Email, 1, GETDATE());";

                using (var cmd = new SqlCommand(insertSql, conn))
                {
                    cmd.Parameters.AddWithValue("@RoleId", roleId);
                    cmd.Parameters.AddWithValue("@Username", username.Trim());
                    cmd.Parameters.AddWithValue("@Hash", hash);
                    cmd.Parameters.AddWithValue("@Salt", salt);
                    cmd.Parameters.AddWithValue("@FullName", fullName.Trim());
                    cmd.Parameters.AddWithValue("@Email", (object?)email.Trim() ?? DBNull.Value);
                    cmd.ExecuteNonQuery();
                }

                AuditLogger.Log("USER_CREATED", "Administration", $"Created new user account '{username}' with Role ID {roleId}.");
            }
        }

        // ==========================================
        // 3. USERS: Update Profile & Role
        // ==========================================
        public void UpdateUser(int userId, string fullName, string email, int roleId, bool isActive)
        {
            using (var conn = Db.GetOpenConnection())
            {
                string sql = @"
                    UPDATE dbo.Users
                    SET FullName = @FullName, Email = @Email, RoleId = @RoleId, IsActive = @IsActive
                    WHERE UserId = @UserId;";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@FullName", fullName.Trim());
                    cmd.Parameters.AddWithValue("@Email", (object?)email.Trim() ?? DBNull.Value);
                    cmd.Parameters.AddWithValue("@RoleId", roleId);
                    cmd.Parameters.AddWithValue("@IsActive", isActive);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.ExecuteNonQuery();
                }

                AuditLogger.Log("USER_UPDATED", "Administration", $"Updated profile/status for User ID #{userId}.");
            }
        }

        // ==========================================
        // 4. USERS: Reset Password
        // ==========================================
        public void ResetPassword(int userId, string newRawPassword)
        {
            if (string.IsNullOrWhiteSpace(newRawPassword))
                throw new ArgumentException("Password cannot be blank.");

            // Uses out parameters matching PasswordHasher
            PasswordHasher.HashPassword(newRawPassword, out string salt, out string hash);

            using (var conn = Db.GetOpenConnection())
            {
                string sql = @"
                    UPDATE dbo.Users
                    SET PasswordHash = @Hash, PasswordSalt = @Salt
                    WHERE UserId = @UserId;";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@Hash", hash);
                    cmd.Parameters.AddWithValue("@Salt", salt);
                    cmd.Parameters.AddWithValue("@UserId", userId);
                    cmd.ExecuteNonQuery();
                }

                AuditLogger.Log("PASSWORD_RESET", "Administration", $"Reset password for User ID #{userId}.");
            }
        }

        // ==========================================
        // 5. AUDIT TRAIL: Get Filtered Logs
        // ==========================================
        public DataTable GetAuditLogs(string search = "", string moduleFilter = "All")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAuditLogsFromLocalDb(search, moduleFilter);

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT LogId, 
                               CONVERT(VARCHAR(19), Timestamp, 120) AS [Timestamp],
                               Username, Action, Module, Details, IpAddress AS [Workstation]
                        FROM dbo.AuditLogs
                        WHERE (@ModuleFilter = 'All' OR Module = @ModuleFilter)
                          AND (@Search = '' 
                               OR Username LIKE @LikeSearch 
                               OR Action LIKE @LikeSearch 
                               OR Details LIKE @LikeSearch 
                               OR IpAddress LIKE @LikeSearch)
                        ORDER BY LogId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@ModuleFilter", moduleFilter);
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached & offline audit logs.");
                return GetAuditLogsFromLocalDb(search, moduleFilter);
            }
        }

        private static bool IsLocalSqlServer()
        {
            string srv = Db.ServerName?.Trim() ?? "";
            return srv.Contains("localdb", StringComparison.OrdinalIgnoreCase)
                || srv.StartsWith(".", StringComparison.Ordinal)
                || srv.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
                || srv.StartsWith("127.0.0.1", StringComparison.Ordinal);
        }

        // ==========================================
        // 6. BACKUP: Execute SQL Server Native Backup
        // ==========================================
        public void BackupDatabase(string destinationFilePath)
        {
            if (!IsLocalSqlServer())
                throw new InvalidOperationException(
                    $"Native .BAK disk backup is only supported on LocalDB / local SQL Server. " +
                    $"For cloud hosting ({Db.ServerName}), use the Backups tab in your MonsterASP.NET Control Panel.");

            string safeDb = Db.DatabaseName.Replace("]", "]]");
            using (var conn = Db.GetOpenConnection())
            {
                string sql = $@"
                    BACKUP DATABASE [{safeDb}]
                    TO DISK = @DestPath
                    WITH FORMAT, MEDIANAME = 'KrCoopBackups', NAME = 'Full Backup of {safeDb}';";

                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.CommandTimeout = 120;
                    cmd.Parameters.AddWithValue("@DestPath", destinationFilePath);
                    cmd.ExecuteNonQuery();
                }

                AuditLogger.Log("DATABASE_BACKUP", "System", $"Full database backup created at: {destinationFilePath}.");
            }
        }

        // ==========================================
        // 7. SYSTEM SETTINGS & ERROR LOGS
        // ==========================================
        public const string HighRiskOfflineSettingKey = "AllowOfflineHighRiskActions";

        public static bool IsHighRiskOfflineAllowed()
        {
            try
            {
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = "SELECT SettingValue FROM LocalSystemSettings WHERE SettingKey = @k;";
                cmd.Parameters.AddWithValue("@k", HighRiskOfflineSettingKey);
                var val = cmd.ExecuteScalar()?.ToString();
                if (string.IsNullOrWhiteSpace(val)) return true; // Enabled by default
                return !string.Equals(val.Trim(), "false", StringComparison.OrdinalIgnoreCase) && val.Trim() != "0";
            }
            catch
            {
                return true;
            }
        }

        public DataTable GetSystemSettings()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetSystemSettingsFromLocalDb();

            try
            {
                var dt = new DataTable();
                using var conn = Db.GetOpenConnection();

                // Ensure high-risk offline policy setting exists (enabled by default)
                using (var ensureCmd = new SqlCommand(@"
                    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = @Key)
                    INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                    VALUES (@Key, 'true', 'Allow high-risk actions (loan release & large withdrawals >= 10,000) while offline.', GETDATE());", conn))
                {
                    ensureCmd.Parameters.AddWithValue("@Key", HighRiskOfflineSettingKey);
                    ensureCmd.ExecuteNonQuery();
                }

                using var da = new SqlDataAdapter("SELECT SettingKey, SettingValue, Description, UpdatedAt FROM dbo.SystemSettings ORDER BY SettingKey;", conn);
                da.Fill(dt);

                // Mirror to LocalSystemSettings
                LocalDb.Initialize();
                using var lconn = LocalDb.GetOpenConnection();
                foreach (DataRow row in dt.Rows)
                {
                    using var lcmd = lconn.CreateCommand();
                    lcmd.CommandText = @"
                        INSERT OR REPLACE INTO LocalSystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                        VALUES (@k, @v, @d, @u);";
                    lcmd.Parameters.AddWithValue("@k", row["SettingKey"].ToString() ?? "");
                    lcmd.Parameters.AddWithValue("@v", row["SettingValue"].ToString() ?? "");
                    lcmd.Parameters.AddWithValue("@d", row["Description"] == DBNull.Value ? "" : row["Description"].ToString()!);
                    lcmd.Parameters.AddWithValue("@u", DateTime.Now.ToString("O"));
                    lcmd.ExecuteNonQuery();
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached system settings.");
                return GetSystemSettingsFromLocalDb();
            }
        }

        public void UpdateSystemSetting(string key, string value)
        {
            using var conn = Db.GetOpenConnection();
            using var cmd = new SqlCommand("UPDATE dbo.SystemSettings SET SettingValue = @Val, UpdatedAt = GETDATE() WHERE SettingKey = @Key;", conn);
            cmd.Parameters.AddWithValue("@Val", value.Trim());
            cmd.Parameters.AddWithValue("@Key", key);
            cmd.ExecuteNonQuery();

            LocalDb.Initialize();
            using (var lconn = LocalDb.GetOpenConnection())
            using (var lcmd = lconn.CreateCommand())
            {
                lcmd.CommandText = "UPDATE LocalSystemSettings SET SettingValue = @v, UpdatedAt = @u WHERE SettingKey = @k;";
                lcmd.Parameters.AddWithValue("@v", value.Trim());
                lcmd.Parameters.AddWithValue("@u", DateTime.Now.ToString("O"));
                lcmd.Parameters.AddWithValue("@k", key);
                lcmd.ExecuteNonQuery();
            }

            AuditLogger.Log("SETTING_UPDATED", "Administration", $"Updated system setting '{key}' to '{value.Trim()}'.");
        }

        private DataTable GetAllUsersFromLocalDb(string search)
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("UserId", typeof(int));
            dt.Columns.Add("Username", typeof(string));
            dt.Columns.Add("FullName", typeof(string));
            dt.Columns.Add("Email", typeof(string));
            dt.Columns.Add("RoleId", typeof(int));
            dt.Columns.Add("RoleName", typeof(string));
            dt.Columns.Add("IsActive", typeof(bool));
            dt.Columns.Add("CreatedAt", typeof(DateTime));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT UserId, Username, FullName, COALESCE(Email, ''), RoleId, RoleName, IsActive, COALESCE(LastOnlineLogin, '')
                FROM LocalUsers
                WHERE (@s = '' OR Username LIKE @like OR FullName LIKE @like OR Email LIKE @like OR RoleName LIKE @like)
                ORDER BY UserId ASC;";
            cmd.Parameters.AddWithValue("@s", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                dt.Rows.Add(
                    r.GetInt32(0),
                    r.GetString(1),
                    r.GetString(2),
                    r.GetString(3),
                    r.GetInt32(4),
                    r.GetString(5),
                    r.GetInt32(6) != 0,
                    DateTime.TryParse(r.GetString(7), out var d) ? d : DateTime.Now
                );
            }
            return dt;
        }

        private DataTable GetAuditLogsFromLocalDb(string search, string moduleFilter)
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("LogId", typeof(long));
            dt.Columns.Add("Timestamp", typeof(string));
            dt.Columns.Add("Username", typeof(string));
            dt.Columns.Add("Action", typeof(string));
            dt.Columns.Add("Module", typeof(string));
            dt.Columns.Add("Details", typeof(string));
            dt.Columns.Add("Workstation", typeof(string));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT LogId, Timestamp, Username, Action, Module, COALESCE(Details, ''), CASE WHEN Synced = 0 THEN 'Offline (Pending Sync)' ELSE 'Local Cache' END
                FROM LocalAuditLogs
                WHERE (@m = 'All' OR Module = @m)
                  AND (@s = '' OR Username LIKE @like OR Action LIKE @like OR Details LIKE @like)
                ORDER BY LogId DESC;";
            cmd.Parameters.AddWithValue("@m", moduleFilter);
            cmd.Parameters.AddWithValue("@s", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string ts = DateTime.TryParse(r.GetString(1), out var parsed) ? parsed.ToString("yyyy-MM-dd HH:mm:ss") : r.GetString(1);
                dt.Rows.Add(r.GetInt64(0), ts, r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetString(6));
            }
            return dt;
        }

        private DataTable GetSystemSettingsFromLocalDb()
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("SettingKey", typeof(string));
            dt.Columns.Add("SettingValue", typeof(string));
            dt.Columns.Add("Description", typeof(string));
            dt.Columns.Add("UpdatedAt", typeof(DateTime));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT SettingKey, SettingValue, COALESCE(Description, ''), UpdatedAt FROM LocalSystemSettings ORDER BY SettingKey;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                dt.Rows.Add(
                    r.GetString(0),
                    r.GetString(1),
                    r.GetString(2),
                    DateTime.TryParse(r.GetString(3), out var d) ? d : DateTime.Now
                );
            }
            return dt;
        }

        public DataTable GetErrorLogs()
        {
            var dt = new DataTable();
            dt.Columns.Add("ErrorId", typeof(int));
            dt.Columns.Add("Username", typeof(string));
            dt.Columns.Add("SourceModule", typeof(string));
            dt.Columns.Add("ErrorMessage", typeof(string));
            dt.Columns.Add("OccurredAt", typeof(DateTime));

            if (!ConnectionMonitor.IsOnline || !Db.IsRemoteHostReachable(2000))
            {
                if (ConnectionMonitor.IsOnline)
                    ConnectionMonitor.SetOffline("Database unreachable — error logs unavailable offline.");
                return dt;
            }

            try
            {
                using var conn = Db.GetOpenConnection();
                using var da = new SqlDataAdapter("SELECT TOP 50 ErrorId, Username, SourceModule, ErrorMessage, OccurredAt FROM dbo.ErrorLogs ORDER BY ErrorId DESC;", conn);
                da.Fill(dt);
                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — error logs unavailable offline.");
                return dt;
            }
        }

        public void RunDailyAutoBackupIfDue()
        {
            if (!IsLocalSqlServer())
                return;

            try
            {
                using var conn = Db.GetOpenConnection();
                using (var checkCmd = new SqlCommand("SELECT COUNT(*) FROM dbo.AuditLogs WHERE Action = 'DATABASE_BACKUP' AND CAST(Timestamp AS DATE) = CAST(GETDATE() AS DATE);", conn))
                {
                    if (Convert.ToInt32(checkCmd.ExecuteScalar() ?? 0) > 0)
                        return;
                }

                string folder = @"C:\KrCoopBackups";
                if (!System.IO.Directory.Exists(folder))
                    System.IO.Directory.CreateDirectory(folder);

                string path = System.IO.Path.Combine(folder, $"KrCoopDB_Auto_{DateTime.Now:yyyyMMdd}.bak");
                BackupDatabase(path);
            }
            catch
            {
                // Auto-backup is best-effort; manual backups remain available in BackupRestoreForm
            }
        }
    }
}