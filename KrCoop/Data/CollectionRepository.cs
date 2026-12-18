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
    public class CollectionRepository
    {
        // ==========================================
        // 1. READ: Active Loans Eligible for Collection
        // ==========================================
        public List<Loan> GetLoansForCollection(string search = "")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetLoansForCollectionFromLocalDb(search);

            try
            {
                var list = new List<Loan>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT L.LoanId, L.MemberId, L.LoanNumber, L.LoanType, L.PrincipalAmount,
                               L.InterestRate, L.TermMonths, L.MonthlyAmortization, L.TotalPayable,
                               L.TotalPaid, L.RemainingBalance, L.Status, L.ApplicationDate,
                               L.ApprovedDate, L.ReleaseDate,
                               M.MemberNo,
                               M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName AS FullName
                        FROM dbo.Loans L
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        WHERE L.Status = 'Released'
                          AND (@Search = '' 
                               OR M.FirstName LIKE @LikeSearch 
                               OR M.LastName LIKE @LikeSearch 
                               OR M.MemberNo LIKE @LikeSearch 
                               OR L.LoanNumber LIKE @LikeSearch)
                        ORDER BY L.LoanId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new Loan
                                {
                                    LoanId = reader.GetInt32(reader.GetOrdinal("LoanId")),
                                    MemberId = reader.GetInt32(reader.GetOrdinal("MemberId")),
                                    LoanNumber = reader.GetString(reader.GetOrdinal("LoanNumber")),
                                    LoanType = reader.GetString(reader.GetOrdinal("LoanType")),
                                    PrincipalAmount = reader.GetDecimal(reader.GetOrdinal("PrincipalAmount")),
                                    InterestRate = reader.GetDecimal(reader.GetOrdinal("InterestRate")),
                                    TermMonths = reader.GetInt32(reader.GetOrdinal("TermMonths")),
                                    MonthlyAmortization = reader.GetDecimal(reader.GetOrdinal("MonthlyAmortization")),
                                    TotalPayable = reader.GetDecimal(reader.GetOrdinal("TotalPayable")),
                                    TotalPaid = reader.GetDecimal(reader.GetOrdinal("TotalPaid")),
                                    RemainingBalance = reader.GetDecimal(reader.GetOrdinal("RemainingBalance")),
                                    Status = reader.GetString(reader.GetOrdinal("Status")),
                                    ApplicationDate = reader.GetDateTime(reader.GetOrdinal("ApplicationDate")),
                                    MemberNo = reader.GetString(reader.GetOrdinal("MemberNo")),
                                    FullName = reader.GetString(reader.GetOrdinal("FullName"))
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached released loans.");
                return GetLoansForCollectionFromLocalDb(search);
            }
        }

        // ==========================================
        // 2. READ: Get Payments History (All or per Loan)
        // ==========================================
        public List<LoanPayment> GetPaymentHistory(int? loanId = null, string search = "")
        {
            if (!ConnectionMonitor.IsOnline || (loanId.HasValue && loanId.Value < 0))
                return GetPaymentHistoryFromLocalDb(loanId, search);

            try
            {
                var list = new List<LoanPayment>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT LP.PaymentId, LP.LoanId, LP.OfficialReceiptNo, LP.PaymentDate,
                               LP.TotalAmountPaid, LP.PrincipalPaid, LP.InterestPaid, LP.PenaltyPaid,
                               LP.PaymentMode, LP.ReceivedBy,
                               L.LoanNumber, M.MemberNo,
                               M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName AS MemberFullName,
                               U.FullName AS TellerName
                        FROM dbo.LoanPayments LP
                        INNER JOIN dbo.Loans L ON LP.LoanId = L.LoanId
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        INNER JOIN dbo.Users U ON LP.ReceivedBy = U.UserId
                        WHERE (@LoanId IS NULL OR LP.LoanId = @LoanId)
                          AND (@Search = '' 
                               OR LP.OfficialReceiptNo LIKE @LikeSearch
                               OR L.LoanNumber LIKE @LikeSearch
                               OR M.FirstName LIKE @LikeSearch
                               OR M.LastName LIKE @LikeSearch)
                        ORDER BY LP.PaymentId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@LoanId", (object?)loanId ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new LoanPayment
                                {
                                    PaymentId = reader.GetInt32(reader.GetOrdinal("PaymentId")),
                                    LoanId = reader.GetInt32(reader.GetOrdinal("LoanId")),
                                    OfficialReceiptNo = reader.GetString(reader.GetOrdinal("OfficialReceiptNo")),
                                    PaymentDate = reader.GetDateTime(reader.GetOrdinal("PaymentDate")),
                                    TotalAmountPaid = reader.GetDecimal(reader.GetOrdinal("TotalAmountPaid")),
                                    PrincipalPaid = reader.GetDecimal(reader.GetOrdinal("PrincipalPaid")),
                                    InterestPaid = reader.GetDecimal(reader.GetOrdinal("InterestPaid")),
                                    PenaltyPaid = reader.GetDecimal(reader.GetOrdinal("PenaltyPaid")),
                                    PaymentMode = reader.GetString(reader.GetOrdinal("PaymentMode")),
                                    ReceivedBy = reader.GetInt32(reader.GetOrdinal("ReceivedBy")),
                                    LoanNumber = reader.GetString(reader.GetOrdinal("LoanNumber")),
                                    MemberNo = reader.GetString(reader.GetOrdinal("MemberNo")),
                                    MemberFullName = reader.GetString(reader.GetOrdinal("MemberFullName")),
                                    TellerName = reader.GetString(reader.GetOrdinal("TellerName"))
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached payment history.");
                return GetPaymentHistoryFromLocalDb(loanId, search);
            }
        }

        // ==========================================
        // 3. CREATE: Process Payment with Waterfall Allocation
        // ==========================================
        public string ProcessPayment(int loanId, decimal paymentAmount, decimal penaltyAmount, string paymentMode, int tellerUserId)
        {
            if (paymentAmount <= 0)
                throw new ArgumentException("Payment amount must be greater than zero.");

            if (!ConnectionMonitor.IsOnline || loanId < 0)
                return ProcessPaymentOffline(loanId, paymentAmount, penaltyAmount, paymentMode, tellerUserId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        // 1. Lock and retrieve loan details
                        string getLoanSql = @"
                            SELECT LoanNumber, RemainingBalance, TotalPaid, TotalPayable, Status
                            FROM dbo.Loans WITH (UPDLOCK, ROWLOCK)
                            WHERE LoanId = @LoanId;";

                        string loanNumber = "";
                        decimal remBalance = 0;
                        decimal totalPaid = 0;
                        decimal totalPayable = 0;

                        using (var cmd = new SqlCommand(getLoanSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read()) throw new InvalidOperationException("Loan record not found.");
                                if (reader.GetString(4) != "Released") throw new InvalidOperationException("Payments can only be collected on Released loans.");

                                loanNumber = reader.GetString(0);
                                remBalance = reader.GetDecimal(1);
                                totalPaid = reader.GetDecimal(2);
                                totalPayable = reader.GetDecimal(3);
                            }
                        }

                        // 2. Atomic Receipt Counter Increment (OR-YYYY-XXXXXX)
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
                            var pNext = new SqlParameter("@NextSeq", SqlDbType.Int) { Direction = ParameterDirection.Output };
                            cmd.Parameters.Add(pNext);
                            cmd.ExecuteNonQuery();
                            nextSeq = (int)pNext.Value;
                        }

                        string officialReceiptNo = $"OR-{currentYear}-{nextSeq:D6}";

                        // 3. Waterfall Payment Allocation (Installment by Installment)
                        // Fetch unpaid or partially paid schedules in chronological order
                        string getSchedSql = @"
                            SELECT ScheduleId, InstallmentNo, PrincipalDue, InterestDue, TotalDue, AmountPaid
                            FROM dbo.LoanSchedules WITH (UPDLOCK, ROWLOCK)
                            WHERE LoanId = @LoanId AND Status <> 'Paid'
                            ORDER BY InstallmentNo ASC;";

                        var schedules = new List<(int SchedId, decimal Due, decimal Paid, decimal Pdue, decimal Idue)>();
                        using (var cmd = new SqlCommand(getSchedSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                while (reader.Read())
                                {
                                    schedules.Add((
                                        reader.GetInt32(0),
                                        reader.GetDecimal(4),
                                        reader.GetDecimal(5),
                                        reader.GetDecimal(2),
                                        reader.GetDecimal(3)
                                    ));
                                }
                            }
                        }

                        decimal remainingToAllocate = paymentAmount - penaltyAmount;
                        decimal totalPrincipalPaid = 0;
                        decimal totalInterestPaid = 0;

                        foreach (var s in schedules)
                        {
                            if (remainingToAllocate <= 0) break;

                            decimal unpaidOnSchedule = s.Due - s.Paid;
                            decimal apply = Math.Min(remainingToAllocate, unpaidOnSchedule);

                            // Allocation ratio between interest & principal for this installment
                            decimal interestRatio = s.Idue / s.Due;
                            decimal interestPortion = Math.Round(apply * interestRatio, 2);
                            decimal principalPortion = apply - interestPortion;

                            totalInterestPaid += interestPortion;
                            totalPrincipalPaid += principalPortion;

                            decimal newAmountPaid = s.Paid + apply;
                            string newStatus = (newAmountPaid >= s.Due) ? "Paid" : "Partially Paid";
                            object paidDateParam = (newStatus == "Paid") ? (object)DateTime.Now : DBNull.Value;

                            string updateSchedSql = @"
                                UPDATE dbo.LoanSchedules
                                SET AmountPaid = @AmtPaid, Status = @Status, PaidDate = @PaidDate
                                WHERE ScheduleId = @SchedId;";

                            using (var cmd = new SqlCommand(updateSchedSql, conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@AmtPaid", newAmountPaid);
                                cmd.Parameters.AddWithValue("@Status", newStatus);
                                cmd.Parameters.AddWithValue("@PaidDate", paidDateParam);
                                cmd.Parameters.AddWithValue("@SchedId", s.SchedId);
                                cmd.ExecuteNonQuery();
                            }

                            remainingToAllocate -= apply;
                        }

                        // 4. Update Loans Table
                        decimal newTotalPaid = totalPaid + (paymentAmount - penaltyAmount);
                        decimal newRemainingBalance = Math.Max(0, remBalance - (paymentAmount - penaltyAmount));
                        string newLoanStatus = (newRemainingBalance <= 0) ? "Fully Paid" : "Released";

                        string updateLoanSql = @"
                            UPDATE dbo.Loans
                            SET TotalPaid = @TotalPaid,
                                RemainingBalance = @RemainingBal,
                                Status = @Status
                            WHERE LoanId = @LoanId;";

                        using (var cmd = new SqlCommand(updateLoanSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@TotalPaid", newTotalPaid);
                            cmd.Parameters.AddWithValue("@RemainingBal", newRemainingBalance);
                            cmd.Parameters.AddWithValue("@Status", newLoanStatus);
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            cmd.ExecuteNonQuery();
                        }

                        // 5. Insert LoanPayments Record
                        string insertPaymentSql = @"
                            INSERT INTO dbo.LoanPayments
                            (LoanId, OfficialReceiptNo, PaymentDate, TotalAmountPaid, PrincipalPaid, InterestPaid, PenaltyPaid, PaymentMode, ReceivedBy)
                            VALUES
                            (@LoanId, @ORNo, GETDATE(), @TotalPaid, @PrincipalPaid, @InterestPaid, @PenaltyPaid, @PaymentMode, @ReceivedBy);";

                        using (var cmd = new SqlCommand(insertPaymentSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            cmd.Parameters.AddWithValue("@ORNo", officialReceiptNo);
                            cmd.Parameters.AddWithValue("@TotalPaid", paymentAmount);
                            cmd.Parameters.AddWithValue("@PrincipalPaid", totalPrincipalPaid);
                            cmd.Parameters.AddWithValue("@InterestPaid", totalInterestPaid);
                            cmd.Parameters.AddWithValue("@PenaltyPaid", penaltyAmount);
                            cmd.Parameters.AddWithValue("@PaymentMode", paymentMode);
                            cmd.Parameters.AddWithValue("@ReceivedBy", tellerUserId);
                            cmd.ExecuteNonQuery();
                        }

                        // 5b. Mark unpaid LoanPenalties as Paid when penalty is collected
                        if (penaltyAmount > 0m)
                        {
                            using var penCmd = new SqlCommand(@"
                                IF OBJECT_ID('dbo.LoanPenalties', 'U') IS NOT NULL
                                BEGIN
                                    UPDATE dbo.LoanPenalties
                                    SET Status = 'Paid', DatePaid = GETDATE()
                                    WHERE LoanId = @LoanId AND Status = 'Unpaid';
                                END", conn, tx);
                            penCmd.Parameters.AddWithValue("@LoanId", loanId);
                            penCmd.ExecuteNonQuery();
                        }

                        // 6. Audit Trail
                        AuditLogger.Log(
                            "LOAN_COLLECTION_PAYMENT",
                            "Collections",
                            $"Collected ₱{paymentAmount:N2} on Loan {loanNumber}. Issued {officialReceiptNo}. New Bal: ₱{newRemainingBalance:N2}."
                        );

                        tx.Commit();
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
                ConnectionMonitor.SetOffline("Connection lost — loan payment saved locally for sync.");
                return ProcessPaymentOffline(loanId, paymentAmount, penaltyAmount, paymentMode, tellerUserId);
            }
        }

        // ==========================================
        // 4. Summary Stats for KPI Cards
        // ==========================================
        public (decimal TodayCollections, decimal MonthCollections, int TotalReceipts) GetSummaryStats()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetSummaryStatsFromLocalDb();

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT
                            ISNULL(SUM(CASE WHEN CAST(PaymentDate AS DATE) = CAST(GETDATE() AS DATE) THEN TotalAmountPaid ELSE 0 END), 0) AS TodayCollections,
                            ISNULL(SUM(CASE WHEN MONTH(PaymentDate) = MONTH(GETDATE()) AND YEAR(PaymentDate) = YEAR(GETDATE()) THEN TotalAmountPaid ELSE 0 END), 0) AS MonthCollections,
                            COUNT(*) AS TotalReceipts
                        FROM dbo.LoanPayments;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (
                                reader.GetDecimal(0),
                                reader.GetDecimal(1),
                                reader.GetInt32(2)
                            );
                        }
                    }
                }

                return (0m, 0m, 0);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached collection summary.");
                return GetSummaryStatsFromLocalDb();
            }
        }

        // ==========================================
        // OFFLINE SQLITE READ / WRITE HELPERS
        // ==========================================
        private List<Loan> GetLoansForCollectionFromLocalDb(string search)
        {
            LocalDb.Initialize();
            var list = new List<Loan>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT LoanId, MemberId, LoanNumber, LoanType, PrincipalAmount,
                       InterestRate, TermMonths, MonthlyAmortization, TotalPayable,
                       TotalPaid, RemainingBalance, Status, ApplicationDate,
                       MemberNo, FullName
                FROM LocalLoans
                WHERE Status = 'Released'
                  AND (@search = '' OR LoanNumber LIKE @like OR MemberNo LIKE @like OR FullName LIKE @like)
                ORDER BY LoanId DESC;";
            cmd.Parameters.AddWithValue("@search", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Loan
                {
                    LoanId = r.GetInt32(0),
                    MemberId = r.GetInt32(1),
                    LoanNumber = r.GetString(2),
                    LoanType = r.GetString(3),
                    PrincipalAmount = Convert.ToDecimal(r.GetDouble(4)),
                    InterestRate = Convert.ToDecimal(r.GetDouble(5)),
                    TermMonths = r.GetInt32(6),
                    MonthlyAmortization = Convert.ToDecimal(r.GetDouble(7)),
                    TotalPayable = Convert.ToDecimal(r.GetDouble(8)),
                    TotalPaid = Convert.ToDecimal(r.GetDouble(9)),
                    RemainingBalance = Convert.ToDecimal(r.GetDouble(10)),
                    Status = r.GetString(11),
                    ApplicationDate = DateTime.TryParse(r.GetString(12), out var dt) ? dt : DateTime.Now,
                    MemberNo = r.IsDBNull(13) ? "" : r.GetString(13),
                    FullName = r.IsDBNull(14) ? "" : r.GetString(14)
                });
            }
            return list;
        }

        private List<LoanPayment> GetPaymentHistoryFromLocalDb(int? loanId, string search)
        {
            LocalDb.Initialize();
            var list = new List<LoanPayment>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT PaymentId, LoanId, OfficialReceiptNo, PaymentDate,
                       TotalAmountPaid, PrincipalPaid, InterestPaid, PenaltyPaid,
                       PaymentMode, ReceivedBy, LoanNumber, MemberNo, MemberFullName, TellerName
                FROM LocalLoanPayments
                WHERE (@loanId IS NULL OR LoanId = @loanId)
                  AND (@search = '' OR OfficialReceiptNo LIKE @like OR LoanNumber LIKE @like OR MemberFullName LIKE @like)
                ORDER BY PaymentId DESC;";
            cmd.Parameters.AddWithValue("@loanId", (object?)loanId ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@search", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LoanPayment
                {
                    PaymentId = r.GetInt32(0),
                    LoanId = r.GetInt32(1),
                    OfficialReceiptNo = r.GetString(2),
                    PaymentDate = DateTime.TryParse(r.GetString(3), out var dt) ? dt : DateTime.Now,
                    TotalAmountPaid = Convert.ToDecimal(r.GetDouble(4)),
                    PrincipalPaid = Convert.ToDecimal(r.GetDouble(5)),
                    InterestPaid = Convert.ToDecimal(r.GetDouble(6)),
                    PenaltyPaid = Convert.ToDecimal(r.GetDouble(7)),
                    PaymentMode = r.GetString(8),
                    ReceivedBy = r.GetInt32(9),
                    LoanNumber = r.IsDBNull(10) ? "" : r.GetString(10),
                    MemberNo = r.IsDBNull(11) ? "" : r.GetString(11),
                    MemberFullName = r.IsDBNull(12) ? "" : r.GetString(12),
                    TellerName = r.IsDBNull(13) ? "Teller" : r.GetString(13)
                });
            }
            return list;
        }

        private string ProcessPaymentOffline(int loanId, decimal paymentAmount, decimal penaltyAmount, string paymentMode, int tellerUserId)
        {
            LocalDb.Initialize();
            string draftOrNo = SyncQueueService.GenerateDraftNo("OR");
            string nowIso = DateTime.Now.ToString("o");
            string tellerName = Session.CurrentUser?.FullName ?? "Teller";
            int localPayId;

            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                string loanNumber = "", memberNo = "", fullName = "", status = "";
                decimal remBalance = 0m, totalPaid = 0m;

                using (var lCmd = conn.CreateCommand())
                {
                    lCmd.Transaction = tx;
                    lCmd.CommandText = @"
                        SELECT LoanNumber, MemberNo, FullName, RemainingBalance, TotalPaid, Status
                        FROM LocalLoans WHERE LoanId = @id;";
                    lCmd.Parameters.AddWithValue("@id", loanId);
                    using var r = lCmd.ExecuteReader();
                    if (!r.Read()) throw new InvalidOperationException("Loan record not found in local cache.");
                    loanNumber = r.GetString(0);
                    memberNo = r.IsDBNull(1) ? "" : r.GetString(1);
                    fullName = r.IsDBNull(2) ? "" : r.GetString(2);
                    remBalance = Convert.ToDecimal(r.GetDouble(3));
                    totalPaid = Convert.ToDecimal(r.GetDouble(4));
                    status = r.GetString(5);
                }

                if (status != "Released")
                    throw new InvalidOperationException("Payments can only be collected on Released loans.");

                var schedules = new List<(int SchedId, decimal Due, decimal Paid, decimal Pdue, decimal Idue)>();
                using (var sCmd = conn.CreateCommand())
                {
                    sCmd.Transaction = tx;
                    sCmd.CommandText = @"
                        SELECT ScheduleId, TotalDue, AmountPaid, PrincipalDue, InterestDue
                        FROM LocalLoanSchedules
                        WHERE LoanId = @id AND Status <> 'Paid'
                        ORDER BY InstallmentNo ASC;";
                    sCmd.Parameters.AddWithValue("@id", loanId);
                    using var r = sCmd.ExecuteReader();
                    while (r.Read())
                    {
                        schedules.Add((
                            r.GetInt32(0),
                            Convert.ToDecimal(r.GetDouble(1)),
                            Convert.ToDecimal(r.GetDouble(2)),
                            Convert.ToDecimal(r.GetDouble(3)),
                            Convert.ToDecimal(r.GetDouble(4))
                        ));
                    }
                }

                decimal remainingToAllocate = paymentAmount - penaltyAmount;
                decimal totalPrincipalPaid = 0m, totalInterestPaid = 0m;

                foreach (var s in schedules)
                {
                    if (remainingToAllocate <= 0) break;
                    decimal unpaid = s.Due - s.Paid;
                    decimal apply = Math.Min(remainingToAllocate, unpaid);

                    decimal interestRatio = s.Due > 0 ? (s.Idue / s.Due) : 0m;
                    decimal interestPortion = Math.Round(apply * interestRatio, 2);
                    decimal principalPortion = apply - interestPortion;

                    totalInterestPaid += interestPortion;
                    totalPrincipalPaid += principalPortion;

                    decimal newAmountPaid = s.Paid + apply;
                    string newStatus = newAmountPaid >= s.Due ? "Paid" : "Partially Paid";

                    using var uSched = conn.CreateCommand();
                    uSched.Transaction = tx;
                    uSched.CommandText = @"
                        UPDATE LocalLoanSchedules
                        SET AmountPaid = @amt, Status = @st, PaidDate = @pd
                        WHERE ScheduleId = @sid;";
                    uSched.Parameters.AddWithValue("@amt", (double)newAmountPaid);
                    uSched.Parameters.AddWithValue("@st", newStatus);
                    uSched.Parameters.AddWithValue("@pd", newStatus == "Paid" ? (object)nowIso : DBNull.Value);
                    uSched.Parameters.AddWithValue("@sid", s.SchedId);
                    uSched.ExecuteNonQuery();

                    remainingToAllocate -= apply;
                }

                decimal newTotalPaid = totalPaid + (paymentAmount - penaltyAmount);
                decimal newRemainingBalance = Math.Max(0m, remBalance - (paymentAmount - penaltyAmount));
                string newLoanStatus = newRemainingBalance <= 0m ? "Fully Paid" : "Released";

                using (var uLoan = conn.CreateCommand())
                {
                    uLoan.Transaction = tx;
                    uLoan.CommandText = @"
                        UPDATE LocalLoans
                        SET TotalPaid = @tp, RemainingBalance = @rb, Status = @st, SyncStatus = 'PendingSync'
                        WHERE LoanId = @id;";
                    uLoan.Parameters.AddWithValue("@tp", (double)newTotalPaid);
                    uLoan.Parameters.AddWithValue("@rb", (double)newRemainingBalance);
                    uLoan.Parameters.AddWithValue("@st", newLoanStatus);
                    uLoan.Parameters.AddWithValue("@id", loanId);
                    uLoan.ExecuteNonQuery();
                }

                localPayId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalLoanPayments", "PaymentId");
                using (var iPay = conn.CreateCommand())
                {
                    iPay.Transaction = tx;
                    iPay.CommandText = @"
                        INSERT INTO LocalLoanPayments
                        (PaymentId, LoanId, OfficialReceiptNo, PaymentDate, TotalAmountPaid, PrincipalPaid, InterestPaid, PenaltyPaid, PaymentMode, ReceivedBy, LoanNumber, MemberNo, MemberFullName, TellerName, SyncStatus)
                        VALUES (@pid, @lid, @orNo, @pdate, @tot, @pp, @ip, @pen, @mode, @uid, @lno, @mno, @fname, @tname, 'PendingSync');";
                    iPay.Parameters.AddWithValue("@pid", localPayId);
                    iPay.Parameters.AddWithValue("@lid", loanId);
                    iPay.Parameters.AddWithValue("@orNo", draftOrNo);
                    iPay.Parameters.AddWithValue("@pdate", nowIso);
                    iPay.Parameters.AddWithValue("@tot", (double)paymentAmount);
                    iPay.Parameters.AddWithValue("@pp", (double)totalPrincipalPaid);
                    iPay.Parameters.AddWithValue("@ip", (double)totalInterestPaid);
                    iPay.Parameters.AddWithValue("@pen", (double)penaltyAmount);
                    iPay.Parameters.AddWithValue("@mode", paymentMode);
                    iPay.Parameters.AddWithValue("@uid", tellerUserId);
                    iPay.Parameters.AddWithValue("@lno", loanNumber);
                    iPay.Parameters.AddWithValue("@mno", memberNo);
                    iPay.Parameters.AddWithValue("@fname", fullName);
                    iPay.Parameters.AddWithValue("@tname", tellerName);
                    iPay.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("LoanPayment", localPayId.ToString(), "Create", new
            {
                LocalPaymentId = localPayId,
                LoanId = loanId,
                PaymentAmount = paymentAmount,
                PenaltyAmount = penaltyAmount,
                PaymentMode = paymentMode,
                TellerUserId = tellerUserId,
                DraftOfficialReceiptNo = draftOrNo,
                PaymentDate = nowIso
            });

            return draftOrNo;
        }

        private (decimal TodayCollections, decimal MonthCollections, int TotalReceipts) GetSummaryStatsFromLocalDb()
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string todayPrefix = DateTime.Today.ToString("yyyy-MM-dd");
            string monthPrefix = DateTime.Today.ToString("yyyy-MM");
            cmd.CommandText = @"
                SELECT
                    COALESCE(SUM(CASE WHEN substr(PaymentDate, 1, 10) = @today THEN TotalAmountPaid ELSE 0 END), 0),
                    COALESCE(SUM(CASE WHEN substr(PaymentDate, 1, 7) = @month THEN TotalAmountPaid ELSE 0 END), 0),
                    COUNT(*)
                FROM LocalLoanPayments;";
            cmd.Parameters.AddWithValue("@today", todayPrefix);
            cmd.Parameters.AddWithValue("@month", monthPrefix);
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return (
                    r.IsDBNull(0) ? 0m : Convert.ToDecimal(r.GetDouble(0)),
                    r.IsDBNull(1) ? 0m : Convert.ToDecimal(r.GetDouble(1)),
                    r.IsDBNull(2) ? 0 : r.GetInt32(2)
                );
            }
            return (0m, 0m, 0);
        }
    }
}