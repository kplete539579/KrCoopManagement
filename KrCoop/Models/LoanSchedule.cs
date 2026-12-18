using System;

namespace KrCoop.Models
{
    public class LoanSchedule
    {
        public int ScheduleId { get; set; }
        public int LoanId { get; set; }
        public int InstallmentNo { get; set; }
        public DateTime DueDate { get; set; }
        public decimal PrincipalDue { get; set; }
        public decimal InterestDue { get; set; }
        public decimal TotalDue { get; set; }
        public decimal AmountPaid { get; set; }
        public string Status { get; set; } = "Unpaid";    // Unpaid, Partially Paid, Paid
        public DateTime? PaidDate { get; set; }
        public decimal RunningBalance { get; set; }

        // Display properties
        public string DisplayInstallment => $"#{InstallmentNo:D2}";
        public string DisplayDueDate => DueDate.ToString("MMM dd, yyyy");
        public string DisplayPrincipalDue => $"₱ {PrincipalDue:N2}";
        public string DisplayInterestDue => $"₱ {InterestDue:N2}";
        public string DisplayTotalDue => $"₱ {TotalDue:N2}";
        public string DisplayAmountPaid => $"₱ {AmountPaid:N2}";
        public string DisplayBalance => $"₱ {TotalDue - AmountPaid:N2}";
        public string DisplayRunningBalance => $"₱ {RunningBalance:N2}";
        public string DisplayPaidDate => PaidDate.HasValue ? PaidDate.Value.ToString("yyyy-MM-dd") : "—";
    }
}