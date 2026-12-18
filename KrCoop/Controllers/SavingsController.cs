using System.Collections.Generic;
using KrCoop.Data;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public class SavingsController
    {
        private readonly SavingsRepository _repo = new();

        public List<SavingsAccount> GetAllAccounts(string search = "", string statusFilter = "All")
            => _repo.GetAllAccounts(search, statusFilter);

        public List<SavingsTransaction> GetTransactions(int savingsAccountId)
            => _repo.GetTransactions(savingsAccountId);

        public (string ReferenceNo, decimal NewBalance) PostTransaction(
            int savingsAccountId, string transactionType, decimal amount, string remarks, int transactedByUserId)
            => _repo.PostTransaction(savingsAccountId, transactionType, amount, remarks, transactedByUserId);

        public void UpdateAccountStatus(int savingsAccountId, string newStatus)
            => _repo.UpdateAccountStatus(savingsAccountId, newStatus);
    }
}
