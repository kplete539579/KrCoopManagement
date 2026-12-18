using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Data
{
    public class SavingsRepository
    {
        // ==========================================
        // 1. READ: Accounts List with Search & Status
        // ==========================================
        public List<SavingsAccount> GetAllAccounts(string search = "", string statusFilter = "All")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAllAccountsFromLocalDb(search, statusFilter);

            try
            {
                var list = new List<SavingsAccount>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT S.SavingsAccountId, S.MemberId, S.AccountNumber, S.Balance, S.Status, S.CreatedAt,
                               M.MemberNo, M.FirstName + ' ' + M.LastName AS MemberName, M.ContactNo
                        FROM dbo.SavingsAccounts S
                        INNER JOIN dbo.Members M ON S.MemberId = M.MemberId
                        WHERE 1 = 1 ";

                    if (!string.IsNullOrWhiteSpace(search))
                    {
                        sql += @" AND (S.AccountNumber LIKE @Search 
                                    OR M.MemberNo LIKE @Search 
                                    OR M.FirstName LIKE @Search 
                                    OR M.LastName LIKE @Search) ";
                    }

                    if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
                    {
                        sql += " AND S.Status = @Status ";
                    }

                    sql += " ORDER BY S.SavingsAccountId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        if (!string.IsNullOrWhiteSpace(search))
                        {
                            cmd.Parameters.AddWithValue("@Search", $"%{search.Trim()}%");
                        }
                        if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "All")
                        {
                            cmd.Parameters.AddWithValue("@Status", statusFilter);
                        }

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new SavingsAccount
                                {
                                    SavingsAccountId = Convert.ToInt32(reader["SavingsAccountId"]),
                                    MemberId = Convert.ToInt32(reader["MemberId"]),
                                    AccountNumber = reader["AccountNumber"].ToString()!,
                                    Balance = Convert.ToDecimal(reader["Balance"]),
                                    Status = reader["Status"].ToString()!,
                                    CreatedAt = Convert.ToDateTime(reader["CreatedAt"]),
                                    MemberNo = reader["MemberNo"].ToString()!,
                                    MemberName = reader["MemberName"].ToString()!,
                                    ContactNo = reader["ContactNo"].ToString()!
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached savings accounts.");
                return GetAllAccountsFromLocalDb(search, statusFilter);
            }
        }

        // ==========================================
        // 1b. READ: Passbook Transaction Ledger
        // ==========================================
        public List<SavingsTransaction> GetTransactions(int savingsAccountId)
        {
            if (!ConnectionMonitor.IsOnline || savingsAccountId < 0)
                return GetTransactionsFromLocalDb(savingsAccountId);

            try
            {
                var list = new List<SavingsTransaction>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT T.TransactionId, T.SavingsAccountId, T.TransactionType, T.Amount, 
                               T.BalanceAfter, T.ReferenceNo, T.Remarks, T.TransactedBy, 
                               T.TransactionDate, U.FullName AS TransactedByName
                        FROM dbo.SavingsTransactions T
                        LEFT JOIN dbo.Users U ON T.TransactedBy = U.UserId
                        WHERE T.SavingsAccountId = @AccountId
                        ORDER BY T.TransactionDate DESC, T.TransactionId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@AccountId", savingsAccountId);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new SavingsTransaction
                                {
                                    TransactionId = Convert.ToInt32(reader["TransactionId"]),
                                    SavingsAccountId = Convert.ToInt32(reader["SavingsAccountId"]),
                                    TransactionType = reader["TransactionType"].ToString()!,
                                    Amount = Convert.ToDecimal(reader["Amount"]),
                                    BalanceAfter = Convert.ToDecimal(reader["BalanceAfter"]),
                                    ReferenceNo = reader["ReferenceNo"].ToString()!,
                                    Remarks = reader["Remarks"]?.ToString(),
                                    TransactedBy = Convert.ToInt32(reader["TransactedBy"]),
                                    TransactedByName = reader["TransactedByName"]?.ToString() ?? "Staff",
                                    TransactionDate = Convert.ToDateTime(reader["TransactionDate"])
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached savings ledger.");
                return GetTransactionsFromLocalDb(savingsAccountId);
            }
        }

        // ==========================================
        // 2. CREATE: Post Deposit or Withdrawal (Atomic Transaction)
        // ==========================================
        public (string ReferenceNo, decimal NewBalance) PostTransaction(
            int savingsAccountId,
            string transactionType,
            decimal amount,
            string remarks,
            int transactedByUserId)
        {
            if (amount <= 0)
            {
                throw new ArgumentException("Transaction amount must be greater than zero.");
            }

            if (transactionType != "Deposit" && transactionType != "Withdrawal")
            {
                throw new ArgumentException("Invalid transaction type. Must be Deposit or Withdrawal.");
            }

            if (!ConnectionMonitor.IsOnline || savingsAccountId < 0)
                return PostTransactionOffline(savingsAccountId, transactionType, amount, remarks, transactedByUserId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction(IsolationLevel.Serializable))
                {
                    try
                    {
                        // 1. Lock and read current balance (Row-level lock to prevent race conditions)
                        decimal currentBalance = 0.00m;
                        string checkSql = @"
                            SELECT Balance, Status 
                            FROM dbo.SavingsAccounts WITH (UPDLOCK, ROWLOCK)
                            WHERE SavingsAccountId = @AccountId;";

                        using (var cmd = new SqlCommand(checkSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@AccountId", savingsAccountId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                {
                                    throw new InvalidOperationException("Savings account not found.");
                                }

                                string status = reader["Status"].ToString()!;
                                if (status != "Active")
                                {
                                    throw new InvalidOperationException($"Cannot transact on this account because it is '{status}'.");
                                }

                                currentBalance = Convert.ToDecimal(reader["Balance"]);
                            }
                        }

                        // 2. Strict Overdraft Prevention Rule
                        decimal newBalance;
                        if (transactionType == "Withdrawal")
                        {
                            if (amount > currentBalance)
                            {
                                throw new InvalidOperationException(
                                    $"Insufficient Funds!\n\n" +
                                    $"Requested Withdrawal: ₱{amount:N2}\n" +
                                    $"Current Balance: ₱{currentBalance:N2}\n\n" +
                                    $"Withdrawal cannot exceed the available balance."
                                );
                            }
                            newBalance = currentBalance - amount;
                        }
                        else
                        {
                            newBalance = currentBalance + amount;
                        }

                        // 3. Generate Unique Atomic Reference Number
                        string refNo = $"SAV-TX-{DateTime.Now.Year}-{DateTime.Now.Ticks % 1000000:D6}";

                        // 4. Update Account Balance
                        string updateSql = @"
                            UPDATE dbo.SavingsAccounts 
                            SET Balance = @NewBalance 
                            WHERE SavingsAccountId = @AccountId;";

                        using (var cmd = new SqlCommand(updateSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@NewBalance", newBalance);
                            cmd.Parameters.AddWithValue("@AccountId", savingsAccountId);
                            cmd.ExecuteNonQuery();
                        }

                        // 5. Insert Transaction Ledger Entry
                        string insertTxSql = @"
                            INSERT INTO dbo.SavingsTransactions 
                            (SavingsAccountId, TransactionType, Amount, BalanceAfter, ReferenceNo, Remarks, TransactedBy, TransactionDate)
                            VALUES 
                            (@AccountId, @TxType, @Amount, @BalanceAfter, @RefNo, @Remarks, @TransactedBy, GETDATE());";

                        using (var cmd = new SqlCommand(insertTxSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@AccountId", savingsAccountId);
                            cmd.Parameters.AddWithValue("@TxType", transactionType);
                            cmd.Parameters.AddWithValue("@Amount", amount);
                            cmd.Parameters.AddWithValue("@BalanceAfter", newBalance);
                            cmd.Parameters.AddWithValue("@RefNo", refNo);
                            cmd.Parameters.AddWithValue("@Remarks", (object?)remarks?.Trim() ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@TransactedBy", transactedByUserId);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();
                        return (refNo, newBalance);
                    }
                    catch
                    {
                        tx.Rollback();
                        throw;
                    }
                }
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — savings transaction saved locally for sync.");
                return PostTransactionOffline(savingsAccountId, transactionType, amount, remarks, transactedByUserId);
            }
        }

        // ==========================================
        // 3. UPDATE: Account Status Lifecycle
        // ==========================================
        public void UpdateAccountStatus(int savingsAccountId, string newStatus)
        {
            if (!ConnectionMonitor.IsOnline || savingsAccountId < 0)
            {
                UpdateAccountStatusOffline(savingsAccountId, newStatus);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = "UPDATE dbo.SavingsAccounts SET Status = @Status WHERE SavingsAccountId = @AccountId;";
                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Status", newStatus);
                        cmd.Parameters.AddWithValue("@AccountId", savingsAccountId);
                        cmd.ExecuteNonQuery();
                    }
                }
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — status update queued locally for sync.");
                UpdateAccountStatusOffline(savingsAccountId, newStatus);
            }
        }

        // ==========================================
        // OFFLINE SQLITE READ / WRITE HELPERS
        // ==========================================
        private List<SavingsAccount> GetAllAccountsFromLocalDb(string search, string statusFilter)
        {
            LocalDb.Initialize();
            var list = new List<SavingsAccount>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT S.SavingsAccountId, S.MemberId, S.AccountNumber, S.Balance, S.Status,
                       COALESCE(S.MemberNo, M.MemberNo, '') AS MemberNo,
                       COALESCE(S.FullName, M.FirstName || ' ' || M.LastName, '') AS MemberName,
                       COALESCE(M.ContactNo, '') AS ContactNo
                FROM LocalSavingsAccounts S
                LEFT JOIN LocalMembers M ON S.MemberId = M.MemberId
                WHERE (@status = 'All' OR S.Status = @status)
                  AND (@search = '' OR S.AccountNumber LIKE @like OR COALESCE(S.MemberNo, M.MemberNo, '') LIKE @like OR COALESCE(S.FullName, M.FirstName || ' ' || M.LastName, '') LIKE @like)
                ORDER BY S.SavingsAccountId DESC;";
            cmd.Parameters.AddWithValue("@status", statusFilter);
            cmd.Parameters.AddWithValue("@search", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SavingsAccount
                {
                    SavingsAccountId = r.GetInt32(0),
                    MemberId = r.GetInt32(1),
                    AccountNumber = r.GetString(2),
                    Balance = Convert.ToDecimal(r.GetDouble(3)),
                    Status = r.GetString(4),
                    CreatedAt = DateTime.Now,
                    MemberNo = r.GetString(5),
                    MemberName = r.GetString(6),
                    ContactNo = r.GetString(7)
                });
            }
            return list;
        }

        private List<SavingsTransaction> GetTransactionsFromLocalDb(int savingsAccountId)
        {
            LocalDb.Initialize();
            var list = new List<SavingsTransaction>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TransactionId, SavingsAccountId, TransactionType, Amount, BalanceAfter,
                       ReferenceNo, Remarks, TransactedBy, TransactedByName, TransactionDate
                FROM LocalSavingsTransactions
                WHERE SavingsAccountId = @id
                ORDER BY TransactionDate DESC, TransactionId DESC;";
            cmd.Parameters.AddWithValue("@id", savingsAccountId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SavingsTransaction
                {
                    TransactionId = r.GetInt32(0),
                    SavingsAccountId = r.GetInt32(1),
                    TransactionType = r.GetString(2),
                    Amount = Convert.ToDecimal(r.GetDouble(3)),
                    BalanceAfter = Convert.ToDecimal(r.GetDouble(4)),
                    ReferenceNo = r.GetString(5),
                    Remarks = r.IsDBNull(6) ? null : r.GetString(6),
                    TransactedBy = r.GetInt32(7),
                    TransactedByName = r.IsDBNull(8) ? "Staff" : r.GetString(8),
                    TransactionDate = DateTime.TryParse(r.GetString(9), out var dt) ? dt : DateTime.Now
                });
            }
            return list;
        }

        private (string ReferenceNo, decimal NewBalance) PostTransactionOffline(
            int savingsAccountId,
            string transactionType,
            decimal amount,
            string remarks,
            int transactedByUserId)
        {
            if (transactionType == "Withdrawal" && amount >= 10000m && !AdminRepository.IsHighRiskOfflineAllowed())
                throw new InvalidOperationException("Offline large withdrawals (₱10,000.00+) are disabled by administrator policy. Please reconnect to process this withdrawal.");

            LocalDb.Initialize();
            string refNo = SyncQueueService.GenerateDraftNo("SAV-TX");
            string nowIso = DateTime.Now.ToString("o");
            string staffName = Session.CurrentUser?.FullName ?? "Staff";
            decimal newBalance;
            int localTxId;

            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                decimal currentBalance = 0m;
                string status = "";
                using (var cCmd = conn.CreateCommand())
                {
                    cCmd.Transaction = tx;
                    cCmd.CommandText = "SELECT Balance, Status FROM LocalSavingsAccounts WHERE SavingsAccountId = @id;";
                    cCmd.Parameters.AddWithValue("@id", savingsAccountId);
                    using var r = cCmd.ExecuteReader();
                    if (!r.Read())
                        throw new InvalidOperationException("Savings account not found in local cache.");
                    currentBalance = Convert.ToDecimal(r.GetDouble(0));
                    status = r.GetString(1);
                }

                if (status != "Active")
                    throw new InvalidOperationException($"Cannot transact on this account because it is '{status}'.");

                if (transactionType == "Withdrawal")
                {
                    if (amount > currentBalance)
                    {
                        throw new InvalidOperationException(
                            $"Insufficient Funds!\n\n" +
                            $"Requested Withdrawal: ₱{amount:N2}\n" +
                            $"Current Balance: ₱{currentBalance:N2}\n\n" +
                            $"Withdrawal cannot exceed the available balance."
                        );
                    }
                    newBalance = currentBalance - amount;
                }
                else
                {
                    newBalance = currentBalance + amount;
                }

                using (var uCmd = conn.CreateCommand())
                {
                    uCmd.Transaction = tx;
                    uCmd.CommandText = "UPDATE LocalSavingsAccounts SET Balance = @bal, SyncStatus = 'PendingSync' WHERE SavingsAccountId = @id;";
                    uCmd.Parameters.AddWithValue("@bal", (double)newBalance);
                    uCmd.Parameters.AddWithValue("@id", savingsAccountId);
                    uCmd.ExecuteNonQuery();
                }

                localTxId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalSavingsTransactions", "TransactionId");
                using (var iCmd = conn.CreateCommand())
                {
                    iCmd.Transaction = tx;
                    iCmd.CommandText = @"
                        INSERT INTO LocalSavingsTransactions
                        (TransactionId, SavingsAccountId, TransactionType, Amount, BalanceAfter, ReferenceNo, Remarks, TransactedBy, TransactedByName, TransactionDate, SyncStatus)
                        VALUES (@tid, @aid, @type, @amt, @bal, @ref, @rem, @uid, @uname, @dt, 'PendingSync');";
                    iCmd.Parameters.AddWithValue("@tid", localTxId);
                    iCmd.Parameters.AddWithValue("@aid", savingsAccountId);
                    iCmd.Parameters.AddWithValue("@type", transactionType);
                    iCmd.Parameters.AddWithValue("@amt", (double)amount);
                    iCmd.Parameters.AddWithValue("@bal", (double)newBalance);
                    iCmd.Parameters.AddWithValue("@ref", refNo);
                    iCmd.Parameters.AddWithValue("@rem", (object?)remarks?.Trim() ?? DBNull.Value);
                    iCmd.Parameters.AddWithValue("@uid", transactedByUserId);
                    iCmd.Parameters.AddWithValue("@uname", staffName);
                    iCmd.Parameters.AddWithValue("@dt", nowIso);
                    iCmd.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("SavingsTransaction", localTxId.ToString(), "Create", new
            {
                LocalTransactionId = localTxId,
                SavingsAccountId = savingsAccountId,
                TransactionType = transactionType,
                Amount = amount,
                DraftReferenceNo = refNo,
                Remarks = remarks?.Trim(),
                TransactedBy = transactedByUserId,
                TransactionDate = nowIso
            });

            return (refNo, newBalance);
        }

        private void UpdateAccountStatusOffline(int savingsAccountId, string newStatus)
        {
            LocalDb.Initialize();
            using (var conn = LocalDb.GetOpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE LocalSavingsAccounts SET Status = @st, SyncStatus = 'PendingSync' WHERE SavingsAccountId = @id;";
                cmd.Parameters.AddWithValue("@st", newStatus);
                cmd.Parameters.AddWithValue("@id", savingsAccountId);
                cmd.ExecuteNonQuery();
            }

            SyncQueueService.Enqueue("SavingsAccount", savingsAccountId.ToString(), "UpdateStatus", new
            {
                SavingsAccountId = savingsAccountId,
                Status = newStatus
            });
        }
    }
}