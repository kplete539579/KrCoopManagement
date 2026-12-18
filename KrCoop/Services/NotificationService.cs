using System;
using Microsoft.Data.SqlClient;
using KrCoop.Data;

namespace KrCoop.Services
{
    public static class NotificationService
    {
        public static bool CreateIfNotExists(
            SqlConnection conn,
            SqlTransaction tx,
            int memberId,
            int loanId,
            int scheduleId,
            string notificationType,
            string title,
            string message,
            decimal amountDue,
            DateTime dueDate,
            int daysOffset,
            string paymentStatus)
        {
            using (var chk = new SqlCommand("SELECT COUNT(*) FROM dbo.PaymentNotifications WHERE ScheduleId = @sid AND NotificationType = @nt;", conn, tx))
            {
                chk.Parameters.AddWithValue("@sid", scheduleId);
                chk.Parameters.AddWithValue("@nt", notificationType);
                if (Convert.ToInt32(chk.ExecuteScalar() ?? 0) > 0)
                    return false;
            }

            using (var ins = new SqlCommand(@"
                INSERT INTO dbo.PaymentNotifications
                (MemberId, LoanId, ScheduleId, NotificationType, Title, Message, AmountDue, DueDate, DaysOffset, PaymentStatus, IsRead)
                VALUES
                (@mid, @lid, @sid, @nt, @title, @msg, @amt, @dd, @days, @st, 0);", conn, tx))
            {
                ins.Parameters.AddWithValue("@mid", memberId);
                ins.Parameters.AddWithValue("@lid", loanId);
                ins.Parameters.AddWithValue("@sid", scheduleId);
                ins.Parameters.AddWithValue("@nt", notificationType);
                ins.Parameters.AddWithValue("@title", title);
                ins.Parameters.AddWithValue("@msg", message);
                ins.Parameters.AddWithValue("@amt", amountDue);
                ins.Parameters.AddWithValue("@dd", dueDate.Date);
                ins.Parameters.AddWithValue("@days", daysOffset);
                ins.Parameters.AddWithValue("@st", paymentStatus);
                ins.ExecuteNonQuery();
            }

            return true;
        }

        public static void MarkAsRead(int notificationId)
        {
            using var conn = Db.GetOpenConnection();
            using var cmd = new SqlCommand("UPDATE dbo.PaymentNotifications SET IsRead = 1 WHERE NotificationId = @id;", conn);
            cmd.Parameters.AddWithValue("@id", notificationId);
            cmd.ExecuteNonQuery();
        }

        public static void MarkAllAsRead()
        {
            using var conn = Db.GetOpenConnection();
            using var cmd = new SqlCommand("UPDATE dbo.PaymentNotifications SET IsRead = 1 WHERE IsRead = 0;", conn);
            cmd.ExecuteNonQuery();
        }
    }
}
