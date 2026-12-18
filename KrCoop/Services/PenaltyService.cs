using System;
using System.Globalization;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Services
{
    public static class PenaltyService
    {
        public static PenaltyPolicy GetPolicy(SqlConnection? existingConn = null, SqlTransaction? tx = null)
        {
            var policy = new PenaltyPolicy();
            if (!ConnectionMonitor.IsOnline && existingConn == null)
                return policy;

            try
            {
                bool ownsConn = existingConn == null;
                var conn = existingConn ?? Db.GetOpenConnection();
                try
                {
                    using var cmd = new SqlCommand(@"
                        SELECT SettingKey, SettingValue
                        FROM dbo.SystemSettings
                        WHERE SettingKey IN ('PenaltyType', 'PenaltyRateOrAmount', 'GracePeriodDays', 'PenaltyBasis');", conn, tx);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        string key = r.GetString(0);
                        string val = r.GetString(1).Trim();
                        switch (key)
                        {
                            case "PenaltyType":
                                if (val.Equals("Fixed", StringComparison.OrdinalIgnoreCase) || val.Equals("Percentage", StringComparison.OrdinalIgnoreCase))
                                    policy.PenaltyType = val;
                                break;
                            case "PenaltyRateOrAmount":
                                if (decimal.TryParse(val, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal rate) && rate >= 0)
                                    policy.PenaltyRateOrAmount = rate;
                                break;
                            case "GracePeriodDays":
                                if (int.TryParse(val, out int days) && days >= 0)
                                    policy.GracePeriodDays = days;
                                break;
                            case "PenaltyBasis":
                                if (val.Equals("OriginalInstallment", StringComparison.OrdinalIgnoreCase) || val.Equals("RemainingBalance", StringComparison.OrdinalIgnoreCase))
                                    policy.PenaltyBasis = val;
                                break;
                        }
                    }
                }
                finally
                {
                    if (ownsConn) conn.Dispose();
                }
            }
            catch { }

            return policy;
        }

        public static void SavePolicy(PenaltyPolicy policy)
        {
            if (policy.PenaltyRateOrAmount < 0)
                throw new ArgumentException("Penalty rate or amount cannot be negative.");
            if (policy.GracePeriodDays < 0 || policy.GracePeriodDays > 30)
                throw new ArgumentException("Grace period days must be between 0 and 30.");

            using var conn = Db.GetOpenConnection();
            PaymentAutomationService.EnsureSchema(conn);

            UpsertSetting(conn, "PenaltyType", policy.PenaltyType, "Late payment penalty type: Percentage or Fixed");
            UpsertSetting(conn, "PenaltyRateOrAmount", policy.PenaltyRateOrAmount.ToString("0.00", CultureInfo.InvariantCulture), "Penalty percentage or fixed PHP amount");
            UpsertSetting(conn, "GracePeriodDays", policy.GracePeriodDays.ToString(CultureInfo.InvariantCulture), "Calendar days after due date before penalty is applied");
            UpsertSetting(conn, "PenaltyBasis", policy.PenaltyBasis, "Calculation basis: RemainingBalance or OriginalInstallment");

            AuditLogger.Log("PENALTY_POLICY_UPDATED", "Penalties",
                $"Updated penalty policy: {policy.PenaltyType} ({policy.PenaltyRateOrAmount:N2}), Grace: {policy.GracePeriodDays} days, Basis: {policy.PenaltyBasis}.");
        }

        private static void UpsertSetting(SqlConnection conn, string key, string value, string desc)
        {
            using var cmd = new SqlCommand(@"
                IF EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = @k)
                    UPDATE dbo.SystemSettings SET SettingValue = @v, UpdatedAt = GETDATE() WHERE SettingKey = @k;
                ELSE
                    INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt) VALUES (@k, @v, @d, GETDATE());", conn);
            cmd.Parameters.AddWithValue("@k", key);
            cmd.Parameters.AddWithValue("@v", value);
            cmd.Parameters.AddWithValue("@d", desc);
            cmd.ExecuteNonQuery();
        }

        public static decimal CalculatePenaltyAmount(decimal originalInstallmentDue, decimal outstandingBalance, PenaltyPolicy policy)
        {
            if (outstandingBalance <= 0m || policy.PenaltyRateOrAmount <= 0m)
                return 0m;

            if (policy.PenaltyType.Equals("Fixed", StringComparison.OrdinalIgnoreCase))
                return Math.Round(policy.PenaltyRateOrAmount, 2);

            decimal basisAmount = policy.PenaltyBasis.Equals("OriginalInstallment", StringComparison.OrdinalIgnoreCase)
                ? originalInstallmentDue
                : outstandingBalance;

            return Math.Round(basisAmount * (policy.PenaltyRateOrAmount / 100m), 2);
        }

        public static decimal? ApplyPenaltyIfEligible(
            SqlConnection conn,
            SqlTransaction tx,
            int memberId,
            int loanId,
            int scheduleId,
            decimal originalDue,
            decimal outstandingBalance,
            DateTime manilaToday,
            PenaltyPolicy policy)
        {
            if (outstandingBalance <= 0m) return null;

            // Check if non-reversed penalty already exists for this installment
            using (var chk = new SqlCommand("SELECT COUNT(*) FROM dbo.LoanPenalties WHERE ScheduleId = @sid AND Status <> 'Reversed';", conn, tx))
            {
                chk.Parameters.AddWithValue("@sid", scheduleId);
                if (Convert.ToInt32(chk.ExecuteScalar() ?? 0) > 0)
                    return null;
            }

            decimal penaltyAmount = CalculatePenaltyAmount(originalDue, outstandingBalance, policy);
            if (penaltyAmount <= 0m) return null;

            using (var ins = new SqlCommand(@"
                INSERT INTO dbo.LoanPenalties
                (MemberId, LoanId, ScheduleId, OriginalAmountDue, OutstandingBalanceAtAssessment, PenaltyAmount, PenaltyDate, Status)
                VALUES
                (@mid, @lid, @sid, @orig, @out, @pen, @pdate, 'Unpaid');", conn, tx))
            {
                ins.Parameters.AddWithValue("@mid", memberId);
                ins.Parameters.AddWithValue("@lid", loanId);
                ins.Parameters.AddWithValue("@sid", scheduleId);
                ins.Parameters.AddWithValue("@orig", originalDue);
                ins.Parameters.AddWithValue("@out", outstandingBalance);
                ins.Parameters.AddWithValue("@pen", penaltyAmount);
                ins.Parameters.AddWithValue("@pdate", manilaToday.Date);
                ins.ExecuteNonQuery();
            }

            return penaltyAmount;
        }

        public static void AdjustPenalty(int penaltyId, string newStatus, string reason, int adminUserId)
        {
            if (newStatus != "Waived" && newStatus != "Reversed")
                throw new ArgumentException("Adjustment status must be Waived or Reversed.");
            if (string.IsNullOrWhiteSpace(reason))
                throw new ArgumentException("A reason is required when adjusting a penalty.");

            using var conn = Db.GetOpenConnection();
            using var tx = conn.BeginTransaction();
            try
            {
                string currentStatus = "";
                decimal amt = 0m;
                int loanId = 0;

                using (var getCmd = new SqlCommand("SELECT Status, PenaltyAmount, LoanId FROM dbo.LoanPenalties WITH (UPDLOCK, ROWLOCK) WHERE PenaltyId = @id;", conn, tx))
                {
                    getCmd.Parameters.AddWithValue("@id", penaltyId);
                    using var r = getCmd.ExecuteReader();
                    if (!r.Read()) throw new InvalidOperationException("Penalty record not found.");
                    currentStatus = r.GetString(0);
                    amt = r.GetDecimal(1);
                    loanId = r.GetInt32(2);
                }

                if (currentStatus != "Unpaid")
                    throw new InvalidOperationException($"Only Unpaid penalties can be {newStatus.ToLowerInvariant()} (current status: {currentStatus}).");

                using (var upd = new SqlCommand(@"
                    UPDATE dbo.LoanPenalties
                    SET Status = @st, AdjustmentReason = @reason, AdjustedBy = @uid, AdjustedAt = GETDATE()
                    WHERE PenaltyId = @id;", conn, tx))
                {
                    upd.Parameters.AddWithValue("@st", newStatus);
                    upd.Parameters.AddWithValue("@reason", reason.Trim());
                    upd.Parameters.AddWithValue("@uid", adminUserId);
                    upd.Parameters.AddWithValue("@id", penaltyId);
                    upd.ExecuteNonQuery();
                }

                tx.Commit();
                AuditLogger.Log($"PENALTY_{newStatus.ToUpperInvariant()}", "Penalties",
                    $"Penalty #{penaltyId} (₱{amt:N2} on Loan #{loanId}) marked as {newStatus}. Reason: {reason.Trim()}");
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }
    }
}
