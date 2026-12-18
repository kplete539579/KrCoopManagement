using System;

namespace KrCoop.Models
{
    public class ContributionAccount
    {
        public int ContributionAccountId { get; set; }
        public int MemberId { get; set; }
        public string AccountNumber { get; set; } = string.Empty; // Format: CAP-YYYY-XXXX
        public decimal TotalContributed { get; set; }
        public DateTime CreatedAt { get; set; }

        // Joined Member Fields for UI Display
        public string MemberNo { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public string MembershipStatus { get; set; } = "Active";

        public string DisplayBalance => $"₱ {TotalContributed:N2}";
    }
}