using System;
using System.Data;
using KrCoop.Data;

namespace KrCoop.Controllers
{
    public class ReportsController
    {
        private readonly ReportsRepository _repo = new();

        public (decimal TotalSavings, decimal TotalCapital, decimal TotalLoansReleased, decimal TotalCollected, int ActiveMembers) GetExecutiveSummary()
            => _repo.GetExecutiveSummary();

        public DataTable GetStatementOfAccountsReport(string search = "")
            => _repo.GetStatementOfAccountsReport(search);

        public DataTable GetDailyCollectionsReport(DateTime fromDate, DateTime toDate)
            => _repo.GetDailyCollectionsReport(fromDate, toDate);

        public DataTable GetLoanPortfolioReport(string statusFilter = "All")
            => _repo.GetLoanPortfolioReport(statusFilter);

        public DataTable GetCapitalAndSavingsReport()
            => _repo.GetCapitalAndSavingsReport();
    }
}
