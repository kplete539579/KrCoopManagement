using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class ConnectionTestForm : Form
    {
        // UI Controls
        private Label lblHeader = null!;
        private Label lblDescription = null!;
        private Label lblServer = null!;
        private TextBox txtServer = null!;
        private Label lblDatabase = null!;
        private TextBox txtDatabase = null!;
        private ModernActionButton btnTest = null!;
        private Panel pnlStatus = null!;
        private Label lblStatusIcon = null!;
        private Label lblStatusText = null!;
        private Label lblNotice = null!;

        public ConnectionTestForm()
        {
            InitializeComponent();
            BuildUi();
        }

        /// <summary>
        /// Builds the user interface programmatically.
        /// </summary>
        private void BuildUi()
        {
            this.Text = "Kr Coop - Phase 1: KrCoopDB Connection Verification";
            this.Size = new Size(580, 480);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Header Banner
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.FromArgb(24, 76, 120) // Deep Navy Blue
            };

            lblHeader = new Label
            {
                Text = "Kr Coop ERP System",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 12),
                AutoSize = true
            };

            lblDescription = new Label
            {
                Text = "Phase 1: KrCoopDB Database Verification Diagnostic",
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                ForeColor = Color.FromArgb(210, 230, 250),
                Location = new Point(22, 38),
                AutoSize = true
            };

            headerPanel.Controls.Add(lblHeader);
            headerPanel.Controls.Add(lblDescription);
            this.Controls.Add(headerPanel);

            // Server Label & TextBox
            lblServer = new Label
            {
                Text = "SQL Server Instance:",
                Location = new Point(30, 95),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 50, 50)
            };
            this.Controls.Add(lblServer);

            txtServer = new TextBox
            {
                Text = Db.ServerName,
                Location = new Point(30, 120),
                Width = 500,
                Height = 28
            };
            this.Controls.Add(txtServer);

            // Database Label & TextBox
            lblDatabase = new Label
            {
                Text = "Target Database Name:",
                Location = new Point(30, 160),
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 50, 50)
            };
            this.Controls.Add(lblDatabase);

            txtDatabase = new TextBox
            {
                Text = "KrCoopDB",
                Location = new Point(30, 185),
                Width = 500,
                Height = 28
            };
            this.Controls.Add(txtDatabase);

            // Test Connection Button
            btnTest = new ModernActionButton
            {
                Text = "Verify KrCoopDB Connection",
                Variant = ActionButtonVariant.Primary,
                AutoSizeWidth = false,
                Location = new Point(30, 230),
                Width = 500,
                Height = 44
            };
            btnTest.Click += BtnTest_Click;
            this.Controls.Add(btnTest);

            // Status Result Panel
            pnlStatus = new Panel
            {
                Location = new Point(30, 285),
                Width = 500,
                Height = 75,
                BorderStyle = BorderStyle.FixedSingle,
                Visible = false
            };

            lblStatusIcon = new Label
            {
                Location = new Point(10, 15),
                Size = new Size(24, 24),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            };
            pnlStatus.Controls.Add(lblStatusIcon);

            lblStatusText = new Label
            {
                Location = new Point(40, 10),
                Size = new Size(445, 55),
                Font = new Font("Segoe UI", 9f, FontStyle.Regular)
            };
            pnlStatus.Controls.Add(lblStatusText);

            this.Controls.Add(pnlStatus);

            // Helper notice
            lblNotice = new Label
            {
                Text = "Tip: Make sure you executed KrCoop_Schema.sql in SSMS before testing.",
                Location = new Point(30, 375),
                Size = new Size(500, 40),
                ForeColor = Color.FromArgb(120, 120, 120),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic)
            };
            this.Controls.Add(lblNotice);
        }

        private void BtnTest_Click(object? sender, EventArgs e)
        {
            btnTest.Enabled = false;
            btnTest.Text = "Testing KrCoopDB Connection...";
            this.Cursor = Cursors.WaitCursor;

            Db.ServerName = txtServer.Text.Trim();
            Db.DatabaseName = txtDatabase.Text.Trim();

            string connectionString = Db.GetConnectionString();
            bool isSuccess = Db.TestConnection(connectionString, out string error);

            pnlStatus.Visible = true;
            if (isSuccess)
            {
                pnlStatus.BackColor = Color.FromArgb(232, 245, 233);
                lblStatusIcon.ForeColor = Color.FromArgb(46, 125, 50);
                lblStatusIcon.Text = "✔";
                lblStatusText.ForeColor = Color.FromArgb(27, 94, 32);
                lblStatusText.Text = "Success! Connected to KrCoopDB.\nAll tables, relationships, constraints, and seed accounts are ready.\nYou can now proceed to Phase 2 (Authentication & Navigation).";
            }
            else
            {
                pnlStatus.BackColor = Color.FromArgb(255, 235, 238);
                lblStatusIcon.ForeColor = Color.FromArgb(198, 40, 40);
                lblStatusIcon.Text = "✖";
                lblStatusText.ForeColor = Color.FromArgb(183, 28, 28);
                lblStatusText.Text = $"Connection to KrCoopDB Failed:\n{error}\nEnsure the schema script was executed in SSMS.";
            }

            btnTest.Enabled = true;
            btnTest.Text = "Verify KrCoopDB Connection";
            this.Cursor = Cursors.Default;
        }
    }
}