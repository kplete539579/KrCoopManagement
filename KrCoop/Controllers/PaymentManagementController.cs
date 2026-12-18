using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using KrCoop.Data;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Controllers
{
    public class PaymentManagementController
    {
        private readonly PaymentManagementRepository _repo = new();

        public PaymentMonitoringSummary GetMonitoringSummary()
            => _repo.GetMonitoringSummary();

        public List<InstallmentMonitorRow> GetInstallmentMonitorList(string filter = "All", string search = "")
            => _repo.GetInstallmentMonitorList(filter, search);

        public List<LoanPenaltyRecord> GetPenalties(string statusFilter = "All", string search = "")
            => _repo.GetPenalties(statusFilter, search);

        public List<PaymentNotificationRecord> GetNotifications(string statusFilter = "All", string search = "")
            => _repo.GetNotifications(statusFilter, search);

        public void AdjustPenalty(int penaltyId, string newStatus, string reason, int adminUserId)
            => PenaltyService.AdjustPenalty(penaltyId, newStatus, reason, adminUserId);

        public PenaltyPolicy GetPolicy()
            => PenaltyService.GetPolicy();

        public void SavePolicy(PenaltyPolicy policy)
            => PenaltyService.SavePolicy(policy);

        public void MarkNotificationRead(int notificationId)
            => NotificationService.MarkAsRead(notificationId);

        public void MarkAllNotificationsRead()
            => NotificationService.MarkAllAsRead();

        public Task<AutomationRunResult> RunAutomationAsync()
            => PaymentAutomationService.RunAutomationAsync();

        /// <summary>
        /// In-app testing helper: shifts a single unpaid installment's DueDate relative to Manila Today
        /// and runs PaymentAutomationService so the user can test reminders, grace period & penalties in UI.
        /// </summary>
        public async Task<AutomationRunResult> SimulateInstallmentDueDateAsync(int scheduleId, int daysOffsetFromToday)
        {
            DateTime targetDue = PaymentAutomationService.GetManilaToday().AddDays(daysOffsetFromToday);
            using (var conn = Db.GetOpenConnection())
            {
                PaymentAutomationService.EnsureSchema(conn);
                using (var delNotif = new SqlCommand("DELETE FROM dbo.PaymentNotifications WHERE ScheduleId = @sid;", conn))
                {
                    delNotif.Parameters.AddWithValue("@sid", scheduleId);
                    delNotif.ExecuteNonQuery();
                }
                using (var delPen = new SqlCommand("DELETE FROM dbo.LoanPenalties WHERE ScheduleId = @sid;", conn))
                {
                    delPen.Parameters.AddWithValue("@sid", scheduleId);
                    delPen.ExecuteNonQuery();
                }
                using (var upd = new SqlCommand("UPDATE dbo.LoanSchedules SET DueDate = @dd WHERE ScheduleId = @sid;", conn))
                {
                    upd.Parameters.AddWithValue("@dd", targetDue);
                    upd.Parameters.AddWithValue("@sid", scheduleId);
                    upd.ExecuteNonQuery();
                }
            }

            return await PaymentAutomationService.RunAutomationAsync();
        }
    }
}
