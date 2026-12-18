using System;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using KrCoop.Helpers;

namespace KrCoop.Data
{
    public class ReportsRepository
    {
        private static bool CanUseRemoteSql(string offlineReason)
        {
            if (!ConnectionMonitor.IsOnline)
                return false;

            if (!Db.IsRemoteHostReachable(2000))
            {
                ConnectionMonitor.SetOffline(offlineReason);
                return false;
            }

            return true;
        }

        // ==========================================================
        // 1. Executive Portfolio Metrics (Top Overview)
        // ==========================================================
        public (decimal TotalSavings, decimal TotalCapital, decimal TotalLoansReleased, decimal TotalCollected, int ActiveMembers) GetExecutiveSummary()
        {
            if (!CanUseRemoteSql("Database unreachable — showing cached executive summary."))
                return GetExecutiveSummaryFromLocalDb();

            try
            {
                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            ISNULL((SELECT SUM(Balance) FROM dbo.SavingsAccounts), 0) AS TotalSavings,
                            ISNULL((SELECT SUM(TotalContributed) FROM dbo.ContributionAccounts), 0) AS TotalCapital,
                            ISNULL((SELECT SUM(PrincipalAmount) FROM dbo.Loans WHERE Status IN ('Released', 'Fully Paid')), 0) AS TotalLoansReleased,
                            ISNULL((SELECT SUM(TotalAmountPaid) FROM dbo.LoanPayments), 0) AS TotalCollected,
                            (SELECT COUNT(*) FROM dbo.Members WHERE MembershipStatus = 'Active') AS ActiveMembers;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            return (
                                reader.GetDecimal(0),
                                reader.GetDecimal(1),
                                reader.GetDecimal(2),
                                reader.GetDecimal(3),
                                reader.GetInt32(4)
                            );
                        }
                    }
                }

