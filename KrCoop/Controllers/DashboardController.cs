using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public class DashboardOverviewData
    {
        public bool IsFromLocalCache { get; set; }
        public int ActiveMembers { get; set; }
        public int TotalMembers { get; set; }
        public decimal SavingsPool { get; set; }
        public int SavingsAccountsCount { get; set; }
        public decimal ShareCapital { get; set; }
        public decimal LoanPortfolio { get; set; }
        public int ActiveLoansCount { get; set; }
        public decimal TodayCollections { get; set; }
        public int TodayPaymentsCount { get; set; }
        public PaymentMonitoringSummary Monitoring { get; set; } = new();
        public List<(string Action, string Module, string Details, string Status)> RecentLogs { get; set; } = new();
    }

    /// <summary>
    /// Coordinates dashboard KPIs, payment monitoring stats, and recent activity logs for MainForm.
    /// </summary>
    public class DashboardController
    {
        private readonly PaymentManagementRepository _payRepo = new();

        public DashboardOverviewData GetOverviewData()
        {
            if (!ConnectionMonitor.IsOnline)
                return GetOverviewFromLocalDb();

            try
            {
                var data = new DashboardOverviewData { IsFromLocalCache = false };
                using var conn = Db.GetOpenConnection();

                using (var cmd = new SqlCommand(@"
                    SELECT COUNT(*) AS TotalMembers,
                           ISNULL(SUM(CASE WHEN MembershipStatus = 'Active' THEN 1 ELSE 0 END), 0) AS ActiveMembers
                    FROM dbo.Members;", conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        data.TotalMembers = Convert.ToInt32(r["TotalMembers"]);
                        data.ActiveMembers = Convert.ToInt32(r["ActiveMembers"]);
                    }
                }

                using (var cmd = new SqlCommand("SELECT COUNT(*) AS TotalAccts, ISNULL(SUM(Balance), 0) AS TotalPool FROM dbo.SavingsAccounts;", conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        data.SavingsAccountsCount = Convert.ToInt32(r["TotalAccts"]);
                        data.SavingsPool = Convert.ToDecimal(r["TotalPool"]);
                    }
                }

                using (var cmd = new SqlCommand("SELECT ISNULL(SUM(TotalContributed), 0) FROM dbo.ContributionAccounts;", conn))
                {
                    data.ShareCapital = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                }

                using (var cmd = new SqlCommand("SELECT COUNT(*) AS ActiveCount, ISNULL(SUM(RemainingBalance), 0) AS Portfolio FROM dbo.Loans WHERE Status = 'Released';", conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        data.ActiveLoansCount = Convert.ToInt32(r["ActiveCount"]);
                        data.LoanPortfolio = Convert.ToDecimal(r["Portfolio"]);
                    }
                }

                using (var cmd = new SqlCommand(@"
                    SELECT COUNT(*) AS Cnt, ISNULL(SUM(TotalAmountPaid), 0) AS TotalToday
                    FROM dbo.LoanPayments
                    WHERE CAST(PaymentDate AS DATE) = CAST(GETDATE() AS DATE);", conn))
                using (var r = cmd.ExecuteReader())
                {
                    if (r.Read())
                    {
                        data.TodayPaymentsCount = Convert.ToInt32(r["Cnt"]);
                        data.TodayCollections = Convert.ToDecimal(r["TotalToday"]);
                    }
                }

                using (var cmd = new SqlCommand("SELECT TOP 10 Action, Module, Details FROM dbo.AuditLogs ORDER BY LogId DESC;", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        string act = r["Action"]?.ToString() ?? "EVENT";
                        string status = act.Contains("FAIL", StringComparison.OrdinalIgnoreCase) ? "Warn" : "Success";
                        data.RecentLogs.Add((act, r["Module"]?.ToString() ?? "", r["Details"]?.ToString() ?? "", status));
                    }
                }

                data.Monitoring = _payRepo.GetMonitoringSummary();
                return data;
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "DashboardController.GetOverviewData");
                ConnectionMonitor.SetOffline();
                return GetOverviewFromLocalDb();
            }
        }

        public DashboardOverviewData GetOverviewFromLocalDb()
        {
            var data = new DashboardOverviewData { IsFromLocalCache = true };
            try
            {
                using var conn = LocalDb.GetOpenConnection();
                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), IFNULL(SUM(CASE WHEN MembershipStatus = 'Active' THEN 1 ELSE 0 END), 0) FROM LocalMembers;";
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        data.TotalMembers = Convert.ToInt32(r.GetValue(0));
                        data.ActiveMembers = Convert.ToInt32(r.GetValue(1));
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), IFNULL(SUM(Balance), 0) FROM LocalSavingsAccounts;";
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        data.SavingsAccountsCount = Convert.ToInt32(r.GetValue(0));
                        data.SavingsPool = Convert.ToDecimal(r.GetValue(1));
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT IFNULL(SUM(TotalContributed), 0) FROM LocalContributionAccounts;";
                    data.ShareCapital = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT COUNT(*), IFNULL(SUM(RemainingBalance), 0) FROM LocalLoans WHERE Status = 'Released';";
                    using var r = cmd.ExecuteReader();
                    if (r.Read())
                    {
                        data.ActiveLoansCount = Convert.ToInt32(r.GetValue(0));
                        data.LoanPortfolio = Convert.ToDecimal(r.GetValue(1));
                    }
                }

                using (var cmd = conn.CreateCommand())
                {
                    cmd.CommandText = "SELECT Action, Module, Details FROM LocalAuditLogs ORDER BY LogId DESC LIMIT 10;";
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        string act = r.GetString(0);
                        string status = act.Contains("FAIL", StringComparison.OrdinalIgnoreCase) ? "Warn" : "Success";
                        data.RecentLogs.Add((act, r.GetString(1), r.IsDBNull(2) ? "" : r.GetString(2), status));
                    }
                }

                data.Monitoring = _payRepo.GetMonitoringSummary();
            }
            catch { }

            return data;
        }
    }
}
