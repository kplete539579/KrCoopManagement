using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class BackupRestoreForm : Form
    {
        private readonly AdminRepository _repo = new AdminRepository();
        private TextBox txtLog = null!;

        public BackupRestoreForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Database Backup & Maintenance";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            var btnBackup = new ModernActionButton
            {
                Text = "Create .BAK Snapshot",
                Variant = ActionButtonVariant.Primary
            };
            btnBackup.Click += BtnBackup_Click;

            var pnlHeader = UiTheme.CreateLightHeader(
                "Database Backup & Disaster Recovery",
                $"Create verified SQL Server .bak backups of {Db.DatabaseName}",
                btnBackup);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };
            var pnlCard = new RoundedCardPanel { Dock = DockStyle.Fill, Padding = new Padding(20) };

            var lblTitle = new Label
            {
                Text = "Backup Execution Console",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Top,
                Height = 30
            };

            txtLog = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BorderStyle = BorderStyle.None,
                BackColor = UiTheme.InputBg,
                ForeColor = UiTheme.TextDark,
                Font = new Font("Consolas", 9.5f),
                Text = $"[{DateTime.Now:HH:mm:ss}] Ready. Target Server: {Db.ServerName} | Database: {Db.DatabaseName}\r\n"
            };

            pnlCard.Controls.Add(txtLog);
            pnlCard.Controls.Add(lblTitle);
            txtLog.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
        }

        private void BtnBackup_Click(object? sender, EventArgs e)
        {
            using var sfd = new SaveFileDialog
            {
                Filter = "SQL Backup (*.bak)|*.bak",
                FileName = $"KrCoopDB_{DateTime.Now:yyyyMMdd_HHmm}.bak"
            };

            if (sfd.ShowDialog() == DialogResult.OK)
            {
                try
                {
                    txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] Starting full backup to {sfd.FileName}...\r\n");
                    _repo.BackupDatabase(sfd.FileName);
                    long kb = new FileInfo(sfd.FileName).Length / 1024;
                    txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] SUCCESS! Backup completed ({kb:N0} KB).\r\n");
                    MessageBox.Show("Database backup completed successfully!", "Backup Verified", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    txtLog.AppendText($"[{DateTime.Now:HH:mm:ss}] ERROR: {ex.Message}\r\n");
                    MessageBox.Show($"Backup failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}