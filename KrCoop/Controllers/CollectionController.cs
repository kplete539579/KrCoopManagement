using System;
using System.Collections.Generic;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Controllers
{
    public class CollectionController
    {
        private readonly CollectionRepository _repo = new();
        private readonly LoanRepository _loanRepo = new();

        public List<Loan> GetLoansForCollection(string search = "")
            => _repo.GetLoansForCollection(search);

        public List<LoanPayment> GetPaymentHistory(int? loanId = null, string search = "")
            => _repo.GetPaymentHistory(loanId, search);

        public (decimal TodayCollections, decimal MonthCollections, int TotalReceipts) GetSummaryStats()
            => _repo.GetSummaryStats();

        public string ProcessPayment(int loanId, decimal paymentAmount, decimal penaltyAmount, string paymentMode, int tellerUserId)
            => _repo.ProcessPayment(loanId, paymentAmount, penaltyAmount, paymentMode, tellerUserId);

        public OfficialReceiptData BuildReceiptData(LoanPayment p)
        {
            var items = new List<ReceiptLineItem>();
            if (p.PrincipalPaid > 0)
                items.Add(new ReceiptLineItem { Description = "Loan Payment — Principal", ReferenceNo = p.LoanNumber, Amount = p.PrincipalPaid });
            if (p.InterestPaid > 0)
                items.Add(new ReceiptLineItem { Description = "Loan Payment — Interest", ReferenceNo = p.LoanNumber, Amount = p.InterestPaid });
            if (p.PenaltyPaid > 0)
                items.Add(new ReceiptLineItem { Description = "Loan Penalty", ReferenceNo = p.LoanNumber, Amount = p.PenaltyPaid });
            if (items.Count == 0)
                items.Add(new ReceiptLineItem { Description = "Loan Payment", ReferenceNo = p.LoanNumber, Amount = p.TotalAmountPaid });

            var loan = _loanRepo.GetById(p.LoanId);
            decimal? remaining = loan?.RemainingBalance;

            string? installmentInfo = null;
            string? nextDueDate = null;
            var schedules = _loanRepo.GetSchedule(p.LoanId);
            if (schedules.Count > 0)
            {
                int paidCount = schedules.FindAll(s => s.Status == "Paid").Count;
                int totalCount = loan != null ? Math.Max(schedules.Count, loan.TermMonths) : schedules.Count;
                installmentInfo = $"{paidCount} of {totalCount}";

                var nextUnpaid = schedules.Find(s => s.Status != "Paid");
                nextDueDate = nextUnpaid != null ? nextUnpaid.DueDate.ToString("MMM dd, yyyy") : "Fully Paid";
            }

            string tellerName = string.IsNullOrWhiteSpace(p.TellerName)
                ? (Session.CurrentUser?.FullName ?? "Teller")
                : p.TellerName;
            string tellerRole = Session.CurrentUser != null && string.Equals(Session.CurrentUser.FullName, tellerName, StringComparison.OrdinalIgnoreCase)
                ? Session.CurrentUser.RoleName
                : "Authorized Cooperative Teller";

            return new OfficialReceiptData
            {
                ReceiptNumber = p.OfficialReceiptNo,
                TransactionDate = p.PaymentDate,
                MemberName = UiTheme.ToTitleCase(p.MemberFullName),
                MemberNo = p.MemberNo,
                Items = items,
                TotalAmount = p.TotalAmountPaid,
                PaymentMode = p.PaymentMode,
                RemainingLoanBalance = remaining,
                InstallmentInfo = installmentInfo,
                NextDueDate = nextDueDate,
                TellerName = tellerName,
                TellerRole = tellerRole,
                IsReprint = OfficialReceiptPdfService.IsAlreadyPrinted(p.OfficialReceiptNo)
            };
        }
    }
}
