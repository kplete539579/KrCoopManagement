using System;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Services
{
    /// <summary>
    /// Phase 1 Pull Service: downloads server data into LocalDb (SQLite) in the background
    /// so all screens can load from local storage first and continue working read-only offline.
    /// </summary>
    public static class LocalSyncPullService
    {
        private static readonly object _pullLock = new();
        private static bool _isPulling;

        public static async Task<bool> PullAllAsync()
        {
            lock (_pullLock)
            {
                if (_isPulling) return false;
                _isPulling = true;
            }

            ConnectionMonitor.SetSyncing();

            try
            {
                bool ok = await Task.Run(() => PullInternal());
                if (ok)
                {
                    var now = DateTime.Now;
                    LocalDb.SetMetadata("LastSyncTime", now.ToString("O"));
                    ConnectionMonitor.SetOnline(now);
                }
                else
                {
                    ConnectionMonitor.SetOffline();
                }
                return ok;
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "LocalSyncPullService.PullAllAsync");
                ConnectionMonitor.SetSyncError(ex.Message);
                return false;
            }
            finally
            {
                lock (_pullLock) { _isPulling = false; }
            }
        }

        private static bool PullInternal()
        {
            try
            {
                LocalDb.Initialize();
                using var sqlConn = Db.GetOpenConnection();
                using var sqliteConn = LocalDb.GetOpenConnection();
                using var tx = sqliteConn.BeginTransaction();

                // 1. Roles
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalRoles;"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand("SELECT RoleId, RoleName, Description FROM dbo.Roles;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = "INSERT INTO LocalRoles (RoleId, RoleName, Description) VALUES (@id, @name, @desc);";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@name", r.GetString(1));
                        ins.Parameters.AddWithValue("@desc", r.IsDBNull(2) ? (object)DBNull.Value : r.GetString(2));
                        ins.ExecuteNonQuery();
                    }
                }

                // 2. Users (Salted hashes only — never plain passwords)
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalUsers;"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT U.UserId, U.Username, U.PasswordHash, U.PasswordSalt, U.FullName, U.Email, U.RoleId, R.RoleName, U.IsActive
                    FROM dbo.Users U INNER JOIN dbo.Roles R ON U.RoleId = R.RoleId;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT INTO LocalUsers (UserId, Username, PasswordHash, PasswordSalt, FullName, Email, RoleId, RoleName, IsActive)
                            VALUES (@id, @u, @h, @s, @fn, @em, @rid, @rn, @act);";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@u", r.GetString(1));
                        ins.Parameters.AddWithValue("@h", r.GetString(2));
                        ins.Parameters.AddWithValue("@s", r.GetString(3));
                        ins.Parameters.AddWithValue("@fn", r.GetString(4));
                        ins.Parameters.AddWithValue("@em", r.IsDBNull(5) ? "" : r.GetString(5));
                        ins.Parameters.AddWithValue("@rid", r.GetInt32(6));
                        ins.Parameters.AddWithValue("@rn", r.GetString(7));
                        ins.Parameters.AddWithValue("@act", r.GetBoolean(8) ? 1 : 0);
                        ins.ExecuteNonQuery();
                    }
                }

                // 3. Members
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalMembers WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT MemberId, MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender,
                           CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy
                    FROM dbo.Members;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalMembers
                            (MemberId, MemberNo, FirstName, MiddleName, LastName, Suffix, BirthDate, Gender, CivilStatus, ContactNo, Email, Address, Occupation, MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy, SyncStatus)
                            VALUES (@id, @no, @fn, @mn, @ln, @suf, @bd, @gen, @civ, @con, @em, @addr, @occ, @inc, @st, @dj, @ca, @cb, 'Synced');";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@no", r.GetString(1));
                        ins.Parameters.AddWithValue("@fn", r.GetString(2));
                        ins.Parameters.AddWithValue("@mn", r.IsDBNull(3) ? (object)DBNull.Value : r.GetString(3));
                        ins.Parameters.AddWithValue("@ln", r.GetString(4));
                        ins.Parameters.AddWithValue("@suf", r.IsDBNull(5) ? (object)DBNull.Value : r.GetString(5));
                        ins.Parameters.AddWithValue("@bd", r.GetDateTime(6).ToString("O"));
                        ins.Parameters.AddWithValue("@gen", r.GetString(7));
                        ins.Parameters.AddWithValue("@civ", r.GetString(8));
                        ins.Parameters.AddWithValue("@con", r.GetString(9));
                        ins.Parameters.AddWithValue("@em", r.IsDBNull(10) ? (object)DBNull.Value : r.GetString(10));
                        ins.Parameters.AddWithValue("@addr", r.GetString(11));
                        ins.Parameters.AddWithValue("@occ", r.IsDBNull(12) ? (object)DBNull.Value : r.GetString(12));
                        ins.Parameters.AddWithValue("@inc", Convert.ToDouble(r.GetDecimal(13)));
                        ins.Parameters.AddWithValue("@st", r.GetString(14));
                        ins.Parameters.AddWithValue("@dj", r.GetDateTime(15).ToString("O"));
                        ins.Parameters.AddWithValue("@ca", r.GetDateTime(16).ToString("O"));
                        ins.Parameters.AddWithValue("@cb", r.IsDBNull(17) ? 1 : r.GetInt32(17));
                        ins.ExecuteNonQuery();
                    }
                }

                // 4. Savings Accounts
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalSavingsAccounts WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT S.SavingsAccountId, S.MemberId, S.AccountNumber, S.Balance, S.Status, M.MemberNo,
                           M.FirstName + ' ' + M.LastName AS FullName
                    FROM dbo.SavingsAccounts S INNER JOIN dbo.Members M ON S.MemberId = M.MemberId;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalSavingsAccounts (SavingsAccountId, MemberId, AccountNumber, Balance, Status, MemberNo, FullName, SyncStatus)
                            VALUES (@id, @mid, @acc, @bal, @st, @mno, @fn, 'Synced');";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@mid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@acc", r.GetString(2));
                        ins.Parameters.AddWithValue("@bal", Convert.ToDouble(r.GetDecimal(3)));
                        ins.Parameters.AddWithValue("@st", r.GetString(4));
                        ins.Parameters.AddWithValue("@mno", r.GetString(5));
                        ins.Parameters.AddWithValue("@fn", r.GetString(6));
                        ins.ExecuteNonQuery();
                    }
                }

                // 5. Contribution Accounts
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalContributionAccounts WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT C.ContributionAccountId, C.MemberId, C.AccountNumber, C.TotalContributed, M.MemberNo,
                           M.FirstName + ' ' + M.LastName AS FullName
                    FROM dbo.ContributionAccounts C INNER JOIN dbo.Members M ON C.MemberId = M.MemberId;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalContributionAccounts (ContributionAccountId, MemberId, AccountNumber, TotalContributed, MemberNo, FullName, SyncStatus)
                            VALUES (@id, @mid, @acc, @tot, @mno, @fn, 'Synced');";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@mid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@acc", r.GetString(2));
                        ins.Parameters.AddWithValue("@tot", Convert.ToDouble(r.GetDecimal(3)));
                        ins.Parameters.AddWithValue("@mno", r.GetString(4));
                        ins.Parameters.AddWithValue("@fn", r.GetString(5));
                        ins.ExecuteNonQuery();
                    }
                }

                // 6. Loans
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalLoans WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT L.LoanId, L.MemberId, L.LoanNumber, M.MemberNo, M.FirstName + ' ' + M.LastName AS FullName,
                           L.LoanType, L.PrincipalAmount, L.InterestRate, L.TermMonths, L.MonthlyAmortization,
                           L.TotalPayable, L.TotalPaid, L.RemainingBalance, L.Status, L.ApplicationDate, L.ApprovedDate, L.ReleaseDate
                    FROM dbo.Loans L INNER JOIN dbo.Members M ON L.MemberId = M.MemberId;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalLoans
                            (LoanId, MemberId, LoanNumber, MemberNo, FullName, LoanType, PrincipalAmount, InterestRate, TermMonths, MonthlyAmortization, TotalPayable, TotalPaid, RemainingBalance, Status, ApplicationDate, ApprovedDate, ReleaseDate, SyncStatus)
                            VALUES (@id, @mid, @lno, @mno, @fn, @lt, @p, @ir, @tm, @ma, @tp, @tpd, @rb, @st, @ad, @apd, @rd, 'Synced');";
                        ins.Parameters.AddWithValue("@id", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@mid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@lno", r.GetString(2));
                        ins.Parameters.AddWithValue("@mno", r.GetString(3));
                        ins.Parameters.AddWithValue("@fn", r.GetString(4));
                        ins.Parameters.AddWithValue("@lt", r.GetString(5));
                        ins.Parameters.AddWithValue("@p", Convert.ToDouble(r.GetDecimal(6)));
                        ins.Parameters.AddWithValue("@ir", Convert.ToDouble(r.GetDecimal(7)));
                        ins.Parameters.AddWithValue("@tm", r.GetInt32(8));
                        ins.Parameters.AddWithValue("@ma", Convert.ToDouble(r.GetDecimal(9)));
                        ins.Parameters.AddWithValue("@tp", Convert.ToDouble(r.GetDecimal(10)));
                        ins.Parameters.AddWithValue("@tpd", Convert.ToDouble(r.GetDecimal(11)));
                        ins.Parameters.AddWithValue("@rb", Convert.ToDouble(r.GetDecimal(12)));
                        ins.Parameters.AddWithValue("@st", r.GetString(13));
                        ins.Parameters.AddWithValue("@ad", r.GetDateTime(14).ToString("O"));
                        ins.Parameters.AddWithValue("@apd", r.IsDBNull(15) ? (object)DBNull.Value : r.GetDateTime(15).ToString("O"));
                        ins.Parameters.AddWithValue("@rd", r.IsDBNull(16) ? (object)DBNull.Value : r.GetDateTime(16).ToString("O"));
                        ins.ExecuteNonQuery();
                    }
                }

                // 7. Loan Schedules (keep negative offline schedules)
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalLoanSchedules WHERE ScheduleId > 0;"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT ScheduleId, LoanId, InstallmentNo, DueDate, PrincipalDue, InterestDue, TotalDue, AmountPaid, Status, PaidDate
                    FROM dbo.LoanSchedules;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalLoanSchedules
                            (ScheduleId, LoanId, InstallmentNo, DueDate, PrincipalDue, InterestDue, TotalDue, AmountPaid, Status, PaidDate)
                            VALUES (@sid, @lid, @no, @dd, @pd, @idue, @td, @ap, @st, @pdate);";
                        ins.Parameters.AddWithValue("@sid", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@lid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@no", r.GetInt32(2));
                        ins.Parameters.AddWithValue("@dd", r.GetDateTime(3).ToString("O"));
                        ins.Parameters.AddWithValue("@pd", Convert.ToDouble(r.GetDecimal(4)));
                        ins.Parameters.AddWithValue("@idue", Convert.ToDouble(r.GetDecimal(5)));
                        ins.Parameters.AddWithValue("@td", Convert.ToDouble(r.GetDecimal(6)));
                        ins.Parameters.AddWithValue("@ap", Convert.ToDouble(r.GetDecimal(7)));
                        ins.Parameters.AddWithValue("@st", r.GetString(8));
                        ins.Parameters.AddWithValue("@pdate", r.IsDBNull(9) ? (object)DBNull.Value : r.GetDateTime(9).ToString("O"));
                        ins.ExecuteNonQuery();
                    }
                }

                // 8. Savings Transactions
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalSavingsTransactions WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT TOP 500 T.TransactionId, T.SavingsAccountId, T.TransactionType, T.Amount, T.BalanceAfter,
                           T.ReferenceNo, T.Remarks, T.TransactedBy, ISNULL(U.FullName, 'Staff'), T.TransactionDate
                    FROM dbo.SavingsTransactions T
                    LEFT JOIN dbo.Users U ON T.TransactedBy = U.UserId
                    ORDER BY T.TransactionId DESC;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalSavingsTransactions
                            (TransactionId, SavingsAccountId, TransactionType, Amount, BalanceAfter, ReferenceNo, Remarks, TransactedBy, TransactedByName, TransactionDate, SyncStatus)
                            VALUES (@tid, @aid, @tt, @amt, @bal, @ref, @rem, @uid, @uname, @dt, 'Synced');";
                        ins.Parameters.AddWithValue("@tid", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@aid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@tt", r.GetString(2));
                        ins.Parameters.AddWithValue("@amt", Convert.ToDouble(r.GetDecimal(3)));
                        ins.Parameters.AddWithValue("@bal", Convert.ToDouble(r.GetDecimal(4)));
                        ins.Parameters.AddWithValue("@ref", r.GetString(5));
                        ins.Parameters.AddWithValue("@rem", r.IsDBNull(6) ? (object)DBNull.Value : r.GetString(6));
                        ins.Parameters.AddWithValue("@uid", r.GetInt32(7));
                        ins.Parameters.AddWithValue("@uname", r.GetString(8));
                        ins.Parameters.AddWithValue("@dt", r.GetDateTime(9).ToString("O"));
                        ins.ExecuteNonQuery();
                    }
                }

                // 9. Contribution Transactions
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalContributionTransactions WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT TOP 500 CT.TransactionId, CT.ContributionAccountId, CT.Amount, CT.TotalAfter,
                           CT.OfficialReceiptNo, CT.Remarks, CT.TransactedBy, ISNULL(U.FullName, 'Staff'), CT.TransactionDate
                    FROM dbo.ContributionTransactions CT
                    LEFT JOIN dbo.Users U ON CT.TransactedBy = U.UserId
                    ORDER BY CT.TransactionId DESC;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalContributionTransactions
                            (TransactionId, ContributionAccountId, Amount, TotalAfter, OfficialReceiptNo, Remarks, TransactedBy, TransactedByName, TransactionDate, SyncStatus)
                            VALUES (@tid, @aid, @amt, @tot, @orNo, @rem, @uid, @uname, @dt, 'Synced');";
                        ins.Parameters.AddWithValue("@tid", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@aid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@amt", Convert.ToDouble(r.GetDecimal(2)));
                        ins.Parameters.AddWithValue("@tot", Convert.ToDouble(r.GetDecimal(3)));
                        ins.Parameters.AddWithValue("@orNo", r.GetString(4));
                        ins.Parameters.AddWithValue("@rem", r.IsDBNull(5) ? (object)DBNull.Value : r.GetString(5));
                        ins.Parameters.AddWithValue("@uid", r.GetInt32(6));
                        ins.Parameters.AddWithValue("@uname", r.GetString(7));
                        ins.Parameters.AddWithValue("@dt", r.GetDateTime(8).ToString("O"));
                        ins.ExecuteNonQuery();
                    }
                }

                // 10. Loan Payments
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalLoanPayments WHERE SyncStatus = 'Synced';"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand(@"
                    SELECT TOP 500 LP.PaymentId, LP.LoanId, LP.OfficialReceiptNo, LP.PaymentDate,
                           LP.TotalAmountPaid, LP.PrincipalPaid, LP.InterestPaid, LP.PenaltyPaid,
                           LP.PaymentMode, LP.ReceivedBy, L.LoanNumber, M.MemberNo,
                           M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName, ISNULL(U.FullName, 'Teller')
                    FROM dbo.LoanPayments LP
                    INNER JOIN dbo.Loans L ON LP.LoanId = L.LoanId
                    INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                    LEFT JOIN dbo.Users U ON LP.ReceivedBy = U.UserId
                    ORDER BY LP.PaymentId DESC;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = @"
                            INSERT OR REPLACE INTO LocalLoanPayments
                            (PaymentId, LoanId, OfficialReceiptNo, PaymentDate, TotalAmountPaid, PrincipalPaid, InterestPaid, PenaltyPaid, PaymentMode, ReceivedBy, LoanNumber, MemberNo, MemberFullName, TellerName, SyncStatus)
                            VALUES (@pid, @lid, @orNo, @pdate, @tot, @pp, @ip, @pen, @mode, @uid, @lno, @mno, @fname, @tname, 'Synced');";
                        ins.Parameters.AddWithValue("@pid", r.GetInt32(0));
                        ins.Parameters.AddWithValue("@lid", r.GetInt32(1));
                        ins.Parameters.AddWithValue("@orNo", r.GetString(2));
                        ins.Parameters.AddWithValue("@pdate", r.GetDateTime(3).ToString("O"));
                        ins.Parameters.AddWithValue("@tot", Convert.ToDouble(r.GetDecimal(4)));
                        ins.Parameters.AddWithValue("@pp", Convert.ToDouble(r.GetDecimal(5)));
                        ins.Parameters.AddWithValue("@ip", Convert.ToDouble(r.GetDecimal(6)));
                        ins.Parameters.AddWithValue("@pen", Convert.ToDouble(r.GetDecimal(7)));
                        ins.Parameters.AddWithValue("@mode", r.GetString(8));
                        ins.Parameters.AddWithValue("@uid", r.GetInt32(9));
                        ins.Parameters.AddWithValue("@lno", r.GetString(10));
                        ins.Parameters.AddWithValue("@mno", r.GetString(11));
                        ins.Parameters.AddWithValue("@fname", r.GetString(12));
                        ins.Parameters.AddWithValue("@tname", r.GetString(13));
                        ins.ExecuteNonQuery();
                    }
                }

                // 11. Recent Audit Logs
                using (var clear = sqliteConn.CreateCommand()) { clear.Transaction = tx; clear.CommandText = "DELETE FROM LocalAuditLogs WHERE Synced = 1;"; clear.ExecuteNonQuery(); }
                using (var cmd = new SqlCommand("SELECT TOP 25 Username, Action, Module, Details, Timestamp FROM dbo.AuditLogs ORDER BY LogId DESC;", sqlConn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        using var ins = sqliteConn.CreateCommand();
                        ins.Transaction = tx;
                        ins.CommandText = "INSERT INTO LocalAuditLogs (Username, Action, Module, Details, Timestamp, Synced) VALUES (@u, @a, @m, @d, @ts, 1);";
                        ins.Parameters.AddWithValue("@u", r.GetString(0));
                        ins.Parameters.AddWithValue("@a", r.GetString(1));
                        ins.Parameters.AddWithValue("@m", r.GetString(2));
                        ins.Parameters.AddWithValue("@d", r.IsDBNull(3) ? "" : r.GetString(3));
                        ins.Parameters.AddWithValue("@ts", r.GetDateTime(4).ToString("O"));
                        ins.ExecuteNonQuery();
                    }
                }

                tx.Commit();
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
