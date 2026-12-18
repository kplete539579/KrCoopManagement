using System;

namespace KrCoop.Models
{
    public class Loan
    {
        public int LoanId { get; set; }
        public int MemberId { get; set; }
        public string LoanNumber { get; set; } = string.Empty;    // LN-YYYY-XXXX
        public string LoanType { get; set; } = "Regular";
        public decimal PrincipalAmount { get; set; }
        public decimal InterestRate { get; set; }                 // Monthly flat rate %
        public int TermMonths { get; set; }
        public decimal MonthlyAmortization { get; set; }
        public decimal TotalPayable { get; set; }
        public decimal TotalPaid { get; set; }
        public decimal RemainingBalance { get; set; }
        public string Status { get; set; } = "Pending";           // Pending, Approved, Rejected, Released, Fully Paid, Cancelled
        public DateTime ApplicationDate { get; set; }
        public DateTime? ApprovedDate { get; set; }
        public int? ApprovedBy { get; set; }
        public DateTime? ReleaseDate { get; set; }
        public string? RejectionReason { get; set; }

        // Joined display fields
        public string MemberNo { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string ApprovedByName { get; set; } = string.Empty;

        // Computed display
        public string DisplayPrincipal => $"₱ {PrincipalAmount:N2}";
        public string DisplayMonthly => $"₱ {MonthlyAmortization:N2}";
        public string DisplayTotal => $"₱ {TotalPayable:N2}";
        public string DisplayBalance => $"₱ {RemainingBalance:N2}";
        public string DisplayTotalPaid => $"₱ {TotalPaid:N2}";
        public string DisplayAppDate => ApplicationDate.ToString("yyyy-MM-dd");
        public string DisplayReleaseDate => ReleaseDate.HasValue ? ReleaseDate.Value.ToString("yyyy-MM-dd") : "—";
    }
}