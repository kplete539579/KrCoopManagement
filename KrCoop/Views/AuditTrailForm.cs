using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class AuditTrailForm : Form
    {
        private readonly AdminRepository _repo = new AdminRepository();
        private TextBox txtSearch = null!;
        private ComboBox cboModule = null!;
        private DataGridView dgvLogs = null!;

        public AuditTrailForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
            LoadAuditLogs();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Security Audit Trail";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            var btnRefresh = new ModernActionButton
            {
                Text = "↻ Refresh",
                Variant = ActionButtonVariant.Secondary
            };
            btnRefresh.Click += (s, e) => LoadAuditLogs();

            var pnlHeader = UiTheme.CreateLightHeader(
                "Security & Financial Audit Trail",
                "Immutable chronological log of user logins, loan decisions & cashier postings",
                btnRefresh);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };
            var pnlCard = new RoundedCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 14) };

            var pnlToolbar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(0, 4, 0, 10) };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search user, action, or details...", false, 320, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) => LoadAuditLogs();

            cboModule = new ComboBox { Dock = DockStyle.Right, Width = 180, DropDownStyle = ComboBoxStyle.DropDownList, Font = new Font("Segoe UI", 9.5f) };
            cboModule.Items.AddRange(new object[] { "All", "Authentication", "Member Registry", "Savings", "Share Capital", "Loans", "Collections", "Administration" });
            cboModule.SelectedIndex = 0;
            cboModule.SelectedIndexChanged += (s, e) => LoadAuditLogs();

            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(cboModule);

            dgvLogs = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvLogs);

            pnlCard.Controls.Add(dgvLogs);
            pnlCard.Controls.Add(pnlToolbar);
            dgvLogs.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
        }

        private void LoadAuditLogs()
        {
            var dt = _repo.GetAuditLogs(txtSearch.Text.Trim(), cboModule.SelectedItem?.ToString() ?? "All");
            dgvLogs.DataSource = dt;
        }
    }
}