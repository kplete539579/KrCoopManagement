using System;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public record CreditEvaluationDto(
        string Standing,
        Color BadgeBg,
        Color BadgeFg,
        string Reason,
        decimal Equity,
        bool EquityPass,
        decimal MaxLoanable,
        bool MaxLoanPass,
        decimal Dti,
        bool DtiPass,
        int OtherActiveLoans,
        bool OtherLoansPass);

    public class LoanController
    {
        private readonly LoanRepository _repo = new();

        public List<Loan> GetLoans(string search = "", string statusFilter = "All")
            => _repo.GetAll(search, statusFilter);

        public (int TotalApplications, int ActiveLoans, decimal TotalReleased, decimal TotalCollected) GetSummaryStats()
            => _repo.GetSummaryStats();

        public List<LoanSchedule> GetSchedule(int loanId)
            => _repo.GetSchedule(loanId);

        public int ApplyLoan(Loan loan, int createdByUserId)
            => _repo.ApplyLoan(loan, createdByUserId);

        public void ApproveLoan(int loanId, int approvedByUserId)
            => _repo.ApproveLoan(loanId, approvedByUserId);

        public void RejectLoan(int loanId, string reason, int rejectedByUserId)
            => _repo.RejectLoan(loanId, reason, rejectedByUserId);

        public void ReleaseLoan(int loanId, int releasedByUserId)
            => _repo.ReleaseLoan(loanId, releasedByUserId);

        public void CancelApplication(int loanId)
            => _repo.CancelApplication(loanId);

        public CreditEvaluationDto EvaluateMemberCredit(int memberId, int currentLoanId, decimal principal, decimal monthlyAmort)
        {
            try
            {
                decimal shareCap = 0m, monthlyIncome = 0m;
                int otherActiveLoans = 0;

                if (ConnectionMonitor.IsOnline && memberId > 0)
                {
                    using var conn = Db.GetOpenConnection();
                    using (var cmd = new SqlCommand("SELECT ISNULL(TotalContributed, 0) FROM dbo.ContributionAccounts WHERE MemberId = @M", conn))
                    {
                        cmd.Parameters.AddWithValue("@M", memberId);
                        shareCap = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                    }
                    using (var cmd = new SqlCommand("SELECT ISNULL(MonthlyIncome, 0) FROM dbo.Members WHERE MemberId = @M", conn))
                    {
                        cmd.Parameters.AddWithValue("@M", memberId);
                        monthlyIncome = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                    }
                    using (var cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.Loans WHERE MemberId = @M AND LoanId <> @L AND Status IN ('Released', 'Approved')", conn))
                    {
                        cmd.Parameters.AddWithValue("@M", memberId);
                        cmd.Parameters.AddWithValue("@L", currentLoanId);
                        otherActiveLoans = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }
                }
                else
                {
                    LocalDb.Initialize();
                    using var lconn = LocalDb.GetOpenConnection();
                    using (var cmd = lconn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT COALESCE(TotalContributed, 0) FROM LocalContributionAccounts WHERE MemberId = @M;";
                        cmd.Parameters.AddWithValue("@M", memberId);
                        shareCap = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                    }
                    using (var cmd = lconn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT COALESCE(MonthlyIncome, 0) FROM LocalMembers WHERE MemberId = @M;";
                        cmd.Parameters.AddWithValue("@M", memberId);
                        monthlyIncome = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                    }
                    using (var cmd = lconn.CreateCommand())
                    {
                        cmd.CommandText = "SELECT COUNT(*) FROM LocalLoans WHERE MemberId = @M AND LoanId <> @L AND Status IN ('Released', 'Approved');";
                        cmd.Parameters.AddWithValue("@M", memberId);
                        cmd.Parameters.AddWithValue("@L", currentLoanId);
                        otherActiveLoans = Convert.ToInt32(cmd.ExecuteScalar() ?? 0);
                    }
                }

                decimal maxEligible = shareCap * 3m;
                decimal dti = monthlyIncome > 0m ? (monthlyAmort / monthlyIncome) * 100m : 100m;

                bool equityPass = shareCap > 0m;
                bool maxLoanPass = principal <= maxEligible;
                bool dtiPass = dti <= 40m;
                bool otherLoansPass = otherActiveLoans == 0;

                var reasons = new List<string>();
                if (!maxLoanPass) reasons.Add($"Principal exceeds 3× equity (₱{maxEligible:N0})");
                if (!dtiPass) reasons.Add($"DTI {dti:0.#}% exceeds 40% limit");
                if (!otherLoansPass) reasons.Add($"{otherActiveLoans} other active loan(s)");

                if (maxLoanPass && dtiPass && otherLoansPass)
                {
                    return new CreditEvaluationDto(
                        "ELIGIBLE", Color.FromArgb(230, 242, 236), Color.FromArgb(47, 107, 79),
                        "All credit thresholds passed.",
                        shareCap, equityPass, maxEligible, maxLoanPass, dti, dtiPass, otherActiveLoans, otherLoansPass);
                }

                string reasonText = reasons.Count > 0 ? "Reason: " + string.Join(" · ", reasons) : "Manual credit review recommended.";
                if (dti <= 55m && otherActiveLoans <= 1)
                {
                    return new CreditEvaluationDto(
                        "REVIEW NEEDED", Color.FromArgb(247, 239, 217), Color.FromArgb(138, 106, 31),
                        reasonText,
                        shareCap, equityPass, maxEligible, maxLoanPass, dti, dtiPass, otherActiveLoans, otherLoansPass);
                }

                return new CreditEvaluationDto(
                    "HIGH RISK", Color.FromArgb(250, 236, 236), Color.FromArgb(155, 74, 74),
                    reasonText,
                    shareCap, equityPass, maxEligible, maxLoanPass, dti, dtiPass, otherActiveLoans, otherLoansPass);
            }
            catch
            {
                return new CreditEvaluationDto(
                    "UNAVAILABLE", UiTheme.RowDivider, UiTheme.TextMuted,
                    "Unable to compute credit metrics.",
                    0m, false, 0m, false, 0m, false, 0, false);
            }
        }
    }
}
