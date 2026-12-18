using System;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Services
{
    /// <summary>
    /// Persistent outbox queue for offline mutations. Every queued item carries a client UUID (OperationId)
    /// for idempotent server sync and survives restarts, crashes, and power loss.
    /// </summary>
    public static class SyncQueueService
    {
        public static event Action? QueueChanged;

        public static void RaiseQueueChanged() => QueueChanged?.Invoke();

        public static string GenerateDraftNo(string prefix)
        {
            string code = Guid.NewGuid().ToString("N").Substring(0, 4).ToUpperInvariant();
            return $"{prefix}-DRAFT-{code}";
        }

        public static int NextLocalNegativeId(SqliteConnection conn, SqliteTransaction? tx, string table, string idCol)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = $"SELECT IFNULL(MIN({idCol}), 0) FROM {table};";
            int minVal = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
            return minVal <= 0 ? minVal - 1 : -1;
        }

        public static string Enqueue(string entityType, string entityId, string operation, object payload)
        {
            LocalDb.Initialize();
            string opId = Guid.NewGuid().ToString();
            string json = JsonSerializer.Serialize(payload);
            string protectedPayload = LocalDb.ProtectString(json);
            int userId = Session.CurrentUser?.UserId ?? 1;
            string roleName = Session.CurrentUser?.RoleName ?? "Staff";
            string terminalId = Environment.MachineName;

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO SyncQueue
                (OperationId, EntityType, EntityId, Operation, Payload, Timestamp, UserId, RoleName, TerminalId, RetryCount, Status)
                VALUES
                (@opId, @type, @eid, @op, @payload, @ts, @uid, @role, @term, 0, 'pending');";
            cmd.Parameters.AddWithValue("@opId", opId);
            cmd.Parameters.AddWithValue("@type", entityType);
            cmd.Parameters.AddWithValue("@eid", entityId);
            cmd.Parameters.AddWithValue("@op", operation);
            cmd.Parameters.AddWithValue("@payload", protectedPayload);
            cmd.Parameters.AddWithValue("@ts", DateTime.UtcNow.ToString("O"));
            cmd.Parameters.AddWithValue("@uid", userId);
            cmd.Parameters.AddWithValue("@role", roleName);
            cmd.Parameters.AddWithValue("@term", terminalId);
            cmd.ExecuteNonQuery();

            // Record local offline audit entry
            using (var aud = conn.CreateCommand())
            {
                aud.CommandText = @"
                    INSERT INTO LocalAuditLogs (Username, Action, Module, Details, Timestamp, Synced)
                    VALUES (@u, @a, @m, @d, @ts, 0);";
                aud.Parameters.AddWithValue("@u", Session.CurrentUser?.Username ?? "offline");
                aud.Parameters.AddWithValue("@a", $"OFFLINE_{entityType.ToUpperInvariant()}_{operation.ToUpperInvariant()}");
                aud.Parameters.AddWithValue("@m", entityType);
                aud.Parameters.AddWithValue("@d", $"Queued {operation} on {entityType} ({entityId}) at {terminalId}");
                aud.Parameters.AddWithValue("@ts", DateTime.Now.ToString("O"));
                aud.ExecuteNonQuery();
            }

            QueueChanged?.Invoke();
            return opId;
        }
    }
}
