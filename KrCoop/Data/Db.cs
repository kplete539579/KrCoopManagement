using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using Microsoft.Data.SqlClient;

namespace KrCoop.Data
{
    public static class Db
    {
        // Keep these for ConnectionTestForm compatibility
        public static string ServerName { get; set; } = "db88136.public.databaseasp.net";
        public static string DatabaseName { get; set; } = "db88136";

        // Direct path to the .mdf file (bypasses LocalDB instance issues)
        private static readonly string _mdfPath = @"C:\Users\sykur\KrCoopDB.mdf";

        public static string GetConnectionString()
        {
            var csb = new SqlConnectionStringBuilder
            {
                DataSource = ServerName.Contains(",") || ServerName.Contains("\\") ? ServerName : $"tcp:{ServerName},1433",
                InitialCatalog = DatabaseName,
                UserID = "db88136",
                Password = "4Rp_?2BtDf7!",
                Encrypt = true,
                TrustServerCertificate = true,
                MultipleActiveResultSets = true,
                ConnectTimeout = 30
            };
            return csb.ConnectionString;
        }

        public static bool IsLocalServer()
        {
            string srv = ServerName?.Trim() ?? "";
            return srv.Contains("localdb", StringComparison.OrdinalIgnoreCase)
                || srv.StartsWith(".", StringComparison.Ordinal)
                || srv.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)
                || srv.StartsWith("127.0.0.1", StringComparison.Ordinal);
        }

        /// <summary>
        /// Exception-free TCP reachability check for remote SQL Server hosts so offline mode
        /// never triggers SqlException debugger breaks.
        /// </summary>
        public static bool IsRemoteHostReachable(int timeoutMs = 2500)
        {
            if (IsLocalServer()) return true;
            if (!NetworkInterface.GetIsNetworkAvailable()) return false;

            string host = ServerName.Trim();
            int port = 1433;
            int commaIdx = host.IndexOf(',');
            if (commaIdx > 0)
            {
                if (int.TryParse(host.Substring(commaIdx + 1).Trim(), out int p)) port = p;
                host = host.Substring(0, commaIdx).Trim();
            }
            if (host.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
                host = host.Substring(4).Trim();

            try
            {
                using var done = new ManualResetEventSlim(false);
                using var args = new SocketAsyncEventArgs
                {
                    RemoteEndPoint = new DnsEndPoint(host, port)
                };
                bool connected = false;
                args.Completed += (s, e) =>
                {
                    connected = e.SocketError == SocketError.Success;
                    try { done.Set(); } catch { }
                };

                using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                if (!socket.ConnectAsync(args))
                    return args.SocketError == SocketError.Success;

                if (!done.Wait(timeoutMs))
                    return false;

                return connected;
            }
            catch
            {
                return false;
            }
        }

        public static SqlConnection GetOpenConnection()
        {
            var connection = new SqlConnection(GetConnectionString());
            connection.Open();
            return connection;
        }

        public static bool TestConnection(string connectionString, out string errorMessage)
        {
            try
            {
                using (var conn = new SqlConnection(connectionString))
                {
                    conn.Open();
                    errorMessage = string.Empty;
                    return true;
                }
            }
            catch (Exception ex)
            {
                errorMessage = ex.Message;
                return false;
            }
        }
    }
}   