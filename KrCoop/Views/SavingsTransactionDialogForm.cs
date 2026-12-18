using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class SavingsTransactionDialogForm : Form
    {
        private readonly SavingsAccount _account;
        private readonly SavingsRepository _repo = new SavingsRepository();

        // UI Controls
        private Panel pnlBanner = null!;
        private Label lblHeader = null!;
        private Label lblAccountInfo = null!;

        private Label lblCurrentBalTitle = null!;
        private Label lblCurrentBalValue = null!;

        private Label lblTypeTitle = null!;
        private RadioButton rbDeposit = null!;
        private RadioButton rbWithdrawal = null!;

        private Label lblAmountTitle = null!;
        private NumericUpDown numAmount = null!;

        private Panel pnlProjected = null!;
        private Label lblProjectedTitle = null!;
        private Label lblProjectedValue = null!;

        private Label lblRemarksTitle = null!;
        private TextBox txtRemarks = null!;

        private ModernActionButton btnSubmit = null!;
        private ModernActionButton btnCancel = null!;

        public bool IsTransactionPosted { get; private set; } = false;

        public SavingsTransactionDialogForm(SavingsAccount account, string defaultType = "Deposit")
        {
            _account = account;
            try { InitializeComponent(); } catch { }
            BuildUi(defaultType);
            UpdateLivePreview();
        }

        private void BuildUi(string defaultType)
        {
            this.Text = "Post Savings Transaction";
            this.Size = new Size(540, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.FromArgb(248, 250, 252);
            this.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Banner
            pnlBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 65,
                BackColor = Color.FromArgb(20, 60, 95)
            };

            lblHeader = new Label
            {
                Text = "Savings Transaction Entry",
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 12),
                AutoSize = true
            };

            lblAccountInfo = new Label
            {
                Text = $"Account: {_account.AccountNumber} | Member: {_account.MemberName} ({_account.MemberNo})",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(215, 235, 255),
                Location = new Point(22, 38),
                AutoSize = true
            };

            pnlBanner.Controls.Add(lblHeader);
            pnlBanner.Controls.Add(lblAccountInfo);
            this.Controls.Add(pnlBanner);

            // Current Balance Box
            var pnlCurBal = new Panel
            {
                Location = new Point(35, 80),
                Size = new Size(450, 60),
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };

            lblCurrentBalTitle = new Label
            {
                Text = "CURRENT AVAILABLE BALANCE",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(120, 130, 140),
                Location = new Point(15, 8),
                AutoSize = true
            };

            lblCurrentBalValue = new Label
            {
                Text = $"₱ {_account.Balance:N2}",
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                ForeColor = Color.FromArgb(20, 60, 95),
                Location = new Point(13, 25),
                AutoSize = true
            };

            pnlCurBal.Controls.Add(lblCurrentBalTitle);
            pnlCurBal.Controls.Add(lblCurrentBalValue);
            this.Controls.Add(pnlCurBal);

            // Transaction Type (Radio Buttons)
            lblTypeTitle = new Label
            {
                Text = "Select Transaction Type *:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 60, 70),
                Location = new Point(35, 155),
                AutoSize = true
            };
            this.Controls.Add(lblTypeTitle);

            rbDeposit = new RadioButton
            {
                Text = "Deposit (Add to Balance)",
                Location = new Point(45, 182),
                AutoSize = true,
                Checked = (defaultType == "Deposit"),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(46, 125, 50),
                Cursor = Cursors.Hand
            };
            rbDeposit.CheckedChanged += (s, e) => UpdateLivePreview();
            this.Controls.Add(rbDeposit);

            rbWithdrawal = new RadioButton
            {
                Text = "Withdrawal (Deduct from Balance)",
                Location = new Point(255, 182),
                AutoSize = true,
                Checked = (defaultType == "Withdrawal"),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(198, 40, 40),
                Cursor = Cursors.Hand
            };
            rbWithdrawal.CheckedChanged += (s, e) => UpdateLivePreview();
            this.Controls.Add(rbWithdrawal);

            // Amount Input
            lblAmountTitle = new Label
            {
                Text = "Transaction Amount (₱) *:",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(50, 60, 70),
                Location = new Point(35, 225),
                AutoSize = true
            };
            this.Controls.Add(lblAmountTitle);

            numAmount = new NumericUpDown
            {
                Location = new Point(35, 250),
                Width = 450,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Maximum = 10000000m,
                Value = 500.00m
            };
            numAmount.ValueChanged += (s, e) => UpdateLivePreview();
            numAmount.KeyUp += (s, e) => UpdateLivePreview();
            this.Controls.Add(numAmount);

            // Live Projected Balance Preview Panel
            pnlProjected = new Panel
            {
                Location = new Point(35, 300),
                Size = new Size(450, 50),
                BackColor = Color.FromArgb(235, 245, 235),
                BorderStyle = BorderStyle.FixedSingle
            };

            lblProjectedTitle = new Label
            {
                Text = "PROJECTED BALANCE AFTER TRANSACTION:",
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                ForeColor = Color.FromArgb(90, 100, 110),
                Location = new Point(12, 6),
                AutoSize = true
            };

            lblProjectedValue = new Label
            {
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                ForeColor = Color.FromArgb(46, 125, 50),
                Location = new Point(12, 22),
                AutoSize = true
            };

            pnlProjected.Controls.Add(lblProjectedTitle);
            pnlProjected.Controls.Add(lblProjectedValue);
            this.Controls.Add(pnlProjected);

            // Remarks
            lblRemarksTitle = new Label
            {
                Text = "Transaction Remarks / Purpose:",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(80, 90, 100),
                Location = new Point(35, 365),
                AutoSize = true
            };
            this.Controls.Add(lblRemarksTitle);

            txtRemarks = new TextBox
            {
                Location = new Point(35, 390),
                Width = 450,
                PlaceholderText = "e.g. Regular passbook deposit, Emergency personal withdrawal"
            };
            this.Controls.Add(txtRemarks);

            // Buttons
            btnCancel = new ModernActionButton
            {
                Text = "Cancel",
                Variant = ActionButtonVariant.Ghost,
                Location = new Point(220, 448)
            };
            btnCancel.Click += (s, e) => this.Close();
            this.Controls.Add(btnCancel);

            btnSubmit = new ModernActionButton
            {
                Text = "Post Transaction",
                Variant = ActionButtonVariant.Primary,
                Location = new Point(320, 448)
            };
            btnSubmit.Click += BtnSubmit_Click;
            this.Controls.Add(btnSubmit);

            this.AcceptButton = btnSubmit;
        }

        private void UpdateLivePreview()
        {
            decimal amount = numAmount.Value;
            bool isDeposit = rbDeposit.Checked;

            if (isDeposit)
            {
                decimal projected = _account.Balance + amount;
                pnlProjected.BackColor = Color.FromArgb(235, 248, 235); // Light green
                lblProjectedValue.ForeColor = Color.FromArgb(46, 125, 50);
                lblProjectedValue.Text = $"₱ {projected:N2}  (+₱{amount:N2})";
                btnSubmit.Enabled = true;
            }
            else
            {
                decimal projected = _account.Balance - amount;
                if (projected < 0)
                {
                    pnlProjected.BackColor = Color.FromArgb(255, 235, 235); // Light red
                    lblProjectedValue.ForeColor = Color.FromArgb(198, 40, 40);
                    lblProjectedValue.Text = $"₱ {projected:N2}  (OVERDRAWN! Insufficient Funds)";
                    btnSubmit.Enabled = false; // Block button when overdrawn
                }
                else
                {
                    pnlProjected.BackColor = Color.FromArgb(240, 245, 250); // Light blue
                    lblProjectedValue.ForeColor = Color.FromArgb(20, 60, 95);
                    lblProjectedValue.Text = $"₱ {projected:N2}  (-₱{amount:N2})";
                    btnSubmit.Enabled = true;
                }
            }
        }

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            decimal amount = numAmount.Value;
            if (amount <= 0)
            {
                MessageBox.Show("Please enter an amount greater than zero.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                numAmount.Focus();
                return;
            }

            string type = rbDeposit.Checked ? "Deposit" : "Withdrawal";

            var confirm = MessageBox.Show(
                $"Please confirm savings transaction details:\n\n" +
                $"Member: {_account.MemberName}\n" +
                $"Account: {_account.AccountNumber}\n" +
                $"Transaction: {type.ToUpper()}\n" +
                $"Amount: ₱{amount:N2}\n\n" +
                "Proceed with posting to database?",
                "Confirm Savings Transaction",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm != DialogResult.Yes) return;

            btnSubmit.Enabled = false;
            btnSubmit.Text = "Processing...";
            this.Cursor = Cursors.WaitCursor;

            try
            {
                int userId = Session.CurrentUser?.UserId ?? 1;
                var result = _repo.PostTransaction(_account.SavingsAccountId, type, amount, txtRemarks.Text, userId);

                AuditLogger.Log(
                    $"SAVINGS_{type.ToUpper()}",
                    "Savings Module",
                    $"Posted {type} of ₱{amount:N2} on account {_account.AccountNumber} (Member: {_account.MemberName}). Ref: {result.ReferenceNo}. New Balance: ₱{result.NewBalance:N2}."
                );

                MessageBox.Show(
                    $"Transaction Posted Successfully!\n\n" +
                    $"Reference No: {result.ReferenceNo}\n" +
                    $"Transaction Type: {type}\n" +
                    $"Amount Transacted: ₱{amount:N2}\n" +
                    $"New Account Balance: ₱{result.NewBalance:N2}",
                    "Transaction Receipt",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                this.IsTransactionPosted = true;
                this.Close();
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "SavingsTransactionDialogForm.BtnSubmit_Click");
                MessageBox.Show(ex.Message, "Transaction Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                btnSubmit.Enabled = true;
                btnSubmit.Text = "Post Transaction";
                this.Cursor = Cursors.Default;
            }
        }
    }
}