                return (0m, 0m, 0m, 0m, 0);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached executive summary.");
                return GetExecutiveSummaryFromLocalDb();
            }
        }

        // ==========================================================
        // 2. Report 1: Statement of Account (Per Member Financial Snapshot)
        // ==========================================================
        public DataTable GetStatementOfAccountsReport(string search = "")
        {
            if (!CanUseRemoteSql("Database unreachable — showing cached statement of accounts."))
                return GetStatementOfAccountsFromLocalDb(search);

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            M.MemberNo AS [Member No],
                            M.FirstName + ' ' + ISNULL(M.MiddleName + ' ', '') + M.LastName AS [Member Name],
                            M.ContactNo AS [Contact No],
                            M.MembershipStatus AS [Status],
                            ISNULL(SA.Balance, 0) AS [Savings Balance (PHP)],
                            ISNULL(CA.TotalContributed, 0) AS [Share Capital (PHP)],
                            ISNULL(LN.TotalLoanBalance, 0) AS [Outstanding Loans (PHP)],
                            (ISNULL(SA.Balance, 0) + ISNULL(CA.TotalContributed, 0)) AS [Total Net Equity (PHP)]
                        FROM dbo.Members M
                        LEFT JOIN dbo.SavingsAccounts SA ON M.MemberId = SA.MemberId
                        LEFT JOIN dbo.ContributionAccounts CA ON M.MemberId = CA.MemberId
                        LEFT JOIN (
                            SELECT MemberId, SUM(RemainingBalance) AS TotalLoanBalance
                            FROM dbo.Loans
                            WHERE Status = 'Released'
                            GROUP BY MemberId
                        ) LN ON M.MemberId = LN.MemberId
                        WHERE (@Search = '' 
                               OR M.FirstName LIKE @LikeSearch 
                               OR M.LastName LIKE @LikeSearch 
                               OR M.MemberNo LIKE @LikeSearch)
                        ORDER BY M.MemberId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@Search", search.Trim());
                        cmd.Parameters.AddWithValue("@LikeSearch", "%" + search.Trim() + "%");

                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached statement of accounts.");
                return GetStatementOfAccountsFromLocalDb(search);
            }
        }

        // ==========================================================
        // 3. Report 2: Daily Cashier & Collection Summary (By Date Range)
        // ==========================================================
        public DataTable GetDailyCollectionsReport(DateTime fromDate, DateTime toDate)
        {
            if (!CanUseRemoteSql("Database unreachable — showing cached daily collections."))
                return GetDailyCollectionsFromLocalDb(fromDate, toDate);

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            LP.OfficialReceiptNo AS [Official Receipt],
                            CONVERT(VARCHAR(19), LP.PaymentDate, 120) AS [Date / Time],
                            L.LoanNumber AS [Loan No],
                            M.FirstName + ' ' + M.LastName AS [Member Name],
                            LP.PrincipalPaid AS [Principal (PHP)],
                            LP.InterestPaid AS [Interest (PHP)],
                            LP.PenaltyPaid AS [Penalty (PHP)],
                            LP.TotalAmountPaid AS [Total Paid (PHP)],
                            LP.PaymentMode AS [Mode],
                            U.FullName AS [Teller / Cashier]
                        FROM dbo.LoanPayments LP
                        INNER JOIN dbo.Loans L ON LP.LoanId = L.LoanId
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        INNER JOIN dbo.Users U ON LP.ReceivedBy = U.UserId
                        WHERE CAST(LP.PaymentDate AS DATE) BETWEEN @FromDate AND @ToDate
                        ORDER BY LP.PaymentId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@FromDate", fromDate.Date);
                        cmd.Parameters.AddWithValue("@ToDate", toDate.Date);

                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached daily collections.");
                return GetDailyCollectionsFromLocalDb(fromDate, toDate);
            }
        }

        // ==========================================================
        // 4. Report 3: Loan Portfolio & Repayment Status
        // ==========================================================
        public DataTable GetLoanPortfolioReport(string statusFilter = "All")
        {
            if (!CanUseRemoteSql("Database unreachable — showing cached loan portfolio."))
                return GetLoanPortfolioFromLocalDb(statusFilter);

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            L.LoanNumber AS [Loan No],
                            M.MemberNo AS [Member No],
                            M.FirstName + ' ' + M.LastName AS [Borrower],
                            L.LoanType AS [Loan Type],
                            L.PrincipalAmount AS [Principal (PHP)],
                            L.InterestRate AS [Rate (%/Mo)],
                            L.TermMonths AS [Term (Mo)],
                            L.MonthlyAmortization AS [Monthly Amort (PHP)],
                            L.TotalPayable AS [Total Payable (PHP)],
                            L.TotalPaid AS [Total Paid (PHP)],
                            L.RemainingBalance AS [Balance (PHP)],
                            L.Status AS [Status],
                            CONVERT(VARCHAR(10), L.ReleaseDate, 120) AS [Date Released]
                        FROM dbo.Loans L
                        INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                        WHERE (@StatusFilter = 'All' OR L.Status = @StatusFilter)
                        ORDER BY L.LoanId DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    {
                        cmd.Parameters.AddWithValue("@StatusFilter", statusFilter);

                        using (var da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached loan portfolio.");
                return GetLoanPortfolioFromLocalDb(statusFilter);
            }
        }

        // ==========================================================
        // 5. Report 4: Member Share Capital & Savings Ledger
        // ==========================================================
        public DataTable GetCapitalAndSavingsReport()
        {
            if (!CanUseRemoteSql("Database unreachable — showing cached capital & savings ledger."))
                return GetCapitalAndSavingsFromLocalDb();

            try
            {
                var dt = new DataTable();

                using (var conn = Db.GetOpenConnection())
                {
                    string sql = @"
                        SELECT 
                            M.MemberNo AS [Member No],
                            M.FirstName + ' ' + M.LastName AS [Member Name],
                            M.MembershipStatus AS [Status],
                            SA.AccountNumber AS [Savings Acc No],
                            SA.Balance AS [Savings Balance (PHP)],
                            CA.AccountNumber AS [Share Capital Acc No],
                            CA.TotalContributed AS [Total Contributed (PHP)],
                            (SA.Balance + CA.TotalContributed) AS [Total Equity Held (PHP)]
                        FROM dbo.Members M
                        LEFT JOIN dbo.SavingsAccounts SA ON M.MemberId = SA.MemberId
                        LEFT JOIN dbo.ContributionAccounts CA ON M.MemberId = CA.MemberId
                        ORDER BY (SA.Balance + CA.TotalContributed) DESC;";

                    using (var cmd = new SqlCommand(sql, conn))
                    using (var da = new SqlDataAdapter(cmd))
                    {
                        da.Fill(dt);
                    }
                }

                return dt;
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached capital & savings ledger.");
                return GetCapitalAndSavingsFromLocalDb();
            }
        }

        // ==========================================================
        // OFFLINE SQLITE REPORT HELPERS
        // ==========================================================
        private (decimal TotalSavings, decimal TotalCapital, decimal TotalLoansReleased, decimal TotalCollected, int ActiveMembers) GetExecutiveSummaryFromLocalDb()
        {
            LocalDb.Initialize();
            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT
                    COALESCE((SELECT SUM(Balance) FROM LocalSavingsAccounts), 0),
                    COALESCE((SELECT SUM(TotalContributed) FROM LocalContributionAccounts), 0),
                    COALESCE((SELECT SUM(PrincipalAmount) FROM LocalLoans WHERE Status IN ('Released', 'Fully Paid')), 0),
                    COALESCE((SELECT SUM(TotalAmountPaid) FROM LocalLoanPayments), 0),
                    COALESCE((SELECT COUNT(*) FROM LocalMembers WHERE MembershipStatus = 'Active'), 0);";
            using var r = cmd.ExecuteReader();
            if (r.Read())
            {
                return (
                    Convert.ToDecimal(r.GetDouble(0)),
                    Convert.ToDecimal(r.GetDouble(1)),
                    Convert.ToDecimal(r.GetDouble(2)),
                    Convert.ToDecimal(r.GetDouble(3)),
                    r.GetInt32(4)
                );
            }
            return (0m, 0m, 0m, 0m, 0);
        }

        private DataTable GetStatementOfAccountsFromLocalDb(string search)
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("Member No", typeof(string));
            dt.Columns.Add("Member Name", typeof(string));
            dt.Columns.Add("Contact No", typeof(string));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("Savings Balance (PHP)", typeof(decimal));
            dt.Columns.Add("Share Capital (PHP)", typeof(decimal));
            dt.Columns.Add("Outstanding Loans (PHP)", typeof(decimal));
            dt.Columns.Add("Total Net Equity (PHP)", typeof(decimal));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            string s = search.Trim();
            cmd.CommandText = @"
                SELECT M.MemberNo,
                       M.FirstName || CASE WHEN M.MiddleName IS NOT NULL AND M.MiddleName <> '' THEN ' ' || M.MiddleName ELSE '' END || ' ' || M.LastName,
                       M.ContactNo,
                       M.MembershipStatus,
                       COALESCE(SA.Balance, 0),
                       COALESCE(CA.TotalContributed, 0),
                       COALESCE((SELECT SUM(RemainingBalance) FROM LocalLoans L WHERE L.MemberId = M.MemberId AND L.Status = 'Released'), 0)
                FROM LocalMembers M
                LEFT JOIN LocalSavingsAccounts SA ON M.MemberId = SA.MemberId
                LEFT JOIN LocalContributionAccounts CA ON M.MemberId = CA.MemberId
                WHERE (@s = '' OR M.FirstName LIKE @like OR M.LastName LIKE @like OR M.MemberNo LIKE @like)
                ORDER BY M.MemberId DESC;";
            cmd.Parameters.AddWithValue("@s", s);
            cmd.Parameters.AddWithValue("@like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                decimal sav = Convert.ToDecimal(r.GetDouble(4));
                decimal cap = Convert.ToDecimal(r.GetDouble(5));
                decimal loanBal = Convert.ToDecimal(r.GetDouble(6));
                dt.Rows.Add(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), sav, cap, loanBal, sav + cap);
            }
            return dt;
        }

        private DataTable GetDailyCollectionsFromLocalDb(DateTime fromDate, DateTime toDate)
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("Official Receipt", typeof(string));
            dt.Columns.Add("Date / Time", typeof(string));
            dt.Columns.Add("Loan No", typeof(string));
            dt.Columns.Add("Member Name", typeof(string));
            dt.Columns.Add("Principal (PHP)", typeof(decimal));
            dt.Columns.Add("Interest (PHP)", typeof(decimal));
            dt.Columns.Add("Penalty (PHP)", typeof(decimal));
            dt.Columns.Add("Total Paid (PHP)", typeof(decimal));
            dt.Columns.Add("Mode", typeof(string));
            dt.Columns.Add("Teller / Cashier", typeof(string));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT OfficialReceiptNo, PaymentDate, LoanNumber, MemberFullName,
                       PrincipalPaid, InterestPaid, PenaltyPaid, TotalAmountPaid, PaymentMode, TellerName
                FROM LocalLoanPayments
                ORDER BY PaymentId DESC;";

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime pDate = DateTime.TryParse(r.GetString(1), out var parsed) ? parsed : DateTime.Now;
                if (pDate.Date < fromDate.Date || pDate.Date > toDate.Date) continue;

                dt.Rows.Add(
                    r.GetString(0),
                    pDate.ToString("yyyy-MM-dd HH:mm:ss"),
                    r.IsDBNull(2) ? "" : r.GetString(2),
                    r.IsDBNull(3) ? "" : r.GetString(3),
                    Convert.ToDecimal(r.GetDouble(4)),
                    Convert.ToDecimal(r.GetDouble(5)),
                    Convert.ToDecimal(r.GetDouble(6)),
                    Convert.ToDecimal(r.GetDouble(7)),
                    r.GetString(8),
                    r.IsDBNull(9) ? "Teller" : r.GetString(9)
                );
            }
            return dt;
        }

        private DataTable GetLoanPortfolioFromLocalDb(string statusFilter)
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("Loan No", typeof(string));
            dt.Columns.Add("Member No", typeof(string));
            dt.Columns.Add("Borrower", typeof(string));
            dt.Columns.Add("Loan Type", typeof(string));
            dt.Columns.Add("Principal (PHP)", typeof(decimal));
            dt.Columns.Add("Rate (%/Mo)", typeof(decimal));
            dt.Columns.Add("Term (Mo)", typeof(int));
            dt.Columns.Add("Monthly Amort (PHP)", typeof(decimal));
            dt.Columns.Add("Total Payable (PHP)", typeof(decimal));
            dt.Columns.Add("Total Paid (PHP)", typeof(decimal));
            dt.Columns.Add("Balance (PHP)", typeof(decimal));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("Date Released", typeof(string));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT LoanNumber, COALESCE(MemberNo, ''), COALESCE(FullName, ''), LoanType,
                       PrincipalAmount, InterestRate, TermMonths, MonthlyAmortization,
                       TotalPayable, TotalPaid, RemainingBalance, Status, ReleaseDate
                FROM LocalLoans
                WHERE (@st = 'All' OR Status = @st)
                ORDER BY LoanId DESC;";
            cmd.Parameters.AddWithValue("@st", statusFilter);

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string relStr = "";
                if (!r.IsDBNull(12) && DateTime.TryParse(r.GetString(12), out var rd))
                    relStr = rd.ToString("yyyy-MM-dd");

                dt.Rows.Add(
                    r.GetString(0),
                    r.GetString(1),
                    r.GetString(2),
                    r.GetString(3),
                    Convert.ToDecimal(r.GetDouble(4)),
                    Convert.ToDecimal(r.GetDouble(5)),
                    r.GetInt32(6),
                    Convert.ToDecimal(r.GetDouble(7)),
                    Convert.ToDecimal(r.GetDouble(8)),
                    Convert.ToDecimal(r.GetDouble(9)),
                    Convert.ToDecimal(r.GetDouble(10)),
                    r.GetString(11),
                    relStr
                );
            }
            return dt;
        }

        private DataTable GetCapitalAndSavingsFromLocalDb()
        {
            LocalDb.Initialize();
            var dt = new DataTable();
            dt.Columns.Add("Member No", typeof(string));
            dt.Columns.Add("Member Name", typeof(string));
            dt.Columns.Add("Status", typeof(string));
            dt.Columns.Add("Savings Acc No", typeof(string));
            dt.Columns.Add("Savings Balance (PHP)", typeof(decimal));
            dt.Columns.Add("Share Capital Acc No", typeof(string));
            dt.Columns.Add("Total Contributed (PHP)", typeof(decimal));
            dt.Columns.Add("Total Equity Held (PHP)", typeof(decimal));

            using var conn = LocalDb.GetOpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
                SELECT M.MemberNo,
                       M.FirstName || ' ' || M.LastName,
                       M.MembershipStatus,
                       COALESCE(SA.AccountNumber, ''),
                       COALESCE(SA.Balance, 0),
                       COALESCE(CA.AccountNumber, ''),
                       COALESCE(CA.TotalContributed, 0)
                FROM LocalMembers M
                LEFT JOIN LocalSavingsAccounts SA ON M.MemberId = SA.MemberId
                LEFT JOIN LocalContributionAccounts CA ON M.MemberId = CA.MemberId
                ORDER BY (COALESCE(SA.Balance, 0) + COALESCE(CA.TotalContributed, 0)) DESC;";

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                decimal sav = Convert.ToDecimal(r.GetDouble(4));
                decimal cap = Convert.ToDecimal(r.GetDouble(6));
                dt.Rows.Add(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), sav, r.GetString(5), cap, sav + cap);
            }
            return dt;
        }
    }
}