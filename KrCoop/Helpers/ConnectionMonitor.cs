using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using KrCoop.Data;

namespace KrCoop.Helpers
{
    public enum SyncConnectionState
    {
        Online,
        Offline,
        Syncing,
        SyncError
    }

    /// <summary>
    /// Performs real SQL Server connectivity pings (not just OS NIC flags) and broadcasts state changes.
    /// </summary>
    public static class ConnectionMonitor
    {
        public static SyncConnectionState CurrentState { get; private set; } = SyncConnectionState.Online;
        public static bool IsOnline => CurrentState == SyncConnectionState.Online || CurrentState == SyncConnectionState.Syncing;
        public static string LastError { get; private set; } = string.Empty;
        public static DateTime? LastSyncedAt { get; set; }

        public static event Action? StateChanged;

        public static void SetSyncing()
        {
            CurrentState = SyncConnectionState.Syncing;
            StateChanged?.Invoke();
        }

        public static void SetSyncError(string error)
        {
            LastError = error;
            CurrentState = SyncConnectionState.SyncError;
            StateChanged?.Invoke();
        }

        public static void SetOnline(DateTime? syncedAt = null)
        {
            LastError = string.Empty;
            if (syncedAt.HasValue) LastSyncedAt = syncedAt.Value;
            CurrentState = SyncConnectionState.Online;
            StateChanged?.Invoke();
        }

        public static void SetOffline(string? reason = null)
        {
            if (!string.IsNullOrWhiteSpace(reason))
                LastError = reason;
            CurrentState = SyncConnectionState.Offline;
            StateChanged?.Invoke();
        }

        /// <summary>
        /// Real non-blocking SQL Server ping with a short 3-second timeout.
        /// </summary>
        public static async Task<bool> PingServerAsync()
        {
            bool reachable = await Task.Run(() =>
            {
                if (!Db.IsRemoteHostReachable(2500))
                {
                    LastError = "Offline or remote SQL host unreachable.";
                    return false;
                }

                try
                {
                    var csb = new SqlConnectionStringBuilder(Db.GetConnectionString())
                    {
                        ConnectTimeout = Db.IsLocalServer() ? 3 : 10
                    };
                    using var conn = new SqlConnection(csb.ConnectionString);
                    conn.Open();
                    using var cmd = new SqlCommand("SELECT 1;", conn);
                    cmd.CommandTimeout = 3;
                    cmd.ExecuteScalar();
                    return true;
                }
                catch (Exception ex)
                {
                    LastError = ex.Message;
                    return false;
                }
            });

            if (reachable)
            {
                if (CurrentState == SyncConnectionState.Offline)
                    SetOnline();
            }
            else
            {
                if (CurrentState != SyncConnectionState.Offline)
                    SetOffline();
            }

            return reachable;
        }
    }
}
