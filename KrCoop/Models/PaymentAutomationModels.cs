using System;

namespace KrCoop.Models
{
    public class PenaltyPolicy
    {
        public string PenaltyType { get; set; } = "Percentage";          // "Percentage" or "Fixed"
        public decimal PenaltyRateOrAmount { get; set; } = 2.00m;        // e.g. 2.00% or ₱200.00
        public int GracePeriodDays { get; set; } = 3;                    // Default 3 calendar days
        public string PenaltyBasis { get; set; } = "RemainingBalance";   // "RemainingBalance" or "OriginalInstallment"
    }

    public class LoanPenaltyRecord
    {
        public int PenaltyId { get; set; }
        public int MemberId { get; set; }
        public int LoanId { get; set; }
        public int ScheduleId { get; set; }
        public string MemberNo { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public string LoanNumber { get; set; } = string.Empty;
        public int InstallmentNo { get; set; }
        public DateTime DueDate { get; set; }
        public decimal OriginalAmountDue { get; set; }
        public decimal OutstandingBalanceAtAssessment { get; set; }
        public decimal PenaltyAmount { get; set; }
        public DateTime PenaltyDate { get; set; }
        public string Status { get; set; } = "Unpaid";
        public DateTime? DatePaid { get; set; }
        public string? AdjustmentReason { get; set; }
        public string? AdjustedByName { get; set; }
    }

    public class PaymentNotificationRecord
    {
        public int NotificationId { get; set; }
        public int MemberId { get; set; }
        public int LoanId { get; set; }
        public int ScheduleId { get; set; }
        public string MemberNo { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public string LoanNumber { get; set; } = string.Empty;
        public string NotificationType { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public decimal AmountDue { get; set; }
        public DateTime DueDate { get; set; }
        public int DaysOffset { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class InstallmentMonitorRow
    {
        public int ScheduleId { get; set; }
        public int LoanId { get; set; }
        public int MemberId { get; set; }
        public string LoanNumber { get; set; } = string.Empty;
        public string MemberNo { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public int InstallmentNo { get; set; }
        public DateTime DueDate { get; set; }
        public decimal OriginalDue { get; set; }
        public decimal AmountPaid { get; set; }
        public decimal OutstandingBalance { get; set; }
        public decimal UnpaidPenalty { get; set; }
        public decimal TotalPayable => OutstandingBalance + UnpaidPenalty;
        public string MonitorStatus { get; set; } = string.Empty; // Paid, Upcoming, Within Grace Period, Overdue, Penalty Applied
        public int DaysOffset { get; set; }
    }

    public class PaymentMonitoringSummary
    {
        public int UpcomingCount { get; set; }
        public decimal UpcomingAmount { get; set; }
        public int GraceCount { get; set; }
        public decimal GraceAmount { get; set; }
        public int OverdueCount { get; set; }
        public decimal OverdueAmount { get; set; }
        public int UnpaidPenaltiesCount { get; set; }
        public decimal PenaltiesCollected { get; set; }
        public decimal TotalOutstandingPayments { get; set; }
    }
}
