using System;
using System.Collections.Generic;
using System.Data;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Services
{
    public class SyncQueueItemView
    {
        public long QueueId { get; set; }
        public string OperationId { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public string EntityId { get; set; } = string.Empty;
        public string Operation { get; set; } = string.Empty;
        public string Timestamp { get; set; } = string.Empty;
        public string RoleName { get; set; } = string.Empty;
        public string TerminalId { get; set; } = string.Empty;
        public int RetryCount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ErrorMessage { get; set; }
    }

    public class SyncResultSummary
    {
        public bool Online { get; set; }
        public int PushedCount { get; set; }
        public int FailedOrConflictCount { get; set; }
        public string? Message { get; set; }
    }

    /// <summary>
    /// Phase 3 Automatic Sync Engine:
    /// - Pushes persistent SyncQueue items in FIFO order with idempotency (dbo.SyncOperationLog)
    /// - Reconciles negative local IDs and DRAFT numbers with official SQL Server IDs
    /// - Retries transient network errors with exponential backoff
    /// - Preserves business-rule failures/conflicts for user review
    /// - Pushes offline audit logs and pulls fresh server data into LocalDb
    /// </summary>
    public static class SyncEngineService
    {
        private static readonly object _syncLock = new();
        private static bool _isSyncing;
        private static readonly int[] _backoffSeconds = { 5, 15, 60, 180, 300 };

        public static event Action? SyncCompleted;

        public static async Task<SyncResultSummary> SyncAllAsync(bool forceRetryPending = false)
        {
            lock (_syncLock)
            {
                if (_isSyncing)
                    return new SyncResultSummary { Online = ConnectionMonitor.IsOnline, Message = "Sync already in progress." };
                _isSyncing = true;
            }

            try
            {
                bool reachable = await ConnectionMonitor.PingServerAsync();
                if (!reachable)
                {
                    return new SyncResultSummary { Online = false, Message = "Server unreachable. Working offline." };
                }

                ConnectionMonitor.SetSyncing();

                var summary = await Task.Run(() => ProcessQueueInternal(forceRetryPending));
                PushOfflineAuditLogs();

                // Pull fresh server state (LocalSyncPullService preserves any remaining PendingSync rows)
                bool pullOk = await LocalSyncPullService.PullAllAsync();

                if (!pullOk)
                {
                    ConnectionMonitor.SetSyncError("Sync pull failed.");
                }
                else if (summary.FailedOrConflictCount > 0)
                {
                    ConnectionMonitor.SetSyncError($"{summary.FailedOrConflictCount} item(s) need attention.");
                }
                else
                {
                    var now = DateTime.Now;
                    LocalDb.SetMetadata("LastSyncTime", now.ToString("O"));
                    ConnectionMonitor.SetOnline(now);
                }

                SyncQueueService.RaiseQueueChanged();
                SyncCompleted?.Invoke();
                return summary;
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "SyncEngineService.SyncAllAsync");
                ConnectionMonitor.SetSyncError(ex.Message);
                return new SyncResultSummary { Online = false, Message = ex.Message };
            }
            finally
            {
                lock (_syncLock) { _isSyncing = false; }
            }
        }

        private static SyncResultSummary ProcessQueueInternal(bool forceRetryPending)
        {
            LocalDb.Initialize();
            int pushed = 0;
            int attention = 0;

            using var sqlConn = Db.GetOpenConnection();
            EnsureServerSyncLogTable(sqlConn);

            using var sqliteConn = LocalDb.GetOpenConnection();
            var items = new List<(long QueueId, string OpId, string EntityType, string EntityId, string Operation, string Payload, int RetryCount)>();

            using (var cmd = sqliteConn.CreateCommand())
            {
                string nowIso = DateTime.UtcNow.ToString("O");
                cmd.CommandText = forceRetryPending
                    ? "SELECT QueueId, OperationId, EntityType, EntityId, Operation, Payload, RetryCount FROM SyncQueue WHERE Status IN ('pending', 'syncing') ORDER BY QueueId ASC;"
                    : "SELECT QueueId, OperationId, EntityType, EntityId, Operation, Payload, RetryCount FROM SyncQueue WHERE Status = 'pending' AND (NextRetryAt IS NULL OR NextRetryAt <= @now) ORDER BY QueueId ASC;";
                if (!forceRetryPending) cmd.Parameters.AddWithValue("@now", nowIso);

                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    items.Add((r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5), r.GetInt32(6)));
                }
            }

            foreach (var item in items)
            {
                UpdateQueueStatus(sqliteConn, item.QueueId, "syncing", item.RetryCount, null, null);

                try
                {
                    string json = LocalDb.UnprotectString(item.Payload);

                    // Idempotency check on SQL Server
                    string? existingServerId = GetProcessedServerId(sqlConn, item.OpId);
                    if (existingServerId == null)
                    {
                        existingServerId = ExecuteServerOperation(sqlConn, sqliteConn, item.EntityType, item.EntityId, item.Operation, json);
                        RecordServerSyncLog(sqlConn, item.OpId, item.EntityType, existingServerId);
                    }

                    UpdateQueueStatus(sqliteConn, item.QueueId, "synced", item.RetryCount, null, null);
                    pushed++;
                }
                catch (SqlException sqlEx)
                {
                    int nextRetry = item.RetryCount + 1;
                    int delaySec = _backoffSeconds[Math.Min(nextRetry - 1, _backoffSeconds.Length - 1)];
                    string nextAt = DateTime.UtcNow.AddSeconds(delaySec).ToString("O");
                    string status = nextRetry >= 5 ? "failed" : "pending";
                    if (status == "failed") attention++;

                    UpdateQueueStatus(sqliteConn, item.QueueId, status, nextRetry, $"Network/DB error: {sqlEx.Message}", nextAt);
                }
                catch (Exception ex) when (ex is InvalidOperationException || ex is ArgumentException)
                {
                    bool isConflict = ex.Message.Contains("Pending", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("already", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("Approved", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("Duplicate", StringComparison.OrdinalIgnoreCase)
                                   || ex.Message.Contains("exists", StringComparison.OrdinalIgnoreCase);

                    UpdateQueueStatus(sqliteConn, item.QueueId, isConflict ? "conflict" : "failed", item.RetryCount, ex.Message, null);
                    attention++;
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, $"SyncQueue #{item.QueueId}");
                    UpdateQueueStatus(sqliteConn, item.QueueId, "failed", item.RetryCount + 1, ex.Message, null);
                    attention++;
                }
            }

            // Count any pre-existing failed/conflict items too
            using (var cCmd = sqliteConn.CreateCommand())
            {
                cCmd.CommandText = "SELECT COUNT(*) FROM SyncQueue WHERE Status IN ('failed', 'conflict');";
                attention = Convert.ToInt32(cCmd.ExecuteScalar() ?? 0);
            }

            return new SyncResultSummary
            {
                Online = true,
                PushedCount = pushed,
                FailedOrConflictCount = attention,
                Message = pushed > 0 ? $"Synced {pushed} offline change(s)." : "Up to date."
            };
        }

        private static string ExecuteServerOperation(
            SqlConnection sqlConn,
            SqliteConnection sqliteConn,
            string entityType,
            string entityIdStr,
            string operation,
            string json)
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;

            switch (entityType)
            {
                case "Member":
                    return ExecuteMemberOp(sqlConn, sqliteConn, entityIdStr, operation, root);

                case "Loan":
                    return ExecuteLoanOp(sqlConn, sqliteConn, entityIdStr, operation, root);

                case "SavingsTransaction":
                    return ExecuteSavingsTxOp(sqlConn, sqliteConn, root);

                case "SavingsAccount":
                    return ExecuteSavingsStatusOp(sqliteConn, root);

                case "ContributionTransaction":
                    return ExecuteContributionOp(sqliteConn, entityIdStr, operation, root);

                case "LoanPayment":
                    return ExecuteLoanPaymentOp(sqliteConn, root);

                default:
                    throw new InvalidOperationException($"Unsupported sync entity type: {entityType}");
            }
        }

        private static string ExecuteMemberOp(SqlConnection sqlConn, SqliteConnection sqliteConn, string entityIdStr, string operation, JsonElement root)
        {
            if (operation == "Create")
            {
                int localMemberId = root.GetProperty("LocalMemberId").GetInt32();
                string firstName = root.GetProperty("FirstName").GetString() ?? "";
                string? middleName = root.TryGetProperty("MiddleName", out var mn) && mn.ValueKind != JsonValueKind.Null ? mn.GetString() : null;
                string lastName = root.GetProperty("LastName").GetString() ?? "";
                string? suffix = root.TryGetProperty("Suffix", out var sf) && sf.ValueKind != JsonValueKind.Null ? sf.GetString() : null;
                DateTime birthDate = root.GetProperty("BirthDate").GetDateTime();
                string gender = root.GetProperty("Gender").GetString() ?? "Male";
                string civilStatus = root.GetProperty("CivilStatus").GetString() ?? "Single";
                string contactNo = root.GetProperty("ContactNo").GetString() ?? "";
                string? email = root.TryGetProperty("Email", out var em) && em.ValueKind != JsonValueKind.Null ? em.GetString() : null;
                string address = root.GetProperty("Address").GetString() ?? "";
                string? occupation = root.TryGetProperty("Occupation", out var oc) && oc.ValueKind != JsonValueKind.Null ? oc.GetString() : null;
                decimal monthlyIncome = root.GetProperty("MonthlyIncome").GetDecimal();
                DateTime dateJoined = root.GetProperty("DateJoined").GetDateTime();
                int createdBy = root.TryGetProperty("CreatedBy", out var cb) ? cb.GetInt32() : 1;

                var member = new Member
                {
                    FirstName = firstName,
                    MiddleName = middleName,
                    LastName = lastName,
                    Suffix = suffix,
                    BirthDate = birthDate,
                    Gender = gender,
                    CivilStatus = civilStatus,
                    ContactNo = contactNo,
                    Email = email,
                    Address = address,
                    Occupation = occupation,
                    MonthlyIncome = monthlyIncome,
                    DateJoined = dateJoined
                };

                int serverMemberId = new MemberRepository().InsertWithAccountsOnline(member, createdBy);

                // Lookup generated MemberNo, SavingsAccountId, ContributionAccountId on SQL Server
                string officialMemberNo = "";
                int serverSavId = 0, serverCapId = 0;

                using (var qCmd = new SqlCommand("SELECT MemberNo FROM dbo.Members WHERE MemberId = @id;", sqlConn))
                {
                    qCmd.Parameters.AddWithValue("@id", serverMemberId);
                    officialMemberNo = qCmd.ExecuteScalar()?.ToString() ?? "";
                }
                using (var qCmd = new SqlCommand("SELECT TOP 1 SavingsAccountId FROM dbo.SavingsAccounts WHERE MemberId = @id;", sqlConn))
                {
                    qCmd.Parameters.AddWithValue("@id", serverMemberId);
                    serverSavId = Convert.ToInt32(qCmd.ExecuteScalar() ?? 0);
                }
                using (var qCmd = new SqlCommand("SELECT TOP 1 ContributionAccountId FROM dbo.ContributionAccounts WHERE MemberId = @id;", sqlConn))
                {
                    qCmd.Parameters.AddWithValue("@id", serverMemberId);
                    serverCapId = Convert.ToInt32(qCmd.ExecuteScalar() ?? 0);
                }

                // Record ID mappings & reconcile local child references
                SaveIdMap(sqliteConn, "Member", localMemberId, serverMemberId, officialMemberNo);

                int localSavId = GetScalarInt(sqliteConn, "SELECT IFNULL(SavingsAccountId, 0) FROM LocalSavingsAccounts WHERE MemberId = @mid LIMIT 1;", ("@mid", localMemberId));
                if (localSavId < 0 && serverSavId > 0)
                {
                    SaveIdMap(sqliteConn, "SavingsAccount", localSavId, serverSavId, null);
                    ExecuteSqlite(sqliteConn, "DELETE FROM LocalSavingsAccounts WHERE SavingsAccountId = @id;", ("@id", localSavId));
                }

                int localCapId = GetScalarInt(sqliteConn, "SELECT IFNULL(ContributionAccountId, 0) FROM LocalContributionAccounts WHERE MemberId = @mid LIMIT 1;", ("@mid", localMemberId));
                if (localCapId < 0 && serverCapId > 0)
                {
                    SaveIdMap(sqliteConn, "ContributionAccount", localCapId, serverCapId, null);
                    ExecuteSqlite(sqliteConn, "DELETE FROM LocalContributionAccounts WHERE ContributionAccountId = @id;", ("@id", localCapId));
                }

                ExecuteSqlite(sqliteConn, "UPDATE LocalLoans SET MemberId = @sid, MemberNo = @mno WHERE MemberId = @lid;",
                    ("@sid", serverMemberId), ("@mno", officialMemberNo), ("@lid", localMemberId));
                ExecuteSqlite(sqliteConn, "DELETE FROM LocalMembers WHERE MemberId = @lid;", ("@lid", localMemberId));

                return serverMemberId.ToString();
            }

            if (operation == "Update")
            {
                int rawId = root.GetProperty("MemberId").GetInt32();
                int serverId = ResolveId(sqliteConn, "Member", rawId);
                var member = JsonSerializer.Deserialize<Member>(root.GetRawText())
                    ?? throw new InvalidOperationException("Invalid member payload.");
                member.MemberId = serverId;
                new MemberRepository().UpdateOnline(member);
                ExecuteSqlite(sqliteConn, "UPDATE LocalMembers SET SyncStatus = 'Synced' WHERE MemberId = @id;", ("@id", rawId));
                return serverId.ToString();
            }

            if (operation == "UpdateStatus")
            {
                int rawId = root.GetProperty("MemberId").GetInt32();
                int serverId = ResolveId(sqliteConn, "Member", rawId);
                string status = root.GetProperty("Status").GetString() ?? "Active";
                new MemberRepository().SetStatusOnline(serverId, status);
                ExecuteSqlite(sqliteConn, "UPDATE LocalMembers SET SyncStatus = 'Synced' WHERE MemberId = @id;", ("@id", rawId));
                return serverId.ToString();
            }

            throw new InvalidOperationException($"Unknown Member operation: {operation}");
        }

        private static string ExecuteLoanOp(SqlConnection sqlConn, SqliteConnection sqliteConn, string entityIdStr, string operation, JsonElement root)
        {
            var repo = new LoanRepository();

            if (operation == "Create")
            {
                int localLoanId = root.GetProperty("LocalLoanId").GetInt32();
                int rawMemberId = root.GetProperty("MemberId").GetInt32();
                int serverMemberId = ResolveId(sqliteConn, "Member", rawMemberId);

                var loan = new Loan
                {
                    MemberId = serverMemberId,
                    LoanType = root.GetProperty("LoanType").GetString() ?? "Regular",
                    PrincipalAmount = root.GetProperty("PrincipalAmount").GetDecimal(),
                    InterestRate = root.GetProperty("InterestRate").GetDecimal(),
                    TermMonths = root.GetProperty("TermMonths").GetInt32()
                };
                int createdBy = root.TryGetProperty("CreatedBy", out var cb) ? cb.GetInt32() : 1;

                int serverLoanId = repo.ApplyLoan(loan, createdBy);
                string officialLoanNo = "";
                using (var cmd = new SqlCommand("SELECT LoanNumber FROM dbo.Loans WHERE LoanId = @id;", sqlConn))
                {
                    cmd.Parameters.AddWithValue("@id", serverLoanId);
                    officialLoanNo = cmd.ExecuteScalar()?.ToString() ?? "";
                }

                SaveIdMap(sqliteConn, "Loan", localLoanId, serverLoanId, officialLoanNo);
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoanSchedules SET LoanId = @sid WHERE LoanId = @lid;", ("@sid", serverLoanId), ("@lid", localLoanId));
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoanPayments SET LoanId = @sid, LoanNumber = @lno WHERE LoanId = @lid;", ("@sid", serverLoanId), ("@lno", officialLoanNo), ("@lid", localLoanId));
                ExecuteSqlite(sqliteConn, "DELETE FROM LocalLoans WHERE LoanId = @lid;", ("@lid", localLoanId));

                return serverLoanId.ToString();
            }

            if (operation == "Approve")
            {
                int rawLoanId = root.GetProperty("LoanId").GetInt32();
                int serverLoanId = ResolveId(sqliteConn, "Loan", rawLoanId);
                int approvedBy = root.GetProperty("ApprovedBy").GetInt32();
                repo.ApproveLoan(serverLoanId, approvedBy);
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoans SET SyncStatus = 'Synced' WHERE LoanId = @id;", ("@id", serverLoanId));
                return serverLoanId.ToString();
            }

            if (operation == "Reject")
            {
                int rawLoanId = root.GetProperty("LoanId").GetInt32();
                int serverLoanId = ResolveId(sqliteConn, "Loan", rawLoanId);
                string reason = root.GetProperty("Reason").GetString() ?? "Rejected";
                int rejectedBy = root.GetProperty("RejectedBy").GetInt32();
                repo.RejectLoan(serverLoanId, reason, rejectedBy);
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoans SET SyncStatus = 'Synced' WHERE LoanId = @id;", ("@id", serverLoanId));
                return serverLoanId.ToString();
            }

            if (operation == "Release")
            {
                int rawLoanId = root.GetProperty("LoanId").GetInt32();
                int serverLoanId = ResolveId(sqliteConn, "Loan", rawLoanId);
                int releasedBy = root.GetProperty("ReleasedBy").GetInt32();
                repo.ReleaseLoan(serverLoanId, releasedBy);
                ExecuteSqlite(sqliteConn, "DELETE FROM LocalLoanSchedules WHERE ScheduleId < 0 AND LoanId = @id;", ("@id", serverLoanId));
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoans SET SyncStatus = 'Synced' WHERE LoanId = @id;", ("@id", serverLoanId));
                return serverLoanId.ToString();
            }

            if (operation == "Cancel")
            {
                int rawLoanId = root.GetProperty("LoanId").GetInt32();
                int serverLoanId = ResolveId(sqliteConn, "Loan", rawLoanId);
                repo.CancelApplication(serverLoanId);
                ExecuteSqlite(sqliteConn, "UPDATE LocalLoans SET SyncStatus = 'Synced' WHERE LoanId = @id;", ("@id", serverLoanId));
                return serverLoanId.ToString();
            }

            throw new InvalidOperationException($"Unknown Loan operation: {operation}");
        }

        private static string ExecuteSavingsTxOp(SqlConnection sqlConn, SqliteConnection sqliteConn, JsonElement root)
        {
            int localTxId = root.GetProperty("LocalTransactionId").GetInt32();
            int rawAccountId = root.GetProperty("SavingsAccountId").GetInt32();
            int serverAccountId = ResolveId(sqliteConn, "SavingsAccount", rawAccountId);
            string txType = root.GetProperty("TransactionType").GetString() ?? "Deposit";
            decimal amount = root.GetProperty("Amount").GetDecimal();
            string remarks = root.TryGetProperty("Remarks", out var rem) && rem.ValueKind != JsonValueKind.Null ? (rem.GetString() ?? "") : "";
            int userId = root.GetProperty("TransactedBy").GetInt32();

            var (refNo, _) = new SavingsRepository().PostTransaction(serverAccountId, txType, amount, remarks, userId);

            ExecuteSqlite(sqliteConn, "DELETE FROM LocalSavingsTransactions WHERE TransactionId = @id;", ("@id", localTxId));
            ExecuteSqlite(sqliteConn, "UPDATE LocalSavingsAccounts SET SyncStatus = 'Synced' WHERE SavingsAccountId = @aid;", ("@aid", serverAccountId));
            return refNo;
        }

        private static string ExecuteSavingsStatusOp(SqliteConnection sqliteConn, JsonElement root)
        {
            int rawAccountId = root.GetProperty("SavingsAccountId").GetInt32();
            int serverAccountId = ResolveId(sqliteConn, "SavingsAccount", rawAccountId);
            string status = root.GetProperty("Status").GetString() ?? "Active";
            new SavingsRepository().UpdateAccountStatus(serverAccountId, status);
            ExecuteSqlite(sqliteConn, "UPDATE LocalSavingsAccounts SET SyncStatus = 'Synced' WHERE SavingsAccountId = @aid;", ("@aid", serverAccountId));
            return serverAccountId.ToString();
        }

        private static string ExecuteContributionOp(SqliteConnection sqliteConn, string entityIdStr, string operation, JsonElement root)
        {
            var repo = new ContributionRepository();

            if (operation == "Create")
            {
                int localTxId = root.GetProperty("LocalTransactionId").GetInt32();
                int rawAccountId = root.GetProperty("ContributionAccountId").GetInt32();
                int serverAccountId = ResolveId(sqliteConn, "ContributionAccount", rawAccountId);
                decimal amount = root.GetProperty("Amount").GetDecimal();
                string? remarks = root.TryGetProperty("Remarks", out var rem) && rem.ValueKind != JsonValueKind.Null ? rem.GetString() : null;
                int userId = root.GetProperty("TransactedBy").GetInt32();

                string officialOr = repo.PostContribution(serverAccountId, amount, remarks, userId);
                ExecuteSqlite(sqliteConn, "DELETE FROM LocalContributionTransactions WHERE TransactionId = @id;", ("@id", localTxId));
                ExecuteSqlite(sqliteConn, "UPDATE LocalContributionAccounts SET SyncStatus = 'Synced' WHERE ContributionAccountId = @aid;", ("@aid", serverAccountId));
                return officialOr;
            }

            if (operation == "UpdateRemarks")
            {
                int txId = root.GetProperty("TransactionId").GetInt32();
                string? remarks = root.TryGetProperty("Remarks", out var rem) && rem.ValueKind != JsonValueKind.Null ? rem.GetString() : null;
                repo.UpdateRemarks(txId, remarks);
                ExecuteSqlite(sqliteConn, "UPDATE LocalContributionTransactions SET SyncStatus = 'Synced' WHERE TransactionId = @id;", ("@id", txId));
                return txId.ToString();
            }

            if (operation == "Void")
            {
                int txId = root.GetProperty("TransactionId").GetInt32();
                string reason = root.GetProperty("VoidReason").GetString() ?? "Voided offline";
                int supervisorId = root.GetProperty("SupervisorUserId").GetInt32();
                repo.VoidContribution(txId, reason, supervisorId);
                ExecuteSqlite(sqliteConn, "UPDATE LocalContributionTransactions SET SyncStatus = 'Synced' WHERE TransactionId = @id;", ("@id", txId));
                return txId.ToString();
            }

            throw new InvalidOperationException($"Unknown Contribution operation: {operation}");
        }

        private static string ExecuteLoanPaymentOp(SqliteConnection sqliteConn, JsonElement root)
        {
            int localPayId = root.GetProperty("LocalPaymentId").GetInt32();
            int rawLoanId = root.GetProperty("LoanId").GetInt32();
            int serverLoanId = ResolveId(sqliteConn, "Loan", rawLoanId);
            decimal payAmt = root.GetProperty("PaymentAmount").GetDecimal();
            decimal penAmt = root.GetProperty("PenaltyAmount").GetDecimal();
            string mode = root.GetProperty("PaymentMode").GetString() ?? "Cash";
            int tellerId = root.GetProperty("TellerUserId").GetInt32();

            string officialOr = new CollectionRepository().ProcessPayment(serverLoanId, payAmt, penAmt, mode, tellerId);
            ExecuteSqlite(sqliteConn, "DELETE FROM LocalLoanPayments WHERE PaymentId = @id;", ("@id", localPayId));
            return officialOr;
        }

        private static void PushOfflineAuditLogs()
        {
            try
            {
                using var sqliteConn = LocalDb.GetOpenConnection();
                var logs = new List<(long Id, string User, string Action, string Module, string Details, string Ts)>();

                using (var cmd = sqliteConn.CreateCommand())
                {
                    cmd.CommandText = "SELECT LogId, Username, Action, Module, IFNULL(Details,''), Timestamp FROM LocalAuditLogs WHERE Synced = 0 ORDER BY LogId ASC;";
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                        logs.Add((r.GetInt64(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)));
                }

                if (logs.Count == 0) return;

                using var sqlConn = Db.GetOpenConnection();
                foreach (var log in logs)
                {
                    using (var cmd = new SqlCommand(@"
                        INSERT INTO dbo.AuditLogs (Username, Action, Module, Details, Timestamp)
                        VALUES (@u, @a, @m, @d, @ts);", sqlConn))
                    {
                        cmd.Parameters.AddWithValue("@u", log.User);
                        cmd.Parameters.AddWithValue("@a", log.Action);
                        cmd.Parameters.AddWithValue("@m", log.Module);
                        cmd.Parameters.AddWithValue("@d", log.Details);
                        cmd.Parameters.AddWithValue("@ts", DateTime.TryParse(log.Ts, out var dt) ? dt : DateTime.Now);
                        cmd.ExecuteNonQuery();
                    }

                    ExecuteSqlite(sqliteConn, "UPDATE LocalAuditLogs SET Synced = 1 WHERE LogId = @id;", ("@id", log.Id));
                }
            }
            catch { /* Retry on next sync */ }
        }

        // ====================================================================
        // QUEUE MANAGEMENT FOR UI (SyncStatusForm)
        // ====================================================================
        public static List<SyncQueueItemView> GetQueueItems()
        {
            LocalDb.Initialize();
            var list = new List<SyncQueueItemView>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT QueueId, OperationId, EntityType, EntityId, Operation, Timestamp, RoleName, TerminalId, RetryCount, Status, ErrorMessage
                FROM SyncQueue
                ORDER BY CASE Status WHEN 'conflict' THEN 0 WHEN 'failed' THEN 1 WHEN 'pending' THEN 2 WHEN 'syncing' THEN 3 ELSE 4 END, QueueId DESC
                LIMIT 100;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new SyncQueueItemView
                {
                    QueueId = r.GetInt64(0),
                    OperationId = r.GetString(1),
                    EntityType = r.GetString(2),
                    EntityId = r.GetString(3),
                    Operation = r.GetString(4),
                    Timestamp = r.GetString(5),
                    RoleName = r.GetString(6),
                    TerminalId = r.GetString(7),
                    RetryCount = r.GetInt32(8),
                    Status = r.GetString(9),
                    ErrorMessage = r.IsDBNull(10) ? null : r.GetString(10)
                });
            }
            return list;
        }

        public static void RetryItem(long queueId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            ExecuteSqlite(conn, "UPDATE SyncQueue SET Status = 'pending', NextRetryAt = NULL, ErrorMessage = NULL WHERE QueueId = @id;", ("@id", queueId));
            SyncQueueService.RaiseQueueChanged();
        }

        public static void DiscardItem(long queueId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();

            string entityType = "", entityId = "", op = "";
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT EntityType, EntityId, Operation FROM SyncQueue WHERE QueueId = @id;";
                cmd.Parameters.AddWithValue("@id", queueId);
                using var r = cmd.ExecuteReader();
                if (r.Read())
                {
                    entityType = r.GetString(0);
                    entityId = r.GetString(1);
                    op = r.GetString(2);
                }
            }

            // If discarding an offline-created draft, remove its negative-ID local row too
            if (op == "Create" && int.TryParse(entityId, out int negId) && negId < 0)
            {
                if (entityType == "Member")
                {
                    ExecuteSqlite(conn, "DELETE FROM LocalSavingsAccounts WHERE MemberId = @id AND SavingsAccountId < 0;", ("@id", negId));
                    ExecuteSqlite(conn, "DELETE FROM LocalContributionAccounts WHERE MemberId = @id AND ContributionAccountId < 0;", ("@id", negId));
                    ExecuteSqlite(conn, "DELETE FROM LocalMembers WHERE MemberId = @id;", ("@id", negId));
                }
                else if (entityType == "Loan")
                {
                    ExecuteSqlite(conn, "DELETE FROM LocalLoans WHERE LoanId = @id;", ("@id", negId));
                }
                else if (entityType == "SavingsTransaction")
                {
                    ExecuteSqlite(conn, "DELETE FROM LocalSavingsTransactions WHERE TransactionId = @id;", ("@id", negId));
                }
                else if (entityType == "ContributionTransaction")
                {
                    ExecuteSqlite(conn, "DELETE FROM LocalContributionTransactions WHERE TransactionId = @id;", ("@id", negId));
                }
                else if (entityType == "LoanPayment")
                {
                    ExecuteSqlite(conn, "DELETE FROM LocalLoanPayments WHERE PaymentId = @id;", ("@id", negId));
                }
            }

            ExecuteSqlite(conn, "DELETE FROM SyncQueue WHERE QueueId = @id;", ("@id", queueId));
            SyncQueueService.RaiseQueueChanged();
        }

        // ====================================================================
        // HELPERS: SQL Server Idempotency + SQLite ID Resolution
        // ====================================================================
        private static void EnsureServerSyncLogTable(SqlConnection sqlConn)
        {
            string sql = @"
                IF OBJECT_ID('dbo.SyncOperationLog', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.SyncOperationLog (
                        OperationId NVARCHAR(64) NOT NULL PRIMARY KEY,
                        EntityType NVARCHAR(50) NOT NULL,
                        ServerEntityId NVARCHAR(50) NULL,
                        ProcessedAt DATETIME2 NOT NULL DEFAULT GETDATE()
                    );
                END";
            using var cmd = new SqlCommand(sql, sqlConn);
            cmd.ExecuteNonQuery();
        }

        private static string? GetProcessedServerId(SqlConnection sqlConn, string opId)
        {
            using var cmd = new SqlCommand("SELECT ISNULL(ServerEntityId, '') FROM dbo.SyncOperationLog WHERE OperationId = @opId;", sqlConn);
            cmd.Parameters.AddWithValue("@opId", opId);
            var res = cmd.ExecuteScalar();
            return res == null || res == DBNull.Value ? null : res.ToString();
        }

        private static void RecordServerSyncLog(SqlConnection sqlConn, string opId, string entityType, string? serverId)
        {
            using var cmd = new SqlCommand(@"
                IF NOT EXISTS (SELECT 1 FROM dbo.SyncOperationLog WHERE OperationId = @opId)
                INSERT INTO dbo.SyncOperationLog (OperationId, EntityType, ServerEntityId)
                VALUES (@opId, @et, @sid);", sqlConn);
            cmd.Parameters.AddWithValue("@opId", opId);
            cmd.Parameters.AddWithValue("@et", entityType);
            cmd.Parameters.AddWithValue("@sid", (object?)serverId ?? DBNull.Value);
            cmd.ExecuteNonQuery();
        }

        private static int ResolveId(SqliteConnection sqliteConn, string entityType, int id)
        {
            if (id > 0) return id;
            using var cmd = sqliteConn.CreateCommand();
            cmd.CommandText = "SELECT ServerId FROM LocalIdMap WHERE EntityType = @et AND LocalId = @lid;";
            cmd.Parameters.AddWithValue("@et", entityType);
            cmd.Parameters.AddWithValue("@lid", id);
            var res = cmd.ExecuteScalar();
            if (res == null || res == DBNull.Value)
                throw new InvalidOperationException($"Parent {entityType} (#{id}) has not synced yet.");
            return Convert.ToInt32(res);
        }

        private static void SaveIdMap(SqliteConnection sqliteConn, string entityType, int localId, int serverId, string? officialNo)
        {
            using var cmd = sqliteConn.CreateCommand();
            cmd.CommandText = @"
                INSERT OR REPLACE INTO LocalIdMap (EntityType, LocalId, ServerId, OfficialNo, MappedAt)
                VALUES (@et, @lid, @sid, @no, @dt);";
            cmd.Parameters.AddWithValue("@et", entityType);
            cmd.Parameters.AddWithValue("@lid", localId);
            cmd.Parameters.AddWithValue("@sid", serverId);
            cmd.Parameters.AddWithValue("@no", (object?)officialNo ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@dt", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
        }

        private static void UpdateQueueStatus(SqliteConnection conn, long queueId, string status, int retryCount, string? error, string? nextRetryAt)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                UPDATE SyncQueue
                SET Status = @st, RetryCount = @rc, ErrorMessage = @err, NextRetryAt = @nra
                WHERE QueueId = @qid;";
            cmd.Parameters.AddWithValue("@st", status);
            cmd.Parameters.AddWithValue("@rc", retryCount);
            cmd.Parameters.AddWithValue("@err", (object?)error ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@nra", (object?)nextRetryAt ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@qid", queueId);
            cmd.ExecuteNonQuery();
        }

        private static int GetScalarInt(SqliteConnection conn, string sql, params (string Name, object Val)[] parameters)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (name, val) in parameters) cmd.Parameters.AddWithValue(name, val);
            var res = cmd.ExecuteScalar();
            return res == null || res == DBNull.Value ? 0 : Convert.ToInt32(res);
        }

        private static void ExecuteSqlite(SqliteConnection conn, string sql, params (string Name, object Val)[] parameters)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = sql;
            foreach (var (name, val) in parameters) cmd.Parameters.AddWithValue(name, val);
            cmd.ExecuteNonQuery();
        }
    }
}
