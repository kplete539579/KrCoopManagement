using System;

namespace KrCoop.Models
{
    public class SavingsTransaction
    {
        public int TransactionId { get; set; }
        public int SavingsAccountId { get; set; }
        public string TransactionType { get; set; } = "Deposit"; // Deposit, Withdrawal
        public decimal Amount { get; set; }
        public decimal BalanceAfter { get; set; }
        public string ReferenceNo { get; set; } = string.Empty;
        public string? Remarks { get; set; }
        public int TransactedBy { get; set; }
        public string TransactedByName { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; } = DateTime.Now;
    }
}