using System;
using System.Windows.Forms;
using KrCoop.Forms;
using KrCoop.Helpers;
using QuestPDF.Infrastructure;

namespace KrCoop
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            QuestPDF.Settings.License = LicenseType.Community;
            QuestPDF.Settings.UseSystemFonts = true;

            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                MessageBox.Show(
                    $"A fatal error occurred:\n{e.ExceptionObject}",
                    "Kr Coop - Fatal Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
            };

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Loop: show Login -> Main -> Login -> Main (for user switching)
            while (true)
            {
                // Show Login form and wait
                var loginForm = new LoginForm();
                var loginResult = loginForm.ShowDialog();
                loginForm.Dispose();

                // If user closed the login form without logging in, exit app
                if (loginResult != DialogResult.OK || Session.CurrentUser == null)
                    break;

                // Show Main form for the logged-in user
                var mainForm = new MainForm();
                mainForm.ShowDialog();
                mainForm.Dispose();

                // If session was cleared (logout), loop back to show Login again
                // If session still has a user (normal window close), exit app
                if (Session.CurrentUser != null)
                    break;

                // Session was cleared = user logged out = loop again
            }
        }
    }
}