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
    public class ContributionRepository
    {
        // ==========================================
        // 1. READ: Get All Contribution Accounts
        // ==========================================
        public List<ContributionAccount> GetAccounts(string search = "")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAccountsFromLocalDb(search);

            try
            {
                var list = new List<ContributionAccount>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT CA.ContributionAccountId, CA.MemberId, CA.AccountNumber, CA.TotalContributed, CA.CreatedAt,
                               M.MemberNo,
                               M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName + ISNULL(' ' + M.Suffix, '') AS FullName,
                               M.ContactNo, M.MembershipStatus
                        FROM dbo.ContributionAccounts CA
                        INNER JOIN dbo.Members M ON CA.MemberId = M.MemberId
                        WHERE (@Search = '' 
                               OR M.FirstName LIKE @LikeSearch 
                               OR M.LastName LIKE @LikeSearch 
                               OR M.MemberNo LIKE @LikeSearch 
                               OR CA.AccountNumber LIKE @LikeSearch)
                        ORDER BY CA.ContributionAccountId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new ContributionAccount
                                {
                                    ContributionAccountId = reader.GetInt32(reader.GetOrdinal("ContributionAccountId")),
                                    MemberId = reader.GetInt32(reader.GetOrdinal("MemberId")),
                                    AccountNumber = reader.GetString(reader.GetOrdinal("AccountNumber")),
                                    TotalContributed = reader.GetDecimal(reader.GetOrdinal("TotalContributed")),
                                    CreatedAt = reader.GetDateTime(reader.GetOrdinal("CreatedAt")),
                                    MemberNo = reader.GetString(reader.GetOrdinal("MemberNo")),
                                    FullName = reader.GetString(reader.GetOrdinal("FullName")),
                                    ContactNo = reader.IsDBNull(reader.GetOrdinal("ContactNo")) ? "" : reader.GetString(reader.GetOrdinal("ContactNo")),
                                    MembershipStatus = reader.GetString(reader.GetOrdinal("MembershipStatus"))
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached contribution accounts.");
                return GetAccountsFromLocalDb(search);
            }
        }

        // ==========================================
        // 2. READ: Get Transaction Ledger for an Account
        // ==========================================
        public List<ContributionTransaction> GetTransactions(int contributionAccountId)
        {
            if (!ConnectionMonitor.IsOnline || contributionAccountId < 0)
                return GetTransactionsFromLocalDb(contributionAccountId);

            try
            {
                var list = new List<ContributionTransaction>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT CT.TransactionId, CT.ContributionAccountId, CT.Amount, CT.TotalAfter,
                               CT.OfficialReceiptNo, CT.Remarks, CT.TransactedBy, CT.TransactionDate,
                               U.FullName AS TransactedByName
                        FROM dbo.ContributionTransactions CT
                        INNER JOIN dbo.Users U ON CT.TransactedBy = U.UserId
                        WHERE CT.ContributionAccountId = @AccountId
                        ORDER BY CT.TransactionId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@AccountId", contributionAccountId);

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new ContributionTransaction
                                {
                                    TransactionId = reader.GetInt32(reader.GetOrdinal("TransactionId")),
                                    ContributionAccountId = reader.GetInt32(reader.GetOrdinal("ContributionAccountId")),
                                    Amount = reader.GetDecimal(reader.GetOrdinal("Amount")),
                                    TotalAfter = reader.GetDecimal(reader.GetOrdinal("TotalAfter")),
                                    OfficialReceiptNo = reader.GetString(reader.GetOrdinal("OfficialReceiptNo")),
                                    Remarks = reader.IsDBNull(reader.GetOrdinal("Remarks")) ? null : reader.GetString(reader.GetOrdinal("Remarks")),
                                    TransactedBy = reader.GetInt32(reader.GetOrdinal("TransactedBy")),
                                    TransactedByName = reader.GetString(reader.GetOrdinal("TransactedByName")),
                                    TransactionDate = reader.GetDateTime(reader.GetOrdinal("TransactionDate"))
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached contribution ledger.");
                return GetTransactionsFromLocalDb(contributionAccountId);
            }
        }

        // ==========================================
        // 3. CREATE: Post Share Capital & Generate OR
        // ==========================================
        public string PostContribution(int contributionAccountId, decimal amount, string? remarks, int userId)
        {
            if (amount <= 0)
                throw new ArgumentException("Contribution amount must be greater than zero.");

            if (!ConnectionMonitor.IsOnline || contributionAccountId < 0)
                return PostContributionOffline(contributionAccountId, amount, remarks, userId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        // 1. Lock account row and fetch current TotalContributed
                        string checkSql = @"
                            SELECT TotalContributed, AccountNumber
                            FROM dbo.ContributionAccounts WITH (UPDLOCK, ROWLOCK)
                            WHERE ContributionAccountId = @AccountId;";

                        decimal currentTotal = 0;
                        string accountNumber = "";

                        using (var cmd = new SqlCommand(checkSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@AccountId", contributionAccountId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                    throw new InvalidOperationException("Contribution account not found.");

                                currentTotal = reader.GetDecimal(0);
                                accountNumber = reader.GetString(1);
                            }
                        }

                        decimal newTotal = currentTotal + amount;

                        // 2. Atomic Receipt Counter Increment (Format: OR-YYYY-XXXXXX)
                        int currentYear = DateTime.Now.Year;
                        int nextSeq = 0;

                        string orSql = @"
                            IF NOT EXISTS (SELECT 1 FROM dbo.ReceiptCounter WITH (UPDLOCK, HOLDLOCK) WHERE YearNumber = @Year)
                            BEGIN
                                INSERT INTO dbo.ReceiptCounter (YearNumber, LastSequence) VALUES (@Year, 0);
                            END

                            UPDATE dbo.ReceiptCounter WITH (UPDLOCK, ROWLOCK)
                            SET LastSequence = LastSequence + 1,
                                @NextSeq = LastSequence + 1
                            WHERE YearNumber = @Year;

                            SELECT @NextSeq;";

                        using (var cmd = new SqlCommand(orSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@Year", currentYear);
                            var pNextSeq = new SqlParameter("@NextSeq", SqlDbType.Int) { Direction = ParameterDirection.Output };
                            cmd.Parameters.Add(pNextSeq);
                            cmd.ExecuteNonQuery();
                            nextSeq = (int)pNextSeq.Value;
                        }

                        string officialReceiptNo = $"OR-{currentYear}-{nextSeq:D6}";

                        // 3. Update ContributionAccounts TotalContributed
                        string updateSql = @"
                            UPDATE dbo.ContributionAccounts
                            SET TotalContributed = @NewTotal
                            WHERE ContributionAccountId = @AccountId;";

                        using (var cmd = new SqlCommand(updateSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@NewTotal", newTotal);
                            cmd.Parameters.AddWithValue("@AccountId", contributionAccountId);
                            cmd.ExecuteNonQuery();
                        }

                        // 4. Insert ContributionTransactions Ledger Entry
                        string insertSql = @"
                            INSERT INTO dbo.ContributionTransactions
                            (ContributionAccountId, Amount, TotalAfter, OfficialReceiptNo, Remarks, TransactedBy, TransactionDate)
                            VALUES
                            (@AccountId, @Amount, @TotalAfter, @ORNo, @Remarks, @TransactedBy, GETDATE());";

                        using (var cmd = new SqlCommand(insertSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@AccountId", contributionAccountId);
                            cmd.Parameters.AddWithValue("@Amount", amount);
                            cmd.Parameters.AddWithValue("@TotalAfter", newTotal);
                            cmd.Parameters.AddWithValue("@ORNo", officialReceiptNo);
                            cmd.Parameters.AddWithValue("@Remarks", (object?)remarks ?? DBNull.Value);
                            cmd.Parameters.AddWithValue("@TransactedBy", userId);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();

                        // 5. Audit Log (3 parameters)
                        AuditLogger.Log(
                            "CONTRIBUTION_PAYMENT",
                            "Contributions",
                            $"Received ₱{amount:N2} Share Capital for {accountNumber}. Issued {officialReceiptNo}. New Total: ₱{newTotal:N2}."
                        );

                        return officialReceiptNo;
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
                ConnectionMonitor.SetOffline("Connection lost — contribution saved locally for sync.");
                return PostContributionOffline(contributionAccountId, amount, remarks, userId);
            }
        }

        // ==========================================
        // 4. UPDATE: Update Transaction Remarks
        // ==========================================
        public void UpdateRemarks(int transactionId, string? newRemarks)
        {
            if (!ConnectionMonitor.IsOnline || transactionId < 0)
            {
                UpdateRemarksOffline(transactionId, newRemarks);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        UPDATE dbo.ContributionTransactions
                        SET Remarks = @Remarks
                        WHERE TransactionId = @TxId;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Remarks", (object?)newRemarks ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@TxId", transactionId);
                        cmd.ExecuteNonQuery();
                    }

                    AuditLogger.Log("CONTRIBUTION_UPDATE_REMARKS", "Contributions", $"Updated remarks for Transaction ID #{transactionId}.");
                }
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — remarks update queued locally for sync.");
                UpdateRemarksOffline(transactionId, newRemarks);
            }
        }

        // ==========================================
        // 5. DELETE / VOID: Reversal of Misposted Contribution
        // ==========================================
        public void VoidContribution(int transactionId, string voidReason, int supervisorUserId)
        {
            if (string.IsNullOrWhiteSpace(voidReason))
                throw new ArgumentException("A reason must be provided to void an official receipt.");

            if (!ConnectionMonitor.IsOnline || transactionId < 0)
            {
                VoidContributionOffline(transactionId, voidReason, supervisorUserId);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        // 1. Fetch transaction details with lock
                        string getSql = @"
                            SELECT CT.ContributionAccountId, CT.Amount, CT.OfficialReceiptNo, CA.TotalContributed, CA.AccountNumber
                            FROM dbo.ContributionTransactions CT WITH (UPDLOCK, ROWLOCK)
                            INNER JOIN dbo.ContributionAccounts CA WITH (UPDLOCK, ROWLOCK) ON CT.ContributionAccountId = CA.ContributionAccountId
                            WHERE CT.TransactionId = @TxId;";

                        int accountId = 0;
                        decimal amount = 0;
                        string orNo = "";
                        decimal currentTotal = 0;
                        string accountNo = "";

                        using (var cmd = new SqlCommand(getSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@TxId", transactionId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read())
                                    throw new InvalidOperationException("Transaction record not found.");

                                accountId = reader.GetInt32(0);
                                amount = reader.GetDecimal(1);
                                orNo = reader.GetString(2);
                                currentTotal = reader.GetDecimal(3);
                                accountNo = reader.GetString(4);
                            }
                        }

                        if (currentTotal < amount)
                            throw new InvalidOperationException("Cannot void receipt: Current account balance is less than the original receipt amount.");

                        decimal reversedTotal = currentTotal - amount;

                        // 2. Reversal math on ContributionAccounts
                        string updateAccSql = @"
                            UPDATE dbo.ContributionAccounts
                            SET TotalContributed = @ReversedTotal
                            WHERE ContributionAccountId = @AccountId;";

                        using (var cmd = new SqlCommand(updateAccSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@ReversedTotal", reversedTotal);
                            cmd.Parameters.AddWithValue("@AccountId", accountId);
                            cmd.ExecuteNonQuery();
                        }

                        // 3. Mark Remarks in ContributionTransactions as VOIDED (protecting physical row for audit)
                        string voidTxSql = @"
                            UPDATE dbo.ContributionTransactions
                            SET Remarks = ISNULL(Remarks + ' | ', '') + '[VOIDED by User #' + CAST(@UserId AS NVARCHAR(10)) + ' Reason: ' + @Reason + ']'
                            WHERE TransactionId = @TxId;";

                        using (var cmd = new SqlCommand(voidTxSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@UserId", supervisorUserId);
                            cmd.Parameters.AddWithValue("@Reason", voidReason.Trim());
                            cmd.Parameters.AddWithValue("@TxId", transactionId);
                            cmd.ExecuteNonQuery();
                        }

                        tx.Commit();

                        // 4. Audit Log (3 parameters)
                        AuditLogger.Log(
                            "CONTRIBUTION_RECEIPT_VOIDED",
                            "Contributions",
                            $"Receipt {orNo} (₱{amount:N2}) for {accountNo} was VOIDED. Reversal balance: ₱{reversedTotal:N2}. Reason: {voidReason}."
                        );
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
                ConnectionMonitor.SetOffline("Connection lost — void queued locally for sync.");
                VoidContributionOffline(transactionId, voidReason, supervisorUserId);
            }
        }

        // ==========================================
        // 6. Summary Statistics for Cards
        // ==========================================
        public (decimal TotalCapital, int TotalContributors, int TotalReceipts) GetSummaryStats()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetSummaryStatsFromLocalDb();

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            ISNULL(SUM(TotalContributed), 0) AS TotalCapital,
                            COUNT(CASE WHEN TotalContributed > 0 THEN 1 END) AS TotalContributors,
                            (SELECT COUNT(*) FROM dbo.ContributionTransactions) AS TotalReceipts
                        FROM dbo.ContributionAccounts;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (
                                reader.GetDecimal(0),
                                reader.GetInt32(1),
                                reader.GetInt32(2)
                            );
                        }
                    }
                }

                return (0m, 0, 0);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached contribution summary.");
                return GetSummaryStatsFromLocalDb();
            }
        }

        // ==========================================
        // OFFLINE SQLITE READ / WRITE HELPERS
        // ==========================================
        private List<ContributionAccount> GetAccountsFromLocalDb(string search)
        {
            LocalDb.Initialize();
            var list = new List<ContributionAccount>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT CA.ContributionAccountId, CA.MemberId, CA.AccountNumber, CA.TotalContributed,
                       COALESCE(CA.MemberNo, M.MemberNo, '') AS MemberNo,
                       COALESCE(CA.FullName, M.FirstName || ' ' || M.LastName, '') AS FullName,
                       COALESCE(M.ContactNo, '') AS ContactNo,
                       COALESCE(M.MembershipStatus, 'Active') AS MembershipStatus
                FROM LocalContributionAccounts CA
                LEFT JOIN LocalMembers M ON CA.MemberId = M.MemberId
                WHERE (@search = ''
                       OR CA.AccountNumber LIKE @like
                       OR COALESCE(CA.MemberNo, M.MemberNo, '') LIKE @like
                       OR COALESCE(CA.FullName, M.FirstName || ' ' || M.LastName, '') LIKE @like)
                ORDER BY CA.ContributionAccountId DESC;";
            cmd.Parameters.AddWithValue("@search", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new ContributionAccount
                {
                    ContributionAccountId = r.GetInt32(0),
                    MemberId = r.GetInt32(1),
                    AccountNumber = r.GetString(2),
                    TotalContributed = Convert.ToDecimal(r.GetDouble(3)),
                    CreatedAt = DateTime.Now,
                    MemberNo = r.GetString(4),
                    FullName = r.GetString(5),
                    ContactNo = r.GetString(6),
                    MembershipStatus = r.GetString(7)
                });
            }
            return list;
        }

        private List<ContributionTransaction> GetTransactionsFromLocalDb(int contributionAccountId)
        {
            LocalDb.Initialize();
            var list = new List<ContributionTransaction>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT TransactionId, ContributionAccountId, Amount, TotalAfter,
                       OfficialReceiptNo, Remarks, TransactedBy, TransactedByName, TransactionDate
                FROM LocalContributionTransactions
                WHERE ContributionAccountId = @id
                ORDER BY TransactionId DESC;";
            cmd.Parameters.AddWithValue("@id", contributionAccountId);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new ContributionTransaction
                {
                    TransactionId = r.GetInt32(0),
                    ContributionAccountId = r.GetInt32(1),
                    Amount = Convert.ToDecimal(r.GetDouble(2)),
                    TotalAfter = Convert.ToDecimal(r.GetDouble(3)),
                    OfficialReceiptNo = r.GetString(4),
                    Remarks = r.IsDBNull(5) ? null : r.GetString(5),
                    TransactedBy = r.GetInt32(6),
                    TransactedByName = r.IsDBNull(7) ? "Staff" : r.GetString(7),
                    TransactionDate = DateTime.TryParse(r.GetString(8), out var dt) ? dt : DateTime.Now
                });
            }
            return list;
        }

        private string PostContributionOffline(int contributionAccountId, decimal amount, string? remarks, int userId)
        {
            LocalDb.Initialize();
            string draftOrNo = SyncQueueService.GenerateDraftNo("OR");
            string nowIso = DateTime.Now.ToString("o");
            string staffName = Session.CurrentUser?.FullName ?? "Staff";
            decimal newTotal;
            int localTxId;

            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                decimal currentTotal = 0m;
                using (var cCmd = conn.CreateCommand())
                {
                    cCmd.Transaction = tx;
                    cCmd.CommandText = "SELECT TotalContributed FROM LocalContributionAccounts WHERE ContributionAccountId = @id;";
                    cCmd.Parameters.AddWithValue("@id", contributionAccountId);
                    var val = cCmd.ExecuteScalar();
                    if (val == null || val == DBNull.Value)
                        throw new InvalidOperationException("Contribution account not found in local cache.");
                    currentTotal = Convert.ToDecimal(val);
                }

                newTotal = currentTotal + amount;

                using (var uCmd = conn.CreateCommand())
                {
                    uCmd.Transaction = tx;
                    uCmd.CommandText = "UPDATE LocalContributionAccounts SET TotalContributed = @tot, SyncStatus = 'PendingSync' WHERE ContributionAccountId = @id;";
                    uCmd.Parameters.AddWithValue("@tot", (double)newTotal);
                    uCmd.Parameters.AddWithValue("@id", contributionAccountId);
                    uCmd.ExecuteNonQuery();
                }

                localTxId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalContributionTransactions", "TransactionId");
                using (var iCmd = conn.CreateCommand())
                {
                    iCmd.Transaction = tx;
                    iCmd.CommandText = @"
                        INSERT INTO LocalContributionTransactions
                        (TransactionId, ContributionAccountId, Amount, TotalAfter, OfficialReceiptNo, Remarks, TransactedBy, TransactedByName, TransactionDate, SyncStatus)
                        VALUES (@tid, @aid, @amt, @tot, @orNo, @rem, @uid, @uname, @dt, 'PendingSync');";
                    iCmd.Parameters.AddWithValue("@tid", localTxId);
                    iCmd.Parameters.AddWithValue("@aid", contributionAccountId);
                    iCmd.Parameters.AddWithValue("@amt", (double)amount);
                    iCmd.Parameters.AddWithValue("@tot", (double)newTotal);
                    iCmd.Parameters.AddWithValue("@orNo", draftOrNo);
                    iCmd.Parameters.AddWithValue("@rem", (object?)remarks ?? DBNull.Value);
                    iCmd.Parameters.AddWithValue("@uid", userId);
                    iCmd.Parameters.AddWithValue("@uname", staffName);
                    iCmd.Parameters.AddWithValue("@dt", nowIso);
                    iCmd.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("ContributionTransaction", localTxId.ToString(), "Create", new
            {
                LocalTransactionId = localTxId,
                ContributionAccountId = contributionAccountId,
                Amount = amount,
                DraftOfficialReceiptNo = draftOrNo,
                Remarks = remarks,
                TransactedBy = userId,
                TransactionDate = nowIso
            });

            return draftOrNo;
        }

        private void UpdateRemarksOffline(int transactionId, string? newRemarks)
        {
            LocalDb.Initialize();
            using (var conn = LocalDb.GetOpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "UPDATE LocalContributionTransactions SET Remarks = @rem, SyncStatus = 'PendingSync' WHERE TransactionId = @id;";
                cmd.Parameters.AddWithValue("@rem", (object?)newRemarks ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@id", transactionId);
                cmd.ExecuteNonQuery();
            }

            SyncQueueService.Enqueue("ContributionTransaction", transactionId.ToString(), "UpdateRemarks", new
            {
                TransactionId = transactionId,
                Remarks = newRemarks
            });
        }

        private void VoidContributionOffline(int transactionId, string voidReason, int supervisorUserId)
        {
            LocalDb.Initialize();
            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                int accountId = 0;
                decimal amount = 0m;
                decimal currentTotal = 0m;

                using (var gCmd = conn.CreateCommand())
                {
                    gCmd.Transaction = tx;
                    gCmd.CommandText = @"
                        SELECT CT.ContributionAccountId, CT.Amount, CA.TotalContributed
                        FROM LocalContributionTransactions CT
                        INNER JOIN LocalContributionAccounts CA ON CT.ContributionAccountId = CA.ContributionAccountId
                        WHERE CT.TransactionId = @id;";
                    gCmd.Parameters.AddWithValue("@id", transactionId);
                    using var r = gCmd.ExecuteReader();
                    if (!r.Read()) throw new InvalidOperationException("Transaction record not found in local cache.");
                    accountId = r.GetInt32(0);
                    amount = Convert.ToDecimal(r.GetDouble(1));
                    currentTotal = Convert.ToDecimal(r.GetDouble(2));
                }

                if (currentTotal < amount)
                    throw new InvalidOperationException("Cannot void receipt: Current account balance is less than the original receipt amount.");

                decimal reversedTotal = currentTotal - amount;
                using (var uCmd = conn.CreateCommand())
                {
                    uCmd.Transaction = tx;
                    uCmd.CommandText = "UPDATE LocalContributionAccounts SET TotalContributed = @tot, SyncStatus = 'PendingSync' WHERE ContributionAccountId = @id;";
                    uCmd.Parameters.AddWithValue("@tot", (double)reversedTotal);
                    uCmd.Parameters.AddWithValue("@id", accountId);
                    uCmd.ExecuteNonQuery();
                }

                using (var vCmd = conn.CreateCommand())
                {
                    vCmd.Transaction = tx;
                    vCmd.CommandText = @"
                        UPDATE LocalContributionTransactions
                        SET Remarks = COALESCE(Remarks || ' | ', '') || '[VOIDED by User #' || @uid || ' Reason: ' || @reason || ']',
                            SyncStatus = 'PendingSync'
                        WHERE TransactionId = @id;";
                    vCmd.Parameters.AddWithValue("@uid", supervisorUserId);
                    vCmd.Parameters.AddWithValue("@reason", voidReason.Trim());
                    vCmd.Parameters.AddWithValue("@id", transactionId);
                    vCmd.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("ContributionTransaction", transactionId.ToString(), "Void", new
            {
                TransactionId = transactionId,
                VoidReason = voidReason.Trim(),
                SupervisorUserId = supervisorUserId
            });
        }

        private (decimal TotalCapital, int TotalContributors, int TotalReceipts) GetSummaryStatsFromLocalDb()
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT
                    COALESCE(SUM(TotalContributed), 0),
                    COUNT(CASE WHEN TotalContributed > 0 THEN 1 END),
                    (SELECT COUNT(*) FROM LocalContributionTransactions)
                FROM LocalContributionAccounts;";
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return (
                    r.IsDBNull(0) ? 0m : Convert.ToDecimal(r.GetDouble(0)),
                    r.IsDBNull(1) ? 0 : r.GetInt32(1),
                    r.IsDBNull(2) ? 0 : r.GetInt32(2)
                );
            }
            return (0m, 0, 0);
        }
    }
}