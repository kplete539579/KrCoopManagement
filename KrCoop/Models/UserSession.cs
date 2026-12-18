using System;

namespace KrCoop.Models
{
    /// <summary>
    /// Represents the currently authenticated user in the cooperative system.
    /// Kept in memory during the application lifecycle.
    /// </summary>
    public class UserSession
    {
        public int UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public int RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public DateTime LoginTime { get; set; } = DateTime.Now;
    }
}