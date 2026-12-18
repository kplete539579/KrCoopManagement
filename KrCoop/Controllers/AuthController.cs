using System;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public class AuthLoginResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
    }

    /// <summary>
    /// Handles staff authentication (online SQL Server and offline LocalDb fallback) without SQL in Views.
    /// </summary>
    public class AuthController
    {
        public AuthLoginResult Login(string username, string password)
        {
            username = username.Trim();
            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
                return new AuthLoginResult { Success = false, ErrorMessage = "Please enter both your username and password." };

            if (!Db.IsRemoteHostReachable(2500))
                return TryOfflineLogin(username, password);

            try
            {
                bool isLocal = Db.IsLocalServer();

                var csb = new SqlConnectionStringBuilder(Db.GetConnectionString())
                {
                    ConnectTimeout = isLocal ? 3 : 15
                };
                using var conn = new SqlConnection(csb.ConnectionString);
                conn.Open();

                const string sql = @"
                    SELECT U.UserId, U.Username, U.PasswordHash, U.PasswordSalt, U.FullName, 
                           U.Email, U.RoleId, R.RoleName, U.IsActive
                    FROM dbo.Users U
                    INNER JOIN dbo.Roles R ON U.RoleId = R.RoleId
                    WHERE U.Username = @Username;";

                using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@Username", username);

                using var reader = cmd.ExecuteReader();
                if (!reader.Read())
                    return new AuthLoginResult { Success = false, ErrorMessage = "Username not found in staff registry." };

                if (!Convert.ToBoolean(reader["IsActive"]))
                    return new AuthLoginResult { Success = false, ErrorMessage = "This account is deactivated. Contact your administrator." };

                string storedHash = reader["PasswordHash"].ToString() ?? "";
                string storedSalt = reader["PasswordSalt"].ToString() ?? "";

                if (!PasswordHasher.VerifyPassword(password, storedSalt, storedHash))
                {
                    AuditLogger.Log("FAILED_LOGIN", "Authentication", $"Failed login attempt for '{username}'.");
                    return new AuthLoginResult { Success = false, ErrorMessage = "Invalid password. Please double-check and try again." };
                }

                var session = new UserSession
                {
                    UserId = Convert.ToInt32(reader["UserId"]),
                    Username = reader["Username"].ToString() ?? "",
                    FullName = reader["FullName"].ToString() ?? "",
                    Email = reader["Email"].ToString() ?? "",
                    RoleId = Convert.ToInt32(reader["RoleId"]),
                    RoleName = reader["RoleName"].ToString() ?? "",
                    LoginTime = DateTime.Now
                };

                CacheUserLocally(session, storedHash, storedSalt, true);
                ConnectionMonitor.SetOnline();
                Session.Start(session);
                AuditLogger.Log("USER_LOGIN", "Authentication", $"User {username} ({session.RoleName}) logged in.");

                return new AuthLoginResult { Success = true };
            }
            catch (SqlException)
            {
                return TryOfflineLogin(username, password);
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "AuthController.Login");
                return new AuthLoginResult { Success = false, ErrorMessage = $"Database connection error: {ex.Message}" };
            }
        }

        private static AuthLoginResult TryOfflineLogin(string username, string password)
        {
            try
            {
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT UserId, Username, PasswordHash, PasswordSalt, FullName, Email, RoleId, RoleName, IsActive
                    FROM LocalUsers
                    WHERE LOWER(Username) = LOWER(@u);";
                cmd.Parameters.AddWithValue("@u", username);

                using var r = cmd.ExecuteReader();
                if (!r.Read())
                {
                    return new AuthLoginResult
                    {
                        Success = false,
                        ErrorMessage = "Server is offline and no cached login was found for this user. Connect once to cache credentials."
                    };
                }

                if (r.GetInt32(8) == 0)
                    return new AuthLoginResult { Success = false, ErrorMessage = "This account is deactivated. Contact your administrator." };

                string storedHash = r.GetString(2);
                string storedSalt = r.GetString(3);

                if (!PasswordHasher.VerifyPassword(password, storedSalt, storedHash))
                    return new AuthLoginResult { Success = false, ErrorMessage = "Invalid password (offline check). Please double-check and try again." };

                var session = new UserSession
                {
                    UserId = r.GetInt32(0),
                    Username = r.GetString(1),
                    FullName = r.GetString(4),
                    Email = r.IsDBNull(5) ? "" : r.GetString(5),
                    RoleId = r.GetInt32(6),
                    RoleName = r.GetString(7),
                    LoginTime = DateTime.Now
                };

                using (var aud = conn.CreateCommand())
                {
                    aud.CommandText = @"
                        INSERT INTO LocalAuditLogs (Username, Action, Module, Details, Timestamp, Synced)
                        VALUES (@u, 'USER_LOGIN_OFFLINE', 'Authentication', @d, @ts, 0);";
                    aud.Parameters.AddWithValue("@u", session.Username);
                    aud.Parameters.AddWithValue("@d", $"User {session.Username} ({session.RoleName}) signed in offline.");
                    aud.Parameters.AddWithValue("@ts", DateTime.Now.ToString("O"));
                    aud.ExecuteNonQuery();
                }

                ConnectionMonitor.SetOffline("Signed in offline with cached credentials.");
                Session.Start(session);
                return new AuthLoginResult { Success = true };
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "AuthController.TryOfflineLogin");
                return new AuthLoginResult { Success = false, ErrorMessage = $"Offline sign-in failed: {ex.Message}" };
            }
        }

        private static void CacheUserLocally(UserSession session, string hash, string salt, bool isActive)
        {
            try
            {
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    INSERT OR REPLACE INTO LocalUsers
                    (UserId, Username, PasswordHash, PasswordSalt, FullName, Email, RoleId, RoleName, IsActive, LastOnlineLogin)
                    VALUES (@id, @u, @h, @s, @fn, @em, @rid, @rn, @act, @dt);";
                cmd.Parameters.AddWithValue("@id", session.UserId);
                cmd.Parameters.AddWithValue("@u", session.Username);
                cmd.Parameters.AddWithValue("@h", hash);
                cmd.Parameters.AddWithValue("@s", salt);
                cmd.Parameters.AddWithValue("@fn", session.FullName);
                cmd.Parameters.AddWithValue("@em", session.Email);
                cmd.Parameters.AddWithValue("@rid", session.RoleId);
                cmd.Parameters.AddWithValue("@rn", session.RoleName);
                cmd.Parameters.AddWithValue("@act", isActive ? 1 : 0);
                cmd.Parameters.AddWithValue("@dt", DateTime.Now.ToString("O"));
                cmd.ExecuteNonQuery();
            }
            catch { }
        }
    }
}
