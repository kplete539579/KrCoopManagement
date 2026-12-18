using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class UserDialogForm : Form
    {
        public int? UserId { get; private set; }
        public string Username => txtUsername.Text.Trim();
        public string RawPassword => txtPassword.Text;
        public string FullName => txtFullName.Text.Trim();
        public string Email => txtEmail.Text.Trim();
        public int RoleId => cboRole.SelectedIndex + 1; // Roles 1 to 5
        public bool IsActive => chkActive.Checked;

        private TextBox txtUsername = null!;
        private TextBox txtPassword = null!;
        private TextBox txtFullName = null!;
        private TextBox txtEmail = null!;
        private ComboBox cboRole = null!;
        private CheckBox chkActive = null!;
        private ModernActionButton btnSave = null!;
        private ModernActionButton btnCancel = null!;

        public UserDialogForm(int? userId = null, string username = "", string fullName = "", string email = "", int roleId = 5, bool isActive = true)
        {
            UserId = userId;
            try { InitializeComponent(); } catch { }
            BuildUi();

            // Populate existing if edit mode
            if (UserId.HasValue)
            {
                this.Text = "Edit Staff Account";
                txtUsername.Text = username;
                txtUsername.ReadOnly = true;
                txtUsername.BackColor = Color.FromArgb(241, 245, 249);
                txtFullName.Text = fullName;
                txtEmail.Text = email;
                cboRole.SelectedIndex = Math.Max(0, roleId - 1);
                chkActive.Checked = isActive;
                txtPassword.Enabled = false;
                txtPassword.PlaceholderText = "(Password unchanged — use Reset Password)";
            }
        }

        private void BuildUi()
        {
            this.Size = new Size(480, 540);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 65, BackColor = Color.FromArgb(30, 41, 59) };
            pnlTop.Controls.Add(new Label
            {
                Text = UserId.HasValue ? "✏ Edit User Account" : "👤 Create Staff User Account",
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 18),
                AutoSize = true
            });

            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24), AutoScroll = true };
            int y = 14;

            AddLabel(pnlBody, "Username: *", ref y);
            txtUsername = new TextBox { Location = new Point(24, y), Width = 410, Font = new Font("Segoe UI", 10) };
            pnlBody.Controls.Add(txtUsername);
            y += 34;

            AddLabel(pnlBody, "Password: *", ref y);
            txtPassword = new TextBox { Location = new Point(24, y), Width = 410, Font = new Font("Segoe UI", 10), UseSystemPasswordChar = true };
            pnlBody.Controls.Add(txtPassword);
            y += 34;

            AddLabel(pnlBody, "Full Name: *", ref y);
            txtFullName = new TextBox { Location = new Point(24, y), Width = 410, Font = new Font("Segoe UI", 10) };
            pnlBody.Controls.Add(txtFullName);
            y += 34;

            AddLabel(pnlBody, "Email Address:", ref y);
            txtEmail = new TextBox { Location = new Point(24, y), Width = 410, Font = new Font("Segoe UI", 10) };
            pnlBody.Controls.Add(txtEmail);
            y += 34;

            AddLabel(pnlBody, "System Role: *", ref y);
            cboRole = new ComboBox { Location = new Point(24, y), Width = 410, Font = new Font("Segoe UI", 10), DropDownStyle = ComboBoxStyle.DropDownList };
            cboRole.Items.AddRange(new object[] {
                "1 - Super Admin (Programmer)",
                "2 - Admin (Board Owner)",
                "3 - Cooperative Manager",
                "4 - Loan Officer",
                "5 - Accountant / Teller"
            });
            cboRole.SelectedIndex = 4;
            pnlBody.Controls.Add(cboRole);
            y += 38;

            chkActive = new CheckBox
            {
                Text = "Account is Active (permitted to log in)",
                Location = new Point(24, y + 4),
                AutoSize = true,
                MinimumSize = new Size(0, 28),
                Padding = new Padding(0, 4, 0, 8),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Checked = true
            };
            pnlBody.Controls.Add(chkActive);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = UiTheme.CanvasBg, Padding = new Padding(16, 10, 16, 8) };
            var flpBottom = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnCancel.Click += (s, e) => this.Close();

            btnSave = new ModernActionButton { Text = "Save Account", Variant = ActionButtonVariant.Primary };
            btnSave.Click += BtnSave_Click;

            flpBottom.Controls.AddRange(new Control[] { btnCancel, btnSave });
            pnlBottom.Controls.Add(flpBottom);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
            pnlBody.BringToFront();
        }

        private void AddLabel(Panel parent, string text, ref int y)
        {
            parent.Controls.Add(new Label { Text = text, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = Color.FromArgb(71, 85, 105), Location = new Point(24, y), AutoSize = true });
            y += 20;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtUsername.Text) || string.IsNullOrWhiteSpace(txtFullName.Text))
            {
                MessageBox.Show("Username and Full Name are required.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (!UserId.HasValue && string.IsNullOrWhiteSpace(txtPassword.Text))
            {
                MessageBox.Show("Password is required for new accounts.", "Validation Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}