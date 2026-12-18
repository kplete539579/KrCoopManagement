using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class UserManagementForm : Form
    {
        private readonly AdminRepository _repo = new AdminRepository();
        private TextBox txtSearch = null!;
        private DataGridView dgvUsers = null!;

        public UserManagementForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
            LoadUsers();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Staff & Role Management";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            var btnAdd = new ModernActionButton
            {
                Text = "+ Add Staff",
                Variant = ActionButtonVariant.Primary
            };
            btnAdd.Click += BtnNewUser_Click;

            var pnlHeader = UiTheme.CreateLightHeader(
                "Staff Accounts & Role Administration",
                "Create staff logins, assign cooperative roles, reset passwords & toggle status",
                btnAdd);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };
            var pnlCard = new RoundedCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 14) };

            var pnlToolbar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(0, 4, 0, 10) };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search staff username or name...", false, 300, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) => LoadUsers();

            var flpActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 2, 0, 0) };
            var btnEdit = new ModernActionButton
            {
                Text = "Edit Profile",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnEdit.Click += BtnEditUser_Click;

            var btnReset = new ModernActionButton
            {
                Text = "Reset Password",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnReset.Click += BtnResetPassword_Click;

            var btnToggle = new ModernActionButton
            {
                Text = "Toggle Active",
                Variant = ActionButtonVariant.OutlineDanger,
                ButtonSize = ActionButtonSize.Small
            };
            btnToggle.Click += BtnToggleStatus_Click;

            flpActions.Controls.AddRange(new Control[] { btnEdit, btnReset, btnToggle });
            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(flpActions);

            dgvUsers = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvUsers);
            dgvUsers.CellPainting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgvUsers.Columns[e.ColumnIndex].Name == "IsActive")
                {
                    bool active = e.Value != null && Convert.ToBoolean(e.Value);
                    UiTheme.DrawStatusPill(e, active ? "Active" : "Inactive");
                }
            };

            pnlCard.Controls.Add(dgvUsers);
            pnlCard.Controls.Add(pnlToolbar);
            dgvUsers.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
        }

        private void LoadUsers()
        {
            var dt = _repo.GetAllUsers(txtSearch.Text.Trim());
            dgvUsers.DataSource = dt;

            if (dgvUsers.Columns.Contains("UserId")) dgvUsers.Columns["UserId"]!.FillWeight = 45;
            if (dgvUsers.Columns.Contains("Username"))
            {
                dgvUsers.Columns["Username"]!.FillWeight = 90;
                dgvUsers.Columns["Username"]!.DefaultCellStyle.ForeColor = UiTheme.PrimaryBlue;
                dgvUsers.Columns["Username"]!.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            }
            if (dgvUsers.Columns.Contains("FullName")) dgvUsers.Columns["FullName"]!.FillWeight = 140;
            if (dgvUsers.Columns.Contains("Email")) dgvUsers.Columns["Email"]!.FillWeight = 130;
            if (dgvUsers.Columns.Contains("RoleName")) dgvUsers.Columns["RoleName"]!.FillWeight = 110;
            if (dgvUsers.Columns.Contains("IsActive")) { dgvUsers.Columns["IsActive"]!.HeaderText = "Status"; dgvUsers.Columns["IsActive"]!.FillWeight = 75; }
            if (dgvUsers.Columns.Contains("RoleId")) dgvUsers.Columns["RoleId"]!.Visible = false;
        }

        private void BtnNewUser_Click(object? sender, EventArgs e)
        {
            using var dlg = new UserDialogForm();
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _repo.CreateUser(dlg.Username, dlg.RawPassword, dlg.FullName, dlg.Email, dlg.RoleId);
                LoadUsers();
            }
        }

        private void BtnEditUser_Click(object? sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null) return;
            int userId = Convert.ToInt32(dgvUsers.CurrentRow.Cells["UserId"].Value);
            using var dlg = new UserDialogForm(userId);
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                _repo.UpdateUser(userId, dlg.FullName, dlg.Email, dlg.RoleId, dlg.IsActive);
                LoadUsers();
            }
        }

        private void BtnResetPassword_Click(object? sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null) return;
            int userId = Convert.ToInt32(dgvUsers.CurrentRow.Cells["UserId"].Value);
            string username = dgvUsers.CurrentRow.Cells["Username"].Value?.ToString() ?? "";
            string newPass = Microsoft.VisualBasic.Interaction.InputBox($"New password for '{username}':", "Reset Password", "Coop2026!");
            if (!string.IsNullOrWhiteSpace(newPass))
            {
                _repo.ResetPassword(userId, newPass);
                MessageBox.Show("Password reset successfully!", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void BtnToggleStatus_Click(object? sender, EventArgs e)
        {
            if (dgvUsers.CurrentRow == null) return;
            int userId = Convert.ToInt32(dgvUsers.CurrentRow.Cells["UserId"].Value);
            string fullName = dgvUsers.CurrentRow.Cells["FullName"].Value?.ToString() ?? "";
            string email = dgvUsers.CurrentRow.Cells["Email"].Value?.ToString() ?? "";
            int roleId = Convert.ToInt32(dgvUsers.CurrentRow.Cells["RoleId"].Value);
            bool active = Convert.ToBoolean(dgvUsers.CurrentRow.Cells["IsActive"].Value);

            _repo.UpdateUser(userId, fullName, email, roleId, !active);
            LoadUsers();
        }
    }
}