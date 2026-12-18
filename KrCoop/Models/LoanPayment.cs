using System;

namespace KrCoop.Models
{
    public class LoanPayment
    {
        public int PaymentId { get; set; }
        public int LoanId { get; set; }
        public string OfficialReceiptNo { get; set; } = string.Empty;
        public DateTime PaymentDate { get; set; }
        public decimal TotalAmountPaid { get; set; }
        public decimal PrincipalPaid { get; set; }
        public decimal InterestPaid { get; set; }
        public decimal PenaltyPaid { get; set; }
        public string PaymentMode { get; set; } = "Cash";
        public int ReceivedBy { get; set; }

        // Joined Information
        public string LoanNumber { get; set; } = string.Empty;
        public string MemberNo { get; set; } = string.Empty;
        public string MemberFullName { get; set; } = string.Empty;
        public string TellerName { get; set; } = string.Empty;

        // Formatted Display
        public string DisplayDate => PaymentDate.ToString("yyyy-MM-dd hh:mm tt");
        public string DisplayTotal => $"₱ {TotalAmountPaid:N2}";
        public string DisplayPrincipal => $"₱ {PrincipalPaid:N2}";
        public string DisplayInterest => $"₱ {InterestPaid:N2}";
        public string DisplayPenalty => $"₱ {PenaltyPaid:N2}";
    }
}