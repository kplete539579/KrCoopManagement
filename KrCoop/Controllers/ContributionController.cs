using System.Collections.Generic;
using KrCoop.Data;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public class ContributionController
    {
        private readonly ContributionRepository _repo = new();

        public List<ContributionAccount> GetAccounts(string search = "")
            => _repo.GetAccounts(search);

        public List<ContributionTransaction> GetTransactions(int contributionAccountId)
            => _repo.GetTransactions(contributionAccountId);

        public (decimal TotalCapital, int TotalContributors, int TotalReceipts) GetSummaryStats()
            => _repo.GetSummaryStats();

        public string PostContribution(int contributionAccountId, decimal amount, string? remarks, int userId)
            => _repo.PostContribution(contributionAccountId, amount, remarks, userId);

        public void UpdateRemarks(int transactionId, string? newRemarks)
            => _repo.UpdateRemarks(transactionId, newRemarks);

        public void VoidContribution(int transactionId, string voidReason, int supervisorUserId)
            => _repo.VoidContribution(transactionId, voidReason, supervisorUserId);
    }
}
