using System;
using System.Collections.Generic;

namespace KrCoop.Models
{
    public class ReceiptLineItem
    {
        public string Description { get; set; } = string.Empty;
        public string ReferenceNo { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class OfficialReceiptData
    {
        public string ReceiptNumber { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; }
        public string MemberName { get; set; } = string.Empty;
        public string MemberNo { get; set; } = string.Empty;
        public List<ReceiptLineItem> Items { get; set; } = new();
        public decimal TotalAmount { get; set; }
        public string PaymentMode { get; set; } = "Cash";
        public decimal? RemainingLoanBalance { get; set; }
        public string? InstallmentInfo { get; set; }
        public string? NextDueDate { get; set; }
        public string TellerName { get; set; } = string.Empty;
        public string? TellerRole { get; set; }
        public bool IsReprint { get; set; }
    }
}
