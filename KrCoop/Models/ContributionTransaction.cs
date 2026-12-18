using System;

namespace KrCoop.Models
{
    public class ContributionTransaction
    {
        public int TransactionId { get; set; }
        public int ContributionAccountId { get; set; }
        public decimal Amount { get; set; }
        public decimal TotalAfter { get; set; }
        public string OfficialReceiptNo { get; set; } = string.Empty; // Format: OR-YYYY-XXXXXX
        public string? Remarks { get; set; }
        public int TransactedBy { get; set; }
        public string TransactedByName { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; }

        public string DisplayAmount => $"₱ {Amount:N2}";
        public string DisplayTotalAfter => $"₱ {TotalAfter:N2}";
        public string DisplayDate => TransactionDate.ToString("yyyy-MM-dd hh:mm tt");
    }
}