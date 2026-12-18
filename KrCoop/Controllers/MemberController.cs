using System.Collections.Generic;
using KrCoop.Data;
using KrCoop.Models;

namespace KrCoop.Controllers
{
    public class MemberController
    {
        private readonly MemberRepository _repo = new();

        public List<Member> GetMembers(string search = "", string statusFilter = "All")
            => _repo.GetAll(search, statusFilter);

        public Member? GetById(int memberId)
            => _repo.GetById(memberId);

        public int CreateMember(Member member, int createdByUserId)
            => _repo.InsertWithAccounts(member, createdByUserId);

        public void UpdateMember(Member member)
            => _repo.Update(member);

        public void ArchiveMember(int memberId)
            => _repo.Archive(memberId);

        public void ReactivateMember(int memberId)
            => _repo.Reactivate(memberId);

        public bool HasFinancialTransactions(int memberId)
            => _repo.HasFinancialTransactions(memberId);

        public void DeleteMember(int memberId)
            => _repo.DeletePermanently(memberId);
    }
}
