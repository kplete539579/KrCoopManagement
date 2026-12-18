using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Services
{
    public class AutomationRunResult
    {
        public int RemindersCreated { get; set; }
        public int PenaltiesApplied { get; set; }
        public string Summary => $"Automation complete: {RemindersCreated} notification(s) generated, {PenaltiesApplied} penalty(ies) applied.";
    }

    /// <summary>
    /// Idempotent payment schedule monitor using Asia/Manila time:
    /// - Reminders 3 days before, 1 day before, and on due date
    /// - 3-calendar-day grace period reminders (Days 1-3, no penalty)
    /// - Automatic penalty application on Day 4+ if installment still has an unpaid balance
    /// </summary>
    public static class PaymentAutomationService
    {
        private static readonly object _runLock = new();
        private static bool _isRunning;
        private static bool _schemaEnsured;

        public static DateTime GetManilaToday()
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById("Singapore Standard Time"); // UTC+08:00 Asia/Manila on Windows
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, tz).Date;
            }
            catch
            {
                return DateTime.UtcNow.AddHours(8).Date;
            }
        }

        public static void EnsureSchema(SqlConnection conn)
        {
            if (_schemaEnsured) return;

            string sql = @"
                IF OBJECT_ID('dbo.SystemSettings', 'U') IS NOT NULL
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyType')
                        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                        VALUES ('PenaltyType', 'Percentage', 'Late payment penalty type: Percentage or Fixed', GETDATE());
                    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyRateOrAmount')
                        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                        VALUES ('PenaltyRateOrAmount', '2.00', 'Penalty percentage (e.g. 2.00 = 2%) or fixed PHP amount', GETDATE());
                    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'GracePeriodDays')
                        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                        VALUES ('GracePeriodDays', '3', 'Calendar days after due date before penalty is applied', GETDATE());
                    IF NOT EXISTS (SELECT 1 FROM dbo.SystemSettings WHERE SettingKey = 'PenaltyBasis')
                        INSERT INTO dbo.SystemSettings (SettingKey, SettingValue, Description, UpdatedAt)
                        VALUES ('PenaltyBasis', 'RemainingBalance', 'Calculation basis: RemainingBalance or OriginalInstallment', GETDATE());
                END

                IF OBJECT_ID('dbo.LoanPenalties', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.LoanPenalties (
                        PenaltyId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        MemberId INT NOT NULL,
                        LoanId INT NOT NULL,
                        ScheduleId INT NOT NULL,
                        OriginalAmountDue DECIMAL(18,2) NOT NULL,
                        OutstandingBalanceAtAssessment DECIMAL(18,2) NOT NULL,
                        PenaltyAmount DECIMAL(18,2) NOT NULL,
                        PenaltyDate DATE NOT NULL,
                        Status NVARCHAR(20) NOT NULL DEFAULT 'Unpaid',
                        DatePaid DATETIME2 NULL,
                        AdjustmentReason NVARCHAR(500) NULL,
                        AdjustedBy INT NULL,
                        AdjustedAt DATETIME2 NULL,
                        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT FK_LoanPenalties_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
                        CONSTRAINT FK_LoanPenalties_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
                        CONSTRAINT FK_LoanPenalties_Schedules FOREIGN KEY (ScheduleId) REFERENCES dbo.LoanSchedules(ScheduleId)
                    );
                    CREATE UNIQUE INDEX UQ_LoanPenalties_ActiveSchedule ON dbo.LoanPenalties(ScheduleId) WHERE Status <> 'Reversed';
                    CREATE INDEX IX_LoanPenalties_MemberStatus ON dbo.LoanPenalties(MemberId, Status);
                END

                IF OBJECT_ID('dbo.PaymentNotifications', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.PaymentNotifications (
                        NotificationId INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
                        MemberId INT NOT NULL,
                        LoanId INT NOT NULL,
                        ScheduleId INT NOT NULL,
                        NotificationType NVARCHAR(40) NOT NULL,
                        Title NVARCHAR(150) NOT NULL,
                        Message NVARCHAR(500) NOT NULL,
                        AmountDue DECIMAL(18,2) NOT NULL,
                        DueDate DATE NOT NULL,
                        DaysOffset INT NOT NULL DEFAULT 0,
                        PaymentStatus NVARCHAR(40) NOT NULL,
                        IsRead BIT NOT NULL DEFAULT 0,
                        CreatedAt DATETIME2 NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT FK_PaymentNotifications_Members FOREIGN KEY (MemberId) REFERENCES dbo.Members(MemberId),
                        CONSTRAINT FK_PaymentNotifications_Loans FOREIGN KEY (LoanId) REFERENCES dbo.Loans(LoanId),
                        CONSTRAINT FK_PaymentNotifications_Schedules FOREIGN KEY (ScheduleId) REFERENCES dbo.LoanSchedules(ScheduleId),
                        CONSTRAINT UQ_PaymentNotifications_ScheduleEvent UNIQUE (ScheduleId, NotificationType)
                    );
                    CREATE INDEX IX_PaymentNotifications_MemberRead ON dbo.PaymentNotifications(MemberId, IsRead, CreatedAt DESC);
                END";

            using var cmd = new SqlCommand(sql, conn);
            cmd.ExecuteNonQuery();
            _schemaEnsured = true;
        }

        public static async Task<AutomationRunResult> RunAutomationAsync()
        {
            if (!ConnectionMonitor.IsOnline)
                return new AutomationRunResult();

            lock (_runLock)
            {
                if (_isRunning) return new AutomationRunResult();
                _isRunning = true;
            }

            try
            {
                return await Task.Run(() => RunInternal());
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "PaymentAutomationService.RunAutomationAsync");
                return new AutomationRunResult();
            }
            finally
            {
                lock (_runLock) { _isRunning = false; }
            }
        }

        private static AutomationRunResult RunInternal()
        {
            var result = new AutomationRunResult();
            DateTime today = GetManilaToday();

            using var conn = Db.GetOpenConnection();
            EnsureSchema(conn);

            var policy = PenaltyService.GetPolicy(conn);

            var items = new List<(int SchedId, int LoanId, int MemberId, string LoanNo, string MemberNo, string MemberName, int InstNo, DateTime DueDate, decimal TotalDue, decimal Paid)>();
            using (var cmd = new SqlCommand(@"
                SELECT S.ScheduleId, S.LoanId, L.MemberId, L.LoanNumber, M.MemberNo,
                       M.FirstName + ' ' + M.LastName AS MemberName,
                       S.InstallmentNo, S.DueDate, S.TotalDue, S.AmountPaid
                FROM dbo.LoanSchedules S
                INNER JOIN dbo.Loans L ON S.LoanId = L.LoanId
                INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                WHERE L.Status = 'Released' AND S.Status <> 'Paid' AND (S.TotalDue - S.AmountPaid) > 0;", conn))
            using (var r = cmd.ExecuteReader())
            {
                while (r.Read())
                {
                    items.Add((
                        r.GetInt32(0), r.GetInt32(1), r.GetInt32(2), r.GetString(3), r.GetString(4),
                        r.GetString(5), r.GetInt32(6), r.GetDateTime(7).Date, r.GetDecimal(8), r.GetDecimal(9)
                    ));
                }
            }

            foreach (var it in items)
            {
                decimal outstanding = Math.Max(0m, it.TotalDue - it.Paid);
                if (outstanding <= 0m) continue;

                int daysUntilDue = (it.DueDate - today).Days; // positive = upcoming, 0 = due today, negative = past due
                int daysPastDue = -daysUntilDue;

                using var tx = conn.BeginTransaction();
                try
                {
                    if (daysUntilDue == 3)
                    {
                        string msg = $"Payment Reminder ({it.MemberName} · {it.MemberNo}): Your loan payment (#{it.InstNo} on {it.LoanNo}) of ₱{outstanding:N2} is due on {it.DueDate:MMMM dd, yyyy} (in 3 days). Please settle on or before the due date to avoid penalties.";
                        if (NotificationService.CreateIfNotExists(conn, tx, it.MemberId, it.LoanId, it.SchedId,
                            "Reminder3Days", "Upcoming Payment (3 Days Left)", msg, outstanding, it.DueDate, 3, "Upcoming"))
                            result.RemindersCreated++;
                    }
                    else if (daysUntilDue == 1)
                    {
                        string msg = $"Payment Reminder ({it.MemberName} · {it.MemberNo}): Your loan payment (#{it.InstNo} on {it.LoanNo}) of ₱{outstanding:N2} is due tomorrow ({it.DueDate:MMMM dd, yyyy}). Please pay at the cooperative teller counter to avoid penalties.";
                        if (NotificationService.CreateIfNotExists(conn, tx, it.MemberId, it.LoanId, it.SchedId,
                            "Reminder1Day", "Payment Due Tomorrow", msg, outstanding, it.DueDate, 1, "Upcoming"))
                            result.RemindersCreated++;
                    }
                    else if (daysUntilDue == 0)
                    {
                        string msg = $"Due Today ({it.MemberName} · {it.MemberNo}): Your loan payment (#{it.InstNo} on {it.LoanNo}) of ₱{outstanding:N2} is due today, {it.DueDate:MMMM dd, yyyy}. You have a {policy.GracePeriodDays}-day grace period before penalties apply.";
                        if (NotificationService.CreateIfNotExists(conn, tx, it.MemberId, it.LoanId, it.SchedId,
                            "DueDate", "Payment Due Today", msg, outstanding, it.DueDate, 0, "Due Today"))
                            result.RemindersCreated++;
                    }
                    else if (daysPastDue >= 1 && daysPastDue <= policy.GracePeriodDays)
                    {
                        int daysLeft = policy.GracePeriodDays - daysPastDue;
                        string graceType = $"GraceDay{daysPastDue}";
                        string msg = $"Grace Period Notice ({it.MemberName} · {it.MemberNo}): Installment #{it.InstNo} on {it.LoanNo} (₱{outstanding:N2}, due {it.DueDate:MMM dd, yyyy}) is in Day {daysPastDue} of {policy.GracePeriodDays} grace period ({daysLeft} day(s) left before penalty). Settle now with zero penalty.";
                        if (NotificationService.CreateIfNotExists(conn, tx, it.MemberId, it.LoanId, it.SchedId,
                            graceType, $"Grace Period Day {daysPastDue} of {policy.GracePeriodDays}", msg, outstanding, it.DueDate, -daysPastDue, "Within Grace Period"))
                            result.RemindersCreated++;
                    }
                    else if (daysPastDue > policy.GracePeriodDays)
                    {
                        decimal? appliedPenalty = PenaltyService.ApplyPenaltyIfEligible(
                            conn, tx, it.MemberId, it.LoanId, it.SchedId, it.TotalDue, outstanding, today, policy);

                        if (appliedPenalty.HasValue && appliedPenalty.Value > 0m)
                        {
                            result.PenaltiesApplied++;
                            string msg = $"Penalty Applied ({it.MemberName} · {it.MemberNo}): Grace period ended for Installment #{it.InstNo} on {it.LoanNo} (due {it.DueDate:MMM dd, yyyy}). A penalty of ₱{appliedPenalty.Value:N2} has been assessed on ₱{outstanding:N2} ({daysPastDue} day(s) overdue). Total payable: ₱{outstanding + appliedPenalty.Value:N2}.";
                            if (NotificationService.CreateIfNotExists(conn, tx, it.MemberId, it.LoanId, it.SchedId,
                                "PenaltyApplied", "Late Payment Penalty Applied", msg, outstanding + appliedPenalty.Value, it.DueDate, -daysPastDue, "Penalty Applied"))
                                result.RemindersCreated++;
                        }
                    }

                    tx.Commit();
                }
                catch (Exception ex)
                {
                    tx.Rollback();
                    ErrorLogger.Log(ex, $"PaymentAutomationService.Schedule#{it.SchedId}");
                }
            }

            if (result.PenaltiesApplied > 0)
            {
                AuditLogger.Log("AUTOMATION_PENALTIES_APPLIED", "Automation", result.Summary);
            }

            return result;
        }
    }
}
