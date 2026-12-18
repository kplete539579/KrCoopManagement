using System;

namespace KrCoop.Models
{
    public class Member
    {
        public int MemberId { get; set; }
        public string MemberNo { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string? MiddleName { get; set; }
        public string LastName { get; set; } = string.Empty;
        public string? Suffix { get; set; }
        public DateTime BirthDate { get; set; } = DateTime.Today.AddYears(-20);
        public string Gender { get; set; } = "Male";
        public string CivilStatus { get; set; } = "Single";
        public string ContactNo { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string Address { get; set; } = string.Empty;
        public string? Occupation { get; set; }
        public decimal MonthlyIncome { get; set; } = 0.00m;
        public string MembershipStatus { get; set; } = "Active";
        public DateTime DateJoined { get; set; } = DateTime.Today;
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int? CreatedBy { get; set; }
        public string? CreatedByName { get; set; }

        public string FullName
        {
            get
            {
                string middle = string.IsNullOrWhiteSpace(MiddleName) ? "" : $" {MiddleName[0]}.";
                string suffix = string.IsNullOrWhiteSpace(Suffix) ? "" : $" {Suffix}";
                return $"{LastName}, {FirstName}{middle}{suffix}".Trim();
            }
        }
    }
}