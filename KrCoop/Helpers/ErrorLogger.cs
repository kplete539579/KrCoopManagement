using System;
using Microsoft.Data.SqlClient;
using KrCoop.Data;

namespace KrCoop.Helpers
{
    /// <summary>
    /// Centralized system error logger writing unhandled exceptions to dbo.ErrorLogs.
    /// </summary>
    public static class ErrorLogger
    {
        public static void Log(Exception ex, string sourceModule)
        {
            try
            {
                if (!ConnectionMonitor.IsOnline || !Db.IsRemoteHostReachable(1500))
                    return;

                int? userId = Session.CurrentUser?.UserId;
                string? username = Session.CurrentUser?.Username;

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        INSERT INTO dbo.ErrorLogs (UserId, Username, ErrorMessage, StackTrace, SourceModule, OccurredAt)
                        VALUES (@UserId, @Username, @ErrorMessage, @StackTrace, @SourceModule, GETDATE());";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@UserId", (object?)userId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Username", (object?)username ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@ErrorMessage", ex.Message);
                        cmd.Parameters.AddWithValue("@StackTrace", (object?)ex.StackTrace ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@SourceModule", sourceModule);

                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch
            {
                // Fail-safe: if database logging fails, do not throw secondary exception
            }
        }
    }
}