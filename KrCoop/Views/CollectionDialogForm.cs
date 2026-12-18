using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class CollectionDialogForm : Form
    {
        private readonly Loan _loan;

        public decimal PaymentAmount { get; private set; }
        public decimal PenaltyAmount { get; private set; }
        public string PaymentMode { get; private set; } = "Cash";
        public bool IsConfirmed { get; private set; }

        private NumericUpDown nudAmount = null!;
        private NumericUpDown nudPenalty = null!;
        private ComboBox cboPaymentMode = null!;
        private Label lblPreviewTotal = null!;
        private Label lblPreviewRemaining = null!;
        private ModernActionButton btnSubmit = null!;
        private ModernActionButton btnCancel = null!;

        public CollectionDialogForm(Loan loan)
        {
            _loan = loan ?? throw new ArgumentNullException(nameof(loan));
            try { InitializeComponent(); } catch { }
            BuildUi();
            UpdatePreview();
        }

        private void BuildUi()
        {
            this.Text = "Collect Loan Installment Payment";
            this.Size = new Size(540, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            // Top Header
            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 75, BackColor = Color.FromArgb(15, 118, 110) };
            pnlTop.Controls.Add(new Label
            {
                Text = "🧾 Receive Loan Installment Payment",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                AutoSize = true
            });
            pnlTop.Controls.Add(new Label
            {
                Text = $"Loan: {_loan.LoanNumber} | Member: {_loan.FullName} ({_loan.MemberNo})",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(204, 251, 241),
                Location = new Point(22, 44),
                AutoSize = true
            });

            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24) };
            int y = 14;

            // Current Balance
            pnlBody.Controls.Add(new Label
            {
                Text = $"Current Remaining Balance:  ₱ {_loan.RemainingBalance:N2}",
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(24, y),
                AutoSize = true
            });
            y += 28;

            pnlBody.Controls.Add(new Label
            {
                Text = $"Standard Monthly Amortization: ₱ {_loan.MonthlyAmortization:N2}",
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(24, y),
                AutoSize = true
            });
            y += 36;

            // Payment Amount
            AddLabel(pnlBody, "Payment Amount (₱): *", ref y);
            nudAmount = new NumericUpDown
            {
                Location = new Point(24, y),
                Size = new Size(470, 32),
                Font = new Font("Segoe UI", 12, FontStyle.Bold),
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 1m,
                Maximum = 10000000m,
                Value = Math.Min(_loan.MonthlyAmortization, _loan.RemainingBalance)
            };
            nudAmount.ValueChanged += (s, e) => UpdatePreview();
            nudAmount.KeyUp += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(nudAmount);
            y += 44;

            // Penalty Amount
            AddLabel(pnlBody, "Overdue Penalty / Surcharge (₱):", ref y);
            nudPenalty = new NumericUpDown
            {
                Location = new Point(24, y),
                Size = new Size(470, 28),
                Font = new Font("Segoe UI", 10.5f),
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 0m,
                Maximum = 100000m,
                Value = 0m
            };
            nudPenalty.ValueChanged += (s, e) => UpdatePreview();
            nudPenalty.KeyUp += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(nudPenalty);
            y += 44;

            // Payment Mode
            AddLabel(pnlBody, "Payment Mode: *", ref y);
            cboPaymentMode = new ComboBox
            {
                Location = new Point(24, y),
                Size = new Size(470, 28),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cboPaymentMode.Items.AddRange(new object[] { "Cash", "Check / Cheque", "Bank Transfer / GCash" });
            cboPaymentMode.SelectedIndex = 0;
            pnlBody.Controls.Add(cboPaymentMode);
            y += 48;

            // Summary Breakdown Card
            var pnlPreview = new Panel
            {
                Location = new Point(24, y),
                Size = new Size(470, 80),
                BackColor = Color.FromArgb(240, 253, 250),
                BorderStyle = BorderStyle.FixedSingle
            };

            lblPreviewTotal = new Label
            {
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 118, 110),
                Location = new Point(12, 12),
                AutoSize = true
            };
            lblPreviewRemaining = new Label
            {
                Font = new Font("Segoe UI", 9.5f),
                ForeColor = Color.FromArgb(51, 65, 85),
                Location = new Point(12, 42),
                AutoSize = true
            };
            pnlPreview.Controls.AddRange(new Control[] { lblPreviewTotal, lblPreviewRemaining });
            pnlBody.Controls.Add(pnlPreview);
            y += 95;

            // Bottom Buttons
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = UiTheme.CanvasBg, Padding = new Padding(16, 10, 16, 8) };
            var flpBottom = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnCancel.Click += (s, e) => this.Close();

            btnSubmit = new ModernActionButton { Text = "Post & Issue OR", Variant = ActionButtonVariant.Primary };
            btnSubmit.Click += BtnSubmit_Click;

            flpBottom.Controls.AddRange(new Control[] { btnCancel, btnSubmit });
            pnlBottom.Controls.Add(flpBottom);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
            pnlBody.BringToFront();
        }

        private void AddLabel(Panel parent, string text, ref int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(24, y),
                AutoSize = true
            });
            y += 22;
        }

        private void UpdatePreview()
        {
            decimal totalPaid = nudAmount.Value;
            decimal penalty = nudPenalty.Value;
            decimal appliedToLoan = Math.Max(0, totalPaid - penalty);
            decimal newBalance = Math.Max(0, _loan.RemainingBalance - appliedToLoan);

            lblPreviewTotal.Text = $"Total Payment Collected: ₱ {totalPaid:N2}";
            lblPreviewRemaining.Text = $"Applied to Loan: ₱ {appliedToLoan:N2} | New Remaining Balance: ₱ {newBalance:N2}";
        }

        private bool _submitted;

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            if (_submitted) return;

            if (nudAmount.Value <= 0)
            {
                MessageBox.Show("Please enter an amount greater than 0.", "Invalid Amount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            btnSubmit.Enabled = false;
            try
            {
                var confirm = MessageBox.Show(
                    $"Confirm payment of ₱ {nudAmount.Value:N2} for loan {_loan.LoanNumber} ({_loan.FullName})?\n\n" +
                    $"Payment Mode: {cboPaymentMode.SelectedItem}\n" +
                    $"This will generate an official receipt.",
                    "Confirm Collection",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question
                );

                if (confirm == DialogResult.Yes)
                {
                    _submitted = true;
                    PaymentAmount = nudAmount.Value;
                    PenaltyAmount = nudPenalty.Value;
                    PaymentMode = cboPaymentMode.SelectedItem?.ToString() ?? "Cash";
                    IsConfirmed = true;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    btnSubmit.Enabled = true;
                }
            }
            catch
            {
                if (!_submitted) btnSubmit.Enabled = true;
                throw;
            }
        }
    }
}