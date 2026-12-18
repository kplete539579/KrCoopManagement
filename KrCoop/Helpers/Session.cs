using System;
using KrCoop.Models;

namespace KrCoop.Helpers
{
    /// <summary>
    /// Global application session manager storing the active authenticated user.
    /// </summary>
    public static class Session
    {
        public static UserSession? CurrentUser { get; private set; }

        public static bool IsLoggedIn => CurrentUser != null;

        public static void Start(UserSession user)
        {
            CurrentUser = user;
        }

        public static void Clear()
        {
            CurrentUser = null;
        }

        public static void End()
        {
            Clear();
        }

        // Quick role helper checks for UI authorization
        public static bool IsSuperAdmin => CurrentUser?.RoleName == "Super Admin";
        public static bool IsAdmin => CurrentUser?.RoleName == "Admin";
        public static bool IsManager => CurrentUser?.RoleName == "Cooperative Manager";
        public static bool IsLoanOfficer => CurrentUser?.RoleName == "Loan Officer";
        public static bool IsTeller => CurrentUser?.RoleName == "Accountant / Teller";
    }
}