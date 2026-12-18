using System.Data;
using KrCoop.Data;

namespace KrCoop.Controllers
{
    public class AdminController
    {
        private readonly AdminRepository _repo = new();

        public DataTable GetAllUsers(string search = "")
            => _repo.GetAllUsers(search);

        public void CreateUser(string username, string rawPassword, string fullName, string email, int roleId)
            => _repo.CreateUser(username, rawPassword, fullName, email, roleId);

        public void UpdateUser(int userId, string fullName, string email, int roleId, bool isActive)
            => _repo.UpdateUser(userId, fullName, email, roleId, isActive);

        public void ResetPassword(int userId, string newRawPassword)
            => _repo.ResetPassword(userId, newRawPassword);

        public DataTable GetAuditLogs(string search = "", string moduleFilter = "All")
            => _repo.GetAuditLogs(search, moduleFilter);

        public void BackupDatabase(string destinationFilePath)
            => _repo.BackupDatabase(destinationFilePath);

        public DataTable GetSystemSettings()
            => _repo.GetSystemSettings();

        public void UpdateSystemSetting(string key, string value)
            => _repo.UpdateSystemSetting(key, value);

        public DataTable GetErrorLogs()
            => _repo.GetErrorLogs();

        public void RunDailyAutoBackupIfDue()
            => _repo.RunDailyAutoBackupIfDue();
    }
}
