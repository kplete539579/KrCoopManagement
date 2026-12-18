using System;
using System.Collections.Generic;
using Microsoft.Data.SqlClient;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Data
{
    public class PaymentManagementRepository
    {
        public PaymentMonitoringSummary GetMonitoringSummary()
        {
            var summary = new PaymentMonitoringSummary();
            if (!ConnectionMonitor.IsOnline)
                return GetMonitoringSummaryFromLocalDb();

            try
            {
                DateTime today = PaymentAutomationService.GetManilaToday();
                using var conn = Db.GetOpenConnection();
                PaymentAutomationService.EnsureSchema(conn);
                var policy = PenaltyService.GetPolicy(conn);

                using (var cmd = new SqlCommand(@"
                    SELECT S.DueDate, (S.TotalDue - S.AmountPaid) AS Outstanding
                    FROM dbo.LoanSchedules S
                    INNER JOIN dbo.Loans L ON S.LoanId = L.LoanId
                    WHERE L.Status = 'Released' AND S.Status <> 'Paid' AND (S.TotalDue - S.AmountPaid) > 0;", conn))
                using (var r = cmd.ExecuteReader())
                {
                    while (r.Read())
                    {
                        DateTime due = r.GetDateTime(0).Date;
                        decimal outAmt = r.GetDecimal(1);
                        summary.TotalOutstandingPayments += outAmt;

                        int daysPast = (today - due).Days;
                        if (daysPast <= 0)
                        {
                            summary.UpcomingCount++;
                            summary.UpcomingAmount += outAmt;
                        }
                        else if (daysPast <= policy.GracePeriodDays)
                        {
                            summary.GraceCount++;
                            summary.GraceAmount += outAmt;
                        }
                        else
                        {
                            summary.OverdueCount++;
                            summary.OverdueAmount += outAmt;
                        }
                    }
                }

                using (var pCmd = new SqlCommand(@"
                    SELECT
                        COUNT(CASE WHEN Status = 'Unpaid' THEN 1 END),
                        ISNULL(SUM(CASE WHEN Status = 'Paid' THEN PenaltyAmount ELSE 0 END), 0)
                    FROM dbo.LoanPenalties;", conn))
                using (var pr = pCmd.ExecuteReader())
                {
                    if (pr.Read())
                    {
                        summary.UnpaidPenaltiesCount = pr.IsDBNull(0) ? 0 : pr.GetInt32(0);
                        summary.PenaltiesCollected = pr.IsDBNull(1) ? 0m : pr.GetDecimal(1);
                    }
                }
            }
            catch (SqlException)
            {
                return GetMonitoringSummaryFromLocalDb();
            }

            return summary;
        }

        private PaymentMonitoringSummary GetMonitoringSummaryFromLocalDb()
        {
            var summary = new PaymentMonitoringSummary();
            try
            {
                DateTime today = PaymentAutomationService.GetManilaToday();
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = @"
                    SELECT S.DueDate, (S.TotalDue - S.AmountPaid)
                    FROM LocalLoanSchedules S
                    INNER JOIN LocalLoans L ON S.LoanId = L.LoanId
                    WHERE L.Status = 'Released' AND S.Status <> 'Paid' AND (S.TotalDue - S.AmountPaid) > 0;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                {
                    DateTime due = DateTime.TryParse(r.GetString(0), out var d) ? d.Date : today;
                    decimal outAmt = Convert.ToDecimal(r.GetDouble(1));
                    summary.TotalOutstandingPayments += outAmt;

                    int daysPast = (today - due).Days;
                    if (daysPast <= 0) { summary.UpcomingCount++; summary.UpcomingAmount += outAmt; }
                    else if (daysPast <= 3) { summary.GraceCount++; summary.GraceAmount += outAmt; }
                    else { summary.OverdueCount++; summary.OverdueAmount += outAmt; }
                }
            }
            catch { }
            return summary;
        }

        public List<InstallmentMonitorRow> GetInstallmentMonitorList(string filter = "All", string search = "")
        {
            var list = new List<InstallmentMonitorRow>();
            if (!ConnectionMonitor.IsOnline) return list;

            DateTime today = PaymentAutomationService.GetManilaToday();
            using var conn = Db.GetOpenConnection();
            PaymentAutomationService.EnsureSchema(conn);
            var policy = PenaltyService.GetPolicy(conn);

            string s = search.Trim();
            using var cmd = new SqlCommand(@"
                SELECT S.ScheduleId, S.LoanId, L.MemberId, L.LoanNumber, M.MemberNo,
                       M.FirstName + ' ' + M.LastName AS MemberName,
                       S.InstallmentNo, S.DueDate, S.TotalDue, S.AmountPaid, S.Status,
                       ISNULL((SELECT SUM(P.PenaltyAmount) FROM dbo.LoanPenalties P WHERE P.ScheduleId = S.ScheduleId AND P.Status = 'Unpaid'), 0) AS UnpaidPenalty
                FROM dbo.LoanSchedules S
                INNER JOIN dbo.Loans L ON S.LoanId = L.LoanId
                INNER JOIN dbo.Members M ON L.MemberId = M.MemberId
                WHERE L.Status IN ('Released', 'Fully Paid')
                  AND (@Search = '' OR L.LoanNumber LIKE @Like OR M.MemberNo LIKE @Like OR M.FirstName LIKE @Like OR M.LastName LIKE @Like)
                ORDER BY S.DueDate ASC, S.InstallmentNo ASC;", conn);
            cmd.Parameters.AddWithValue("@Search", s);
            cmd.Parameters.AddWithValue("@Like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                DateTime due = r.GetDateTime(7).Date;
                decimal origDue = r.GetDecimal(8);
                decimal paid = r.GetDecimal(9);
                string rawStatus = r.GetString(10);
                decimal unpaidPen = r.GetDecimal(11);
                decimal outBal = Math.Max(0m, origDue - paid);
                int daysPast = (today - due).Days;

                string monitorStatus;
                if (rawStatus == "Paid" || outBal <= 0m)
                    monitorStatus = "Paid";
                else if (unpaidPen > 0m)
                    monitorStatus = "Penalty Applied";
                else if (daysPast <= 0)
                    monitorStatus = "Upcoming";
                else if (daysPast <= policy.GracePeriodDays)
                    monitorStatus = "Within Grace Period";
                else
                    monitorStatus = "Overdue";

                if (filter != "All" && !monitorStatus.Equals(filter, StringComparison.OrdinalIgnoreCase))
                    continue;

                list.Add(new InstallmentMonitorRow
                {
                    ScheduleId = r.GetInt32(0),
                    LoanId = r.GetInt32(1),
                    MemberId = r.GetInt32(2),
                    LoanNumber = r.GetString(3),
                    MemberNo = r.GetString(4),
                    MemberName = UiTheme.ToTitleCase(r.GetString(5)),
                    InstallmentNo = r.GetInt32(6),
                    DueDate = due,
                    OriginalDue = origDue,
                    AmountPaid = paid,
                    OutstandingBalance = outBal,
                    UnpaidPenalty = unpaidPen,
                    MonitorStatus = monitorStatus,
                    DaysOffset = daysPast
                });
            }

            return list;
        }

        public List<LoanPenaltyRecord> GetPenalties(string statusFilter = "All", string search = "")
        {
            var list = new List<LoanPenaltyRecord>();
            if (!ConnectionMonitor.IsOnline) return list;

            using var conn = Db.GetOpenConnection();
            PaymentAutomationService.EnsureSchema(conn);

            string s = search.Trim();
            using var cmd = new SqlCommand(@"
                SELECT P.PenaltyId, P.MemberId, P.LoanId, P.ScheduleId,
                       M.MemberNo, M.FirstName + ' ' + M.LastName AS MemberName,
                       L.LoanNumber, S.InstallmentNo, S.DueDate,
                       P.OriginalAmountDue, P.OutstandingBalanceAtAssessment, P.PenaltyAmount,
                       P.PenaltyDate, P.Status, P.DatePaid, P.AdjustmentReason,
                       ISNULL(U.FullName, '') AS AdjustedByName
                FROM dbo.LoanPenalties P
                INNER JOIN dbo.Members M ON P.MemberId = M.MemberId
                INNER JOIN dbo.Loans L ON P.LoanId = L.LoanId
                INNER JOIN dbo.LoanSchedules S ON P.ScheduleId = S.ScheduleId
                LEFT JOIN dbo.Users U ON P.AdjustedBy = U.UserId
                WHERE (@St = 'All' OR P.Status = @St)
                  AND (@Search = '' OR L.LoanNumber LIKE @Like OR M.MemberNo LIKE @Like OR M.FirstName LIKE @Like OR M.LastName LIKE @Like)
                ORDER BY P.PenaltyId DESC;", conn);
            cmd.Parameters.AddWithValue("@St", statusFilter);
            cmd.Parameters.AddWithValue("@Search", s);
            cmd.Parameters.AddWithValue("@Like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new LoanPenaltyRecord
                {
                    PenaltyId = r.GetInt32(0),
                    MemberId = r.GetInt32(1),
                    LoanId = r.GetInt32(2),
                    ScheduleId = r.GetInt32(3),
                    MemberNo = r.GetString(4),
                    MemberName = UiTheme.ToTitleCase(r.GetString(5)),
                    LoanNumber = r.GetString(6),
                    InstallmentNo = r.GetInt32(7),
                    DueDate = r.GetDateTime(8),
                    OriginalAmountDue = r.GetDecimal(9),
                    OutstandingBalanceAtAssessment = r.GetDecimal(10),
                    PenaltyAmount = r.GetDecimal(11),
                    PenaltyDate = r.GetDateTime(12),
                    Status = r.GetString(13),
                    DatePaid = r.IsDBNull(14) ? null : r.GetDateTime(14),
                    AdjustmentReason = r.IsDBNull(15) ? null : r.GetString(15),
                    AdjustedByName = r.GetString(16)
                });
            }

            return list;
        }

        public List<PaymentNotificationRecord> GetNotifications(string statusFilter = "All", string search = "")
        {
            var list = new List<PaymentNotificationRecord>();
            if (!ConnectionMonitor.IsOnline) return list;

            using var conn = Db.GetOpenConnection();
            PaymentAutomationService.EnsureSchema(conn);

            string s = search.Trim();
            using var cmd = new SqlCommand(@"
                SELECT N.NotificationId, N.MemberId, N.LoanId, N.ScheduleId,
                       M.MemberNo, M.FirstName + ' ' + M.LastName AS MemberName,
                       L.LoanNumber, N.NotificationType, N.Title, N.Message,
                       N.AmountDue, N.DueDate, N.DaysOffset, N.PaymentStatus, N.IsRead, N.CreatedAt
                FROM dbo.PaymentNotifications N
                INNER JOIN dbo.Members M ON N.MemberId = M.MemberId
                INNER JOIN dbo.Loans L ON N.LoanId = L.LoanId
                WHERE (@Filter = 'All' OR (@Filter = 'Unread' AND N.IsRead = 0) OR (@Filter = 'Read' AND N.IsRead = 1))
                  AND (@Search = '' OR L.LoanNumber LIKE @Like OR M.MemberNo LIKE @Like OR M.FirstName LIKE @Like OR M.LastName LIKE @Like OR N.Title LIKE @Like)
                ORDER BY N.NotificationId DESC;", conn);
            cmd.Parameters.AddWithValue("@Filter", statusFilter);
            cmd.Parameters.AddWithValue("@Search", s);
            cmd.Parameters.AddWithValue("@Like", $"%{s}%");

            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new PaymentNotificationRecord
                {
                    NotificationId = r.GetInt32(0),
                    MemberId = r.GetInt32(1),
                    LoanId = r.GetInt32(2),
                    ScheduleId = r.GetInt32(3),
                    MemberNo = r.GetString(4),
                    MemberName = UiTheme.ToTitleCase(r.GetString(5)),
                    LoanNumber = r.GetString(6),
                    NotificationType = r.GetString(7),
                    Title = r.GetString(8),
                    Message = r.GetString(9),
                    AmountDue = r.GetDecimal(10),
                    DueDate = r.GetDateTime(11),
                    DaysOffset = r.GetInt32(12),
                    PaymentStatus = r.GetString(13),
                    IsRead = r.GetBoolean(14),
                    CreatedAt = r.GetDateTime(15)
                });
            }

            return list;
        }
    }
}
