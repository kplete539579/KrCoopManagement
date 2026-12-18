using System;

namespace KrCoop.Models
{
    public class SavingsAccount
    {
        public int SavingsAccountId { get; set; }
        public int MemberId { get; set; }
        public string MemberNo { get; set; } = string.Empty;
        public string MemberName { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public string AccountNumber { get; set; } = string.Empty;
        public decimal Balance { get; set; } = 0.00m;
        public string Status { get; set; } = "Active"; // Active, Dormant, Closed
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}