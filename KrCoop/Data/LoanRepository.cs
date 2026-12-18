using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Data
{
    public class LoanRepository
    {
        // ==========================================
        // 1. READ: Get All Loans (Search + Filter)
        // ==========================================
        public List<Loan> GetAll(string search = "", string statusFilter = "All")
        {
            if (!ConnectionMonitor.IsOnline)
                return GetAllFromLocalDb(search, statusFilter);

            try
            {
                var list = new List<Loan>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT L.LoanId, L.MemberId, L.LoanNumber, L.LoanType, L.PrincipalAmount,
                               L.InterestRate, L.TermMonths, L.MonthlyAmortization, L.TotalPayable,
                               L.TotalPaid, L.RemainingBalance, L.Status, L.ApplicationDate,
                               L.ApprovedDate, L.ApprovedBy, L.ReleaseDate, L.RejectionReason,
                               M.MemberNo,
                               M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName AS FullName,
                               ISNULL(U.FullName, '') AS ApprovedByName
                        FROM dbo.Loans L
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        LEFT JOIN dbo.Users U ON L.ApprovedBy = U.UserId
                        WHERE (@StatusFilter = 'All' OR L.Status = @StatusFilter)
                          AND (@Search = ''
                               OR M.FirstName LIKE @LikeSearch
                               OR M.LastName LIKE @LikeSearch
                               OR M.MemberNo LIKE @LikeSearch
                               OR L.LoanNumber LIKE @LikeSearch
                               OR L.LoanType LIKE @LikeSearch)
                        ORDER BY L.LoanId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@StatusFilter", statusFilter);
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(MapLoan(reader));
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached loans.");
                return GetAllFromLocalDb(search, statusFilter);
            }
        }

        // ==========================================
        // 2. READ: Get Single Loan
        // ==========================================
        public Loan? GetById(int loanId)
        {
            if (!ConnectionMonitor.IsOnline)
                return GetByIdFromLocalDb(loanId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT L.LoanId, L.MemberId, L.LoanNumber, L.LoanType, L.PrincipalAmount,
                               L.InterestRate, L.TermMonths, L.MonthlyAmortization, L.TotalPayable,
                               L.TotalPaid, L.RemainingBalance, L.Status, L.ApplicationDate,
                               L.ApprovedDate, L.ApprovedBy, L.ReleaseDate, L.RejectionReason,
                               M.MemberNo,
                               M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName AS FullName,
                               ISNULL(U.FullName, '') AS ApprovedByName
                        FROM dbo.Loans L
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        LEFT JOIN dbo.Users U ON L.ApprovedBy = U.UserId
                        WHERE L.LoanId = @LoanId;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@LoanId", loanId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            if (reader.Read()) return MapLoan(reader);
                        }
                    }
                }

                return null;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached loan.");
                return GetByIdFromLocalDb(loanId);
            }
        }

        // ==========================================
        // 3. READ: Get Amortization Schedule
        // ==========================================
        public List<LoanSchedule> GetSchedule(int loanId)
        {
            if (!ConnectionMonitor.IsOnline || loanId < 0)
                return GetScheduleFromLocalDb(loanId);

            try
            {
                var list = new List<LoanSchedule>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT ScheduleId, LoanId, InstallmentNo, DueDate,
                               PrincipalDue, InterestDue, TotalDue,
                               AmountPaid, Status, PaidDate
                        FROM dbo.LoanSchedules
                        WHERE LoanId = @LoanId
                        ORDER BY InstallmentNo ASC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@LoanId", loanId);
                        using (var reader = cmd.ExecuteReader())
                        {
                            while (reader.Read())
                            {
                                list.Add(new LoanSchedule
                                {
                                    ScheduleId = reader.GetInt32(reader.GetOrdinal("ScheduleId")),
                                    LoanId = reader.GetInt32(reader.GetOrdinal("LoanId")),
                                    InstallmentNo = reader.GetInt32(reader.GetOrdinal("InstallmentNo")),
                                    DueDate = reader.GetDateTime(reader.GetOrdinal("DueDate")),
                                    PrincipalDue = reader.GetDecimal(reader.GetOrdinal("PrincipalDue")),
                                    InterestDue = reader.GetDecimal(reader.GetOrdinal("InterestDue")),
                                    TotalDue = reader.GetDecimal(reader.GetOrdinal("TotalDue")),
                                    AmountPaid = reader.GetDecimal(reader.GetOrdinal("AmountPaid")),
                                    Status = reader.GetString(reader.GetOrdinal("Status")),
                                    PaidDate = reader.IsDBNull(reader.GetOrdinal("PaidDate")) ? null : reader.GetDateTime(reader.GetOrdinal("PaidDate"))
                                });
                            }
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached schedule.");
                return GetScheduleFromLocalDb(loanId);
            }
        }

        // ==========================================
        // 4. READ: Get Active Members for Dropdown
        // ==========================================
        public List<Member> GetActiveMembers()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetActiveMembersFromLocalDb();

            try
            {
                var list = new List<Member>();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT MemberId, MemberNo,
                               FirstName + ' ' + ISNULL(MiddleName + ' ', '') + LastName AS LastName,
                               '' AS FirstName, '' AS MiddleName, '' AS Suffix,
                               BirthDate, Gender, CivilStatus, ContactNo, 
                               ISNULL(Email,'') AS Email, Address,
                               ISNULL(Occupation,'') AS Occupation,
                               MonthlyIncome, MembershipStatus, DateJoined, CreatedAt, CreatedBy
                        FROM dbo.Members
                        WHERE MembershipStatus = 'Active'
                        ORDER BY LastName ASC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new Member
                            {
                                MemberId = reader.GetInt32(reader.GetOrdinal("MemberId")),
                                MemberNo = reader.GetString(reader.GetOrdinal("MemberNo")),
                                LastName = reader.GetString(reader.GetOrdinal("LastName")),
                                FirstName = "",
                                MembershipStatus = reader.GetString(reader.GetOrdinal("MembershipStatus"))
                            });
                        }
                    }
                }

                return list;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached active members.");
                return GetActiveMembersFromLocalDb();
            }
        }

        // ==========================================
        // 5. CREATE: Submit Loan Application
        // ==========================================
        public int ApplyLoan(Loan loan, int createdByUserId)
        {
            if (!ConnectionMonitor.IsOnline || loan.MemberId < 0)
                return ApplyLoanOffline(loan, createdByUserId);

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        string loanNo = GenerateLoanNumber(conn, tx);

                        decimal monthlyRate = loan.InterestRate / 100m;
                        decimal totalInterest = loan.PrincipalAmount * monthlyRate * loan.TermMonths;
                        decimal totalPayable = loan.PrincipalAmount + totalInterest;
                        decimal monthlyAmort = Math.Round(totalPayable / loan.TermMonths, 2);

                        string sql = @"
                            INSERT INTO dbo.Loans
                            (MemberId, LoanNumber, LoanType, PrincipalAmount, InterestRate,
                             TermMonths, MonthlyAmortization, TotalPayable, TotalPaid,
                             RemainingBalance, Status, ApplicationDate)
                            VALUES
                            (@MemberId, @LoanNumber, @LoanType, @Principal, @Rate,
                             @Term, @Monthly, @TotalPayable, 0,
                             @TotalPayable, 'Pending', GETDATE());

                            SELECT SCOPE_IDENTITY();";

                        int newLoanId = 0;
                        using (var cmd = new SqlCommand(sql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@MemberId", loan.MemberId);
                            cmd.Parameters.AddWithValue("@LoanNumber", loanNo);
                            cmd.Parameters.AddWithValue("@LoanType", loan.LoanType);
                            cmd.Parameters.AddWithValue("@Principal", loan.PrincipalAmount);
                            cmd.Parameters.AddWithValue("@Rate", loan.InterestRate);
                            cmd.Parameters.AddWithValue("@Term", loan.TermMonths);
                            cmd.Parameters.AddWithValue("@Monthly", monthlyAmort);
                            cmd.Parameters.AddWithValue("@TotalPayable", totalPayable);
                            newLoanId = Convert.ToInt32(cmd.ExecuteScalar());
                        }

                        tx.Commit();

                        AuditLogger.Log(
                            "LOAN_APPLICATION",
                            "Loans",
                            $"New loan application {loanNo} submitted for MemberId {loan.MemberId}. Principal: ₱{loan.PrincipalAmount:N2}, Term: {loan.TermMonths} months."
                        );

                        return newLoanId;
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
                ConnectionMonitor.SetOffline("Connection lost — loan application saved locally for sync.");
                return ApplyLoanOffline(loan, createdByUserId);
            }
        }

        // ==========================================
        // 6. UPDATE: Approve Loan
        // ==========================================
        public void ApproveLoan(int loanId, int approvedByUserId)
        {
            if (!ConnectionMonitor.IsOnline || loanId < 0)
            {
                ApproveLoanOffline(loanId, approvedByUserId);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        UPDATE dbo.Loans
                        SET Status = 'Approved', ApprovedDate = GETDATE(), ApprovedBy = @UserId
                        WHERE LoanId = @LoanId AND Status = 'Pending';";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@UserId", approvedByUserId);
                        cmd.Parameters.AddWithValue("@LoanId", loanId);
                        int rows = cmd.ExecuteNonQuery();
                        if (rows == 0) throw new InvalidOperationException("Loan is no longer in Pending status. Cannot approve.");
                    }
                }

                AuditLogger.Log("LOAN_APPROVED", "Loans", $"Loan ID #{loanId} approved by User #{approvedByUserId}.");
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — loan approval queued locally for sync.");
                ApproveLoanOffline(loanId, approvedByUserId);
            }
        }

        // ==========================================
        // 7. UPDATE: Reject Loan
        // ==========================================
        public void RejectLoan(int loanId, string reason, int rejectedByUserId)
        {
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A rejection reason is required.");

            if (!ConnectionMonitor.IsOnline || loanId < 0)
            {
                RejectLoanOffline(loanId, reason, rejectedByUserId);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        UPDATE dbo.Loans
                        SET Status = 'Rejected', RejectionReason = @Reason, ApprovedBy = @UserId, ApprovedDate = GETDATE()
                        WHERE LoanId = @LoanId AND Status = 'Pending';";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Reason", reason.Trim());
                        cmd.Parameters.AddWithValue("@UserId", rejectedByUserId);
                        cmd.Parameters.AddWithValue("@LoanId", loanId);
                        int rows = cmd.ExecuteNonQuery();
                        if (rows == 0) throw new InvalidOperationException("Loan is no longer in Pending status. Cannot reject.");
                    }
                }

                AuditLogger.Log("LOAN_REJECTED", "Loans", $"Loan ID #{loanId} rejected. Reason: {reason}.");
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — loan rejection queued locally for sync.");
                RejectLoanOffline(loanId, reason, rejectedByUserId);
            }
        }

        // ==========================================
        // 8. UPDATE: Release Loan + Generate Schedule
        // ==========================================
        public void ReleaseLoan(int loanId, int releasedByUserId)
        {
            if (!ConnectionMonitor.IsOnline || loanId < 0)
            {
                ReleaseLoanOffline(loanId, releasedByUserId);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                using (var tx = conn.BeginTransaction())
                {
                    try
                    {
                        string fetchSql = @"
                            SELECT LoanNumber, PrincipalAmount, InterestRate, TermMonths, TotalPayable, Status
                            FROM dbo.Loans WITH (UPDLOCK, ROWLOCK) WHERE LoanId = @LoanId;";

                        string loanNo = "";
                        decimal principal = 0, rate = 0, totalPayable = 0;
                        int term = 0;

                        using (var cmd = new SqlCommand(fetchSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            using (var reader = cmd.ExecuteReader())
                            {
                                if (!reader.Read()) throw new InvalidOperationException("Loan not found.");
                                string status = reader.GetString(5);
                                if (status != "Approved") throw new InvalidOperationException($"Cannot release loan. Current status: {status}. Must be Approved first.");
                                loanNo = reader.GetString(0);
                                principal = reader.GetDecimal(1);
                                rate = reader.GetDecimal(2);
                                term = reader.GetInt32(3);
                                totalPayable = reader.GetDecimal(4);
                            }
                        }

                        DateTime releaseDate = DateTime.Today;

                        string updateSql = @"
                            UPDATE dbo.Loans
                            SET Status = 'Released', ReleaseDate = @ReleaseDate
                            WHERE LoanId = @LoanId;";

                        using (var cmd = new SqlCommand(updateSql, conn, tx))
                        {
                            cmd.Parameters.AddWithValue("@ReleaseDate", releaseDate);
                            cmd.Parameters.AddWithValue("@LoanId", loanId);
                            cmd.ExecuteNonQuery();
                        }

                        decimal monthlyRate = rate / 100m;
                        decimal interestPerMo = Math.Round(principal * monthlyRate, 2);
                        decimal principalPerMo = Math.Round(principal / term, 2);

                        string schedSql = @"
                            INSERT INTO dbo.LoanSchedules
                            (LoanId, InstallmentNo, DueDate, PrincipalDue, InterestDue, TotalDue, AmountPaid, Status)
                            VALUES (@LoanId, @No, @DueDate, @PrincipalDue, @InterestDue, @TotalDue, 0, 'Unpaid');";

                        for (int i = 1; i <= term; i++)
                        {
                            decimal pDue = i < term ? principalPerMo : principal - (principalPerMo * (term - 1));
                            decimal iDue = i < term ? interestPerMo : totalPayable - principal - (interestPerMo * (term - 1));
                            decimal tDue = pDue + iDue;

                            using (var cmd = new SqlCommand(schedSql, conn, tx))
                            {
                                cmd.Parameters.AddWithValue("@LoanId", loanId);
                                cmd.Parameters.AddWithValue("@No", i);
                                cmd.Parameters.AddWithValue("@DueDate", releaseDate.AddMonths(i));
                                cmd.Parameters.AddWithValue("@PrincipalDue", pDue);
                                cmd.Parameters.AddWithValue("@InterestDue", iDue);
                                cmd.Parameters.AddWithValue("@TotalDue", tDue);
                                cmd.ExecuteNonQuery();
                            }
                        }

                        tx.Commit();

                        AuditLogger.Log(
                            "LOAN_RELEASED",
                            "Loans",
                            $"Loan {loanNo} (ID #{loanId}) released. ₱{principal:N2} over {term} months at {rate}%/mo. Schedule generated."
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
                ConnectionMonitor.SetOffline("Connection lost — loan release queued locally for sync.");
                ReleaseLoanOffline(loanId, releasedByUserId);
            }
        }

        // ==========================================
        // 9. DELETE: Cancel Pending Application
        // ==========================================
        public void CancelApplication(int loanId)
        {
            if (!ConnectionMonitor.IsOnline || loanId < 0)
            {
                CancelApplicationOffline(loanId);
                return;
            }

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        UPDATE dbo.Loans
                        SET Status = 'Cancelled'
                        WHERE LoanId = @LoanId AND Status = 'Pending';";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@LoanId", loanId);
                        int rows = cmd.ExecuteNonQuery();
                        if (rows == 0) throw new InvalidOperationException("Only Pending loan applications can be cancelled.");
                    }
                }

                AuditLogger.Log("LOAN_CANCELLED", "Loans", $"Loan ID #{loanId} application was cancelled.");
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Connection lost — loan cancellation queued locally for sync.");
                CancelApplicationOffline(loanId);
            }
        }

        // ==========================================
        // 10. Summary Stats for KPI Cards
        // ==========================================
        public (int TotalApplications, int ActiveLoans, decimal TotalReleased, decimal TotalCollected) GetSummaryStats()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetSummaryStatsFromLocalDb();

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT
                            COUNT(*) AS TotalApplications,
                            COUNT(CASE WHEN Status = 'Released' THEN 1 END) AS ActiveLoans,
                            ISNULL(SUM(CASE WHEN Status IN ('Released','Fully Paid') THEN PrincipalAmount ELSE 0 END), 0) AS TotalReleased,
                            ISNULL(SUM(TotalPaid), 0) AS TotalCollected
                        FROM dbo.Loans;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (
                                reader.GetInt32(0),
                                reader.GetInt32(1),
                                reader.GetDecimal(2),
                                reader.GetDecimal(3)
                            );
                        }
                    }
                }

                return (0, 0, 0m, 0m);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached loan summary.");
                return GetSummaryStatsFromLocalDb();
            }
        }

        // ==========================================
        // OFFLINE SQLITE READ / WRITE HELPERS
        // ==========================================
        private List<Loan> GetAllFromLocalDb(string search, string statusFilter)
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
                       ApprovedDate, ReleaseDate, MemberNo, FullName
                FROM LocalLoans
                WHERE (@status = 'All' OR Status = @status)
                  AND (@search = '' OR LoanNumber LIKE @like OR LoanType LIKE @like OR MemberNo LIKE @like OR FullName LIKE @like)
                ORDER BY LoanId DESC;";
            cmd.Parameters.AddWithValue("@status", statusFilter);
            cmd.Parameters.AddWithValue("@search", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(MapLocalLoan(r));
            }
            return list;
        }

        private Loan? GetByIdFromLocalDb(int loanId)
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT LoanId, MemberId, LoanNumber, LoanType, PrincipalAmount,
                       InterestRate, TermMonths, MonthlyAmortization, TotalPayable,
                       TotalPaid, RemainingBalance, Status, ApplicationDate,
                       ApprovedDate, ReleaseDate, MemberNo, FullName
                FROM LocalLoans
                WHERE LoanId = @id;";
            cmd.Parameters.AddWithValue("@id", loanId);
            using var r = cmd.ExecuteReader();
            return r.Read() ? MapLocalLoan(r) : null;
        }

        private List<LoanSchedule> GetScheduleFromLocalDb(int loanId)
        {
            LocalDb.Initialize();
            var list = new List<LoanSchedule>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT ScheduleId, LoanId, InstallmentNo, DueDate,
                       PrincipalDue, InterestDue, TotalDue,
                       AmountPaid, Status, PaidDate
                FROM LocalLoanSchedules
                WHERE LoanId = @id
                ORDER BY InstallmentNo ASC;";
            cmd.Parameters.AddWithValue("@id", loanId);
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LoanSchedule
                {
                    ScheduleId = r.GetInt32(0),
                    LoanId = r.GetInt32(1),
                    InstallmentNo = r.GetInt32(2),
                    DueDate = DateTime.TryParse(r.GetString(3), out var dd) ? dd : DateTime.Today,
                    PrincipalDue = Convert.ToDecimal(r.GetDouble(4)),
                    InterestDue = Convert.ToDecimal(r.GetDouble(5)),
                    TotalDue = Convert.ToDecimal(r.GetDouble(6)),
                    AmountPaid = Convert.ToDecimal(r.GetDouble(7)),
                    Status = r.GetString(8),
                    PaidDate = r.IsDBNull(9) || string.IsNullOrWhiteSpace(r.GetString(9))
                        ? null
                        : (DateTime.TryParse(r.GetString(9), out var pd) ? pd : null)
                });
            }
            return list;
        }

        private List<Member> GetActiveMembersFromLocalDb()
        {
            LocalDb.Initialize();
            var list = new List<Member>();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT MemberId, MemberNo,
                       FirstName || CASE WHEN MiddleName IS NOT NULL AND MiddleName <> '' THEN ' ' || MiddleName ELSE '' END || ' ' || LastName AS FullName,
                       MembershipStatus
                FROM LocalMembers
                WHERE MembershipStatus = 'Active'
                ORDER BY LastName ASC;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Member
                {
                    MemberId = r.GetInt32(0),
                    MemberNo = r.GetString(1),
                    LastName = r.GetString(2),
                    FirstName = "",
                    MembershipStatus = r.GetString(3)
                });
            }
            return list;
        }

        private (int TotalApplications, int ActiveLoans, decimal TotalReleased, decimal TotalCollected) GetSummaryStatsFromLocalDb()
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT
                    COUNT(*),
                    SUM(CASE WHEN Status = 'Released' THEN 1 ELSE 0 END),
                    COALESCE(SUM(CASE WHEN Status IN ('Released', 'Fully Paid') THEN PrincipalAmount ELSE 0 END), 0),
                    COALESCE(SUM(TotalPaid), 0)
                FROM LocalLoans;";
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return (
                    r.IsDBNull(0) ? 0 : r.GetInt32(0),
                    r.IsDBNull(1) ? 0 : r.GetInt32(1),
                    r.IsDBNull(2) ? 0m : Convert.ToDecimal(r.GetDouble(2)),
                    r.IsDBNull(3) ? 0m : Convert.ToDecimal(r.GetDouble(3))
                );
            }
            return (0, 0, 0m, 0m);
        }

        private int ApplyLoanOffline(Loan loan, int createdByUserId)
        {
            LocalDb.Initialize();
            decimal monthlyRate = loan.InterestRate / 100m;
            decimal totalInterest = loan.PrincipalAmount * monthlyRate * loan.TermMonths;
            decimal totalPayable = loan.PrincipalAmount + totalInterest;
            decimal monthlyAmort = Math.Round(totalPayable / loan.TermMonths, 2);

            string draftLoanNo = SyncQueueService.GenerateDraftNo("LN");
            string localUuid = Guid.NewGuid().ToString();
            string nowIso = DateTime.Now.ToString("o");
            int localLoanId;

            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                localLoanId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalLoans", "LoanId");

                string memberNo = $"MEM-{loan.MemberId}";
                string fullName = "Member";
                using (var mCmd = conn.CreateCommand())
                {
                    mCmd.Transaction = tx;
                    mCmd.CommandText = @"
                        SELECT MemberNo, FirstName || CASE WHEN MiddleName IS NOT NULL AND MiddleName <> '' THEN ' ' || MiddleName ELSE '' END || ' ' || LastName
                        FROM LocalMembers WHERE MemberId = @mid;";
                    mCmd.Parameters.AddWithValue("@mid", loan.MemberId);
                    using var mr = mCmd.ExecuteReader();
                    if (mr.Read())
                    {
                        memberNo = mr.GetString(0);
                        fullName = mr.GetString(1);
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.Transaction = tx;
                    cmd.CommandText = @"
                        INSERT INTO LocalLoans
                        (LoanId, LocalUuid, MemberId, LoanNumber, MemberNo, FullName, LoanType,
                         PrincipalAmount, InterestRate, TermMonths, MonthlyAmortization,
                         TotalPayable, TotalPaid, RemainingBalance, Status, ApplicationDate,
                         SyncStatus, Version)
                        VALUES
                        (@id, @uuid, @mid, @lno, @mno, @fname, @ltype,
                         @prin, @rate, @term, @monthly,
                         @tot, 0, @tot, 'Pending', @appDate,
                         'PendingSync', 1);";
                    cmd.Parameters.AddWithValue("@id", localLoanId);
                    cmd.Parameters.AddWithValue("@uuid", localUuid);
                    cmd.Parameters.AddWithValue("@mid", loan.MemberId);
                    cmd.Parameters.AddWithValue("@lno", draftLoanNo);
                    cmd.Parameters.AddWithValue("@mno", memberNo);
                    cmd.Parameters.AddWithValue("@fname", fullName);
                    cmd.Parameters.AddWithValue("@ltype", loan.LoanType);
                    cmd.Parameters.AddWithValue("@prin", (double)loan.PrincipalAmount);
                    cmd.Parameters.AddWithValue("@rate", (double)loan.InterestRate);
                    cmd.Parameters.AddWithValue("@term", loan.TermMonths);
                    cmd.Parameters.AddWithValue("@monthly", (double)monthlyAmort);
                    cmd.Parameters.AddWithValue("@tot", (double)totalPayable);
                    cmd.Parameters.AddWithValue("@appDate", nowIso);
                    cmd.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("Loan", localLoanId.ToString(), "Create", new
            {
                LocalLoanId = localLoanId,
                LocalUuid = localUuid,
                loan.MemberId,
                DraftLoanNumber = draftLoanNo,
                loan.LoanType,
                loan.PrincipalAmount,
                loan.InterestRate,
                loan.TermMonths,
                CreatedBy = createdByUserId
            });

            return localLoanId;
        }

        private void ApproveLoanOffline(int loanId, int approvedByUserId)
        {
            LocalDb.Initialize();
            string nowIso = DateTime.Now.ToString("o");
            using (var conn = LocalDb.GetOpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    UPDATE LocalLoans
                    SET Status = 'Approved', ApprovedDate = @dt, SyncStatus = 'PendingSync'
                    WHERE LoanId = @id AND Status = 'Pending';";
                cmd.Parameters.AddWithValue("@dt", nowIso);
                cmd.Parameters.AddWithValue("@id", loanId);
                if (cmd.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Loan is no longer in Pending status. Cannot approve.");
            }

            SyncQueueService.Enqueue("Loan", loanId.ToString(), "Approve", new
            {
                LoanId = loanId,
                ApprovedBy = approvedByUserId,
                ApprovedDate = nowIso
            });
        }

        private void RejectLoanOffline(int loanId, string reason, int rejectedByUserId)
        {
            LocalDb.Initialize();
            string nowIso = DateTime.Now.ToString("o");
            using (var conn = LocalDb.GetOpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    UPDATE LocalLoans
                    SET Status = 'Rejected', ApprovedDate = @dt, SyncStatus = 'PendingSync'
                    WHERE LoanId = @id AND Status = 'Pending';";
                cmd.Parameters.AddWithValue("@dt", nowIso);
                cmd.Parameters.AddWithValue("@id", loanId);
                if (cmd.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Loan is no longer in Pending status. Cannot reject.");
            }

            SyncQueueService.Enqueue("Loan", loanId.ToString(), "Reject", new
            {
                LoanId = loanId,
                Reason = reason.Trim(),
                RejectedBy = rejectedByUserId,
                RejectedDate = nowIso
            });
        }

        private void ReleaseLoanOffline(int loanId, int releasedByUserId)
        {
            if (!AdminRepository.IsHighRiskOfflineAllowed())
                throw new InvalidOperationException("Offline loan release is disabled by administrator policy. Please reconnect to release loans.");

            LocalDb.Initialize();
            DateTime releaseDate = DateTime.Today;

            using (var conn = LocalDb.GetOpenConnection())
            using (var tx = conn.BeginTransaction())
            {
                decimal principal = 0, rate = 0, totalPayable = 0;
                int term = 0;
                string status = "";

                using (var fCmd = conn.CreateCommand())
                {
                    fCmd.Transaction = tx;
                    fCmd.CommandText = @"
                        SELECT PrincipalAmount, InterestRate, TermMonths, TotalPayable, Status
                        FROM LocalLoans WHERE LoanId = @id;";
                    fCmd.Parameters.AddWithValue("@id", loanId);
                    using var r = fCmd.ExecuteReader();
                    if (!r.Read()) throw new InvalidOperationException("Loan not found.");
                    principal = Convert.ToDecimal(r.GetDouble(0));
                    rate = Convert.ToDecimal(r.GetDouble(1));
                    term = r.GetInt32(2);
                    totalPayable = Convert.ToDecimal(r.GetDouble(3));
                    status = r.GetString(4);
                }

                if (status != "Approved")
                    throw new InvalidOperationException($"Cannot release loan. Current status: {status}. Must be Approved first.");

                using (var uCmd = conn.CreateCommand())
                {
                    uCmd.Transaction = tx;
                    uCmd.CommandText = @"
                        UPDATE LocalLoans
                        SET Status = 'Released', ReleaseDate = @rel, SyncStatus = 'PendingSync'
                        WHERE LoanId = @id;";
                    uCmd.Parameters.AddWithValue("@rel", releaseDate.ToString("o"));
                    uCmd.Parameters.AddWithValue("@id", loanId);
                    uCmd.ExecuteNonQuery();
                }

                int nextSchedId = SyncQueueService.NextLocalNegativeId(conn, tx, "LocalLoanSchedules", "ScheduleId");
                decimal monthlyRate = rate / 100m;
                decimal interestPerMo = Math.Round(principal * monthlyRate, 2);
                decimal principalPerMo = Math.Round(principal / term, 2);

                for (int i = 1; i <= term; i++)
                {
                    decimal pDue = i < term ? principalPerMo : principal - (principalPerMo * (term - 1));
                    decimal iDue = i < term ? interestPerMo : totalPayable - principal - (interestPerMo * (term - 1));
                    decimal tDue = pDue + iDue;

                    using var sCmd = conn.CreateCommand();
                    sCmd.Transaction = tx;
                    sCmd.CommandText = @"
                        INSERT INTO LocalLoanSchedules
                        (ScheduleId, LoanId, InstallmentNo, DueDate, PrincipalDue, InterestDue, TotalDue, AmountPaid, Status, PaidDate)
                        VALUES (@sid, @lid, @no, @dd, @pd, @idue, @td, 0, 'Unpaid', NULL);";
                    sCmd.Parameters.AddWithValue("@sid", nextSchedId--);
                    sCmd.Parameters.AddWithValue("@lid", loanId);
                    sCmd.Parameters.AddWithValue("@no", i);
                    sCmd.Parameters.AddWithValue("@dd", releaseDate.AddMonths(i).ToString("o"));
                    sCmd.Parameters.AddWithValue("@pd", (double)pDue);
                    sCmd.Parameters.AddWithValue("@idue", (double)iDue);
                    sCmd.Parameters.AddWithValue("@td", (double)tDue);
                    sCmd.ExecuteNonQuery();
                }

                tx.Commit();
            }

            SyncQueueService.Enqueue("Loan", loanId.ToString(), "Release", new
            {
                LoanId = loanId,
                ReleasedBy = releasedByUserId,
                ReleaseDate = releaseDate.ToString("yyyy-MM-dd")
            });
        }

        private void CancelApplicationOffline(int loanId)
        {
            LocalDb.Initialize();
            using (var conn = LocalDb.GetOpenConnection())
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = @"
                    UPDATE LocalLoans
                    SET Status = 'Cancelled', SyncStatus = 'PendingSync'
                    WHERE LoanId = @id AND Status = 'Pending';";
                cmd.Parameters.AddWithValue("@id", loanId);
                if (cmd.ExecuteNonQuery() == 0)
                    throw new InvalidOperationException("Only Pending loan applications can be cancelled.");
            }

            SyncQueueService.Enqueue("Loan", loanId.ToString(), "Cancel", new { LoanId = loanId });
        }

        private Loan MapLocalLoan(SqliteDataReader r)
        {
            return new Loan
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
                ApplicationDate = DateTime.TryParse(r.GetString(12), out var ad) ? ad : DateTime.Now,
                ApprovedDate = r.IsDBNull(13) || string.IsNullOrWhiteSpace(r.GetString(13))
                    ? null : (DateTime.TryParse(r.GetString(13), out var apd) ? apd : null),
                ApprovedBy = null,
                ReleaseDate = r.IsDBNull(14) || string.IsNullOrWhiteSpace(r.GetString(14))
                    ? null : (DateTime.TryParse(r.GetString(14), out var rd) ? rd : null),
                RejectionReason = null,
                MemberNo = r.IsDBNull(15) ? "" : r.GetString(15),
                FullName = r.IsDBNull(16) ? "" : r.GetString(16),
                ApprovedByName = ""
            };
        }

        // ==========================================
        // Private Helpers
        // ==========================================
        private string GenerateLoanNumber(SqlConnection conn, SqlTransaction tx)
        {
            int year = DateTime.Now.Year;
            string sql = @"
                SELECT ISNULL(MAX(CAST(SUBSTRING(LoanNumber, 9, 4) AS INT)), 0) + 1
                FROM dbo.Loans
                WHERE LoanNumber LIKE @Pattern;";

            using (var cmd = new SqlCommand(sql, conn, tx))
            {
                cmd.Parameters.AddWithValue("@Pattern", $"LN-{year}-%");
                int seq = Convert.ToInt32(cmd.ExecuteScalar());
                return $"LN-{year}-{seq:D4}";
            }
        }

        private Loan MapLoan(SqlDataReader reader)
        {
            return new Loan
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
                ApprovedDate = reader.IsDBNull(reader.GetOrdinal("ApprovedDate")) ? null : reader.GetDateTime(reader.GetOrdinal("ApprovedDate")),
                ApprovedBy = reader.IsDBNull(reader.GetOrdinal("ApprovedBy")) ? null : reader.GetInt32(reader.GetOrdinal("ApprovedBy")),
                ReleaseDate = reader.IsDBNull(reader.GetOrdinal("ReleaseDate")) ? null : reader.GetDateTime(reader.GetOrdinal("ReleaseDate")),
                RejectionReason = reader.IsDBNull(reader.GetOrdinal("RejectionReason")) ? null : reader.GetString(reader.GetOrdinal("RejectionReason")),
                MemberNo = reader.GetString(reader.GetOrdinal("MemberNo")),
                FullName = reader.GetString(reader.GetOrdinal("FullName")),
                ApprovedByName = reader.GetString(reader.GetOrdinal("ApprovedByName"))
            };
        }
    }
}