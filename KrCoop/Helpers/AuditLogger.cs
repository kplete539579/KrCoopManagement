using System;
using Microsoft.Data.SqlClient;
using KrCoop.Data;

namespace KrCoop.Helpers
{
    /// <summary>
    /// Centralized audit trail logger writing events directly to dbo.AuditLogs.
    /// </summary>
    public static class AuditLogger
    {
        public static void Log(string action, string module, string details)
        {
            string username = Session.CurrentUser?.Username ?? "SYSTEM";

            if (!ConnectionMonitor.IsOnline)
            {
                WriteLocalAudit(username, action, module, details);
                return;
            }

            try
            {
                int? userId = Session.CurrentUser?.UserId;

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        INSERT INTO dbo.AuditLogs (UserId, Username, Action, Module, Details, IpAddress, Timestamp)
                        VALUES (@UserId, @Username, @Action, @Module, @Details, @IpAddress, GETDATE());";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Username", username);
                        cmd.Parameters.AddWithValue("@Action", action);
                        cmd.Parameters.AddWithValue("@Module", module);
                        cmd.Parameters.AddWithValue("@Details", details);
                        cmd.Parameters.AddWithValue("@IpAddress", Environment.MachineName);

                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (SqlException)
            {
                WriteLocalAudit(username, action, module, details);
            }
            catch (Exception ex)
            {
                // Silently forward internal logger errors to ErrorLogger to avoid crashing the user UI
                ErrorLogger.Log(ex, "AuditLogger");
            }
        }

        private static void WriteLocalAudit(string username, string action, string module, string details)
        {
            try
            {
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT INTO LocalAuditLogs (Username, Action, Module, Details, Timestamp, Synced)
                    VALUES (@u, @a, @m, @d, @ts, 0);";
                cmd.Parameters.AddWithValue("@u", username);
                cmd.Parameters.AddWithValue("@a", action);
                cmd.Parameters.AddWithValue("@m", module);
                cmd.Parameters.AddWithValue("@d", details);
                cmd.Parameters.AddWithValue("@ts", DateTime.Now.ToString("O"));
                cmd.ExecuteNonQuery();
            }
            catch { }
        }
    }
}