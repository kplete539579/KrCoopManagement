using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class ContributionDialogForm : Form
    {
        private readonly ContributionAccount _account;

        public decimal PostedAmount { get; private set; }
        public string? Remarks { get; private set; }
        public string PaymentMode { get; private set; } = "Cash";
        public bool IsConfirmed { get; private set; }

        // UI Controls
        private Label lblHeader = null!;
        private Label lblMemberInfo = null!;
        private Label lblCurrentCapital = null!;

        private Label lblAmount = null!;
        private NumericUpDown nudAmount = null!;

        private Label lblPaymentMode = null!;
        private ComboBox cboPaymentMode = null!;

        private Label lblRemarks = null!;
        private TextBox txtRemarks = null!;

        private Panel pnlPreview = null!;
        private Label lblPreviewTitle = null!;
        private Label lblPreviewCalculation = null!;

        private ModernActionButton btnPost = null!;
        private ModernActionButton btnCancel = null!;

        public ContributionDialogForm(ContributionAccount account)
        {
            _account = account ?? throw new ArgumentNullException(nameof(account));
            try { InitializeComponent(); } catch { }
            BuildUi();
            UpdatePreview();
        }

        private void BuildUi()
        {
            this.Text = "Post Share Capital Contribution";
            this.Size = new Size(520, 520);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            // Header Banner
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 80,
                BackColor = Color.FromArgb(20, 82, 40) // Forest green theme for capital equity
            };

            lblHeader = new Label
            {
                Text = "📈 Member Share Capital Deposit",
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                AutoSize = true
            };

            lblMemberInfo = new Label
            {
                Text = $"Member: {_account.FullName} ({_account.MemberNo}) | Acc: {_account.AccountNumber}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(220, 245, 230),
                Location = new Point(22, 44),
                AutoSize = true
            };

            pnlTop.Controls.AddRange(new Control[] { lblHeader, lblMemberInfo });

            // Form Controls Container
            var pnlBody = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24)
            };

            int y = 14;

            // Current Capital Display
            lblCurrentCapital = new Label
            {
                Text = $"Current Total Share Capital: ₱ {_account.TotalContributed:N2}",
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(24, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblCurrentCapital);
            y += 38;

            // Amount
            lblAmount = new Label
            {
                Text = "Contribution Amount (PHP ₱): *",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(24, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblAmount);
            y += 24;

            nudAmount = new NumericUpDown
            {
                Location = new Point(24, y),
                Size = new Size(450, 32),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 0.00m,
                Maximum = 10000000.00m,
                Value = 1000.00m
            };
            nudAmount.ValueChanged += (s, e) => UpdatePreview();
            nudAmount.KeyUp += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(nudAmount);
            y += 44;

            // Payment Mode
            lblPaymentMode = new Label
            {
                Text = "Payment Mode:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(24, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblPaymentMode);
            y += 24;

            cboPaymentMode = new ComboBox
            {
                Location = new Point(24, y),
                Size = new Size(450, 28),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cboPaymentMode.Items.AddRange(new object[] { "Cash", "Check / Cheque", "Bank Transfer / GCash" });
            cboPaymentMode.SelectedIndex = 0;
            pnlBody.Controls.Add(cboPaymentMode);
            y += 42;

            // Remarks
            lblRemarks = new Label
            {
                Text = "Official Receipt Remarks / Notes:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(24, y),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblRemarks);
            y += 24;

            txtRemarks = new TextBox
            {
                Location = new Point(24, y),
                Size = new Size(450, 26),
                Font = new Font("Segoe UI", 10),
                Text = "Monthly Share Capital Contribution"
            };
            pnlBody.Controls.Add(txtRemarks);
            y += 42;

            // Calculation Preview Card
            pnlPreview = new Panel
            {
                Location = new Point(24, y),
                Size = new Size(450, 56),
                BackColor = Color.FromArgb(240, 253, 244),
                BorderStyle = BorderStyle.FixedSingle
            };

            lblPreviewTitle = new Label
            {
                Text = "PROJECTED NEW SHARE CAPITAL",
                Font = new Font("Segoe UI", 7.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 101, 52),
                Location = new Point(12, 6),
                AutoSize = true
            };

            lblPreviewCalculation = new Label
            {
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = Color.FromArgb(21, 128, 61),
                Location = new Point(12, 26),
                AutoSize = true
            };

            pnlPreview.Controls.AddRange(new Control[] { lblPreviewTitle, lblPreviewCalculation });
            pnlBody.Controls.Add(pnlPreview);
            y += 70;

            // Footer Buttons
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = UiTheme.CanvasBg, Padding = new Padding(16, 10, 16, 8) };
            var flpBottom = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnCancel.Click += (s, e) => this.Close();

            btnPost = new ModernActionButton { Text = "Post & Issue OR", Variant = ActionButtonVariant.Primary };
            btnPost.Click += BtnPost_Click;

            flpBottom.Controls.AddRange(new Control[] { btnCancel, btnPost });
            pnlBottom.Controls.Add(flpBottom);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);

            pnlBody.BringToFront();
        }

        private void UpdatePreview()
        {
            decimal amount = nudAmount.Value;
            decimal newTotal = _account.TotalContributed + amount;

            if (amount <= 0)
            {
                lblPreviewCalculation.Text = "Enter an amount greater than ₱0.00";
                lblPreviewCalculation.ForeColor = Color.FromArgb(220, 38, 38);
                btnPost.Enabled = false;
            }
            else
            {
                lblPreviewCalculation.Text = $"₱ {newTotal:N2}  (+₱ {amount:N2})";
                lblPreviewCalculation.ForeColor = Color.FromArgb(21, 128, 61);
                btnPost.Enabled = true;
            }
        }

        private void BtnPost_Click(object? sender, EventArgs e)
        {
            if (nudAmount.Value <= 0)
            {
                MessageBox.Show("Please enter an amount greater than ₱0.00.", "Invalid Amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"Post Share Capital Contribution of ₱ {nudAmount.Value:N2} for {_account.FullName}?\n\n" +
                $"Payment Mode: {cboPaymentMode.SelectedItem}\n" +
                $"This will generate an official receipt.",
                "Confirm Share Capital Deposit",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm == DialogResult.Yes)
            {
                PostedAmount = nudAmount.Value;
                PaymentMode = cboPaymentMode.SelectedItem?.ToString() ?? "Cash";
                Remarks = $"[{PaymentMode}] {txtRemarks.Text.Trim()}";
                IsConfirmed = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }
    }
}