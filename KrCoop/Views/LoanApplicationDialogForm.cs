using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class LoanApplicationDialogForm : Form
    {
        public Loan? ResultLoan { get; private set; }
        public bool IsConfirmed { get; private set; }

        private List<Member> _members = new();

        // UI
        private ComboBox cboMember = null!;
        private ComboBox cboLoanType = null!;
        private NumericUpDown nudPrincipal = null!;
        private NumericUpDown nudRate = null!;
        private ComboBox cboTerm = null!;
        private Panel pnlPreview = null!;
        private Label lblPreviewMonthly = null!;
        private Label lblPreviewInterest = null!;
        private Label lblPreviewTotal = null!;
        private ModernActionButton btnSubmit = null!;
        private ModernActionButton btnCancel = null!;

        public LoanApplicationDialogForm()
        {
            try { InitializeComponent(); } catch { }
            BuildUi();
            LoadMembers();
        }

        private void BuildUi()
        {
            this.Text = "New Loan Application";
            this.Size = new Size(560, 620);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = Color.White;

            // Header
            var pnlTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 72,
                BackColor = Color.FromArgb(30, 64, 175)
            };
            pnlTop.Controls.Add(new Label
            {
                Text = "📋 New Loan Application",
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(20, 14),
                AutoSize = true
            });
            pnlTop.Controls.Add(new Label
            {
                Text = "Fill in the loan details below. Amortization is computed automatically (Flat Rate).",
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(199, 210, 254),
                Location = new Point(22, 44),
                AutoSize = true
            });

            // Body
            var pnlBody = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24) };

            int y = 10;

            // Member Selection
            AddLabel(pnlBody, "Select Member: *", ref y);
            cboMember = new ComboBox
            {
                Location = new Point(24, y),
                Size = new Size(490, 28),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            pnlBody.Controls.Add(cboMember);
            y += 38;

            // Loan Type
            AddLabel(pnlBody, "Loan Type: *", ref y);
            cboLoanType = new ComboBox
            {
                Location = new Point(24, y),
                Size = new Size(490, 28),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cboLoanType.Items.AddRange(new object[] { "Regular", "Emergency", "Educational", "Livelihood", "Housing" });
            cboLoanType.SelectedIndex = 0;
            pnlBody.Controls.Add(cboLoanType);
            y += 38;

            // Principal Amount
            AddLabel(pnlBody, "Principal Amount (₱): *", ref y);
            nudPrincipal = new NumericUpDown
            {
                Location = new Point(24, y),
                Size = new Size(490, 30),
                Font = new Font("Segoe UI", 11, FontStyle.Bold),
                DecimalPlaces = 2,
                ThousandsSeparator = true,
                Minimum = 1000m,
                Maximum = 5000000m,
                Value = 10000m,
                Increment = 1000m
            };
            nudPrincipal.ValueChanged += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(nudPrincipal);
            y += 44;

            // Interest Rate & Term side by side
            AddLabel(pnlBody, "Monthly Interest Rate (%): *", ref y);
            nudRate = new NumericUpDown
            {
                Location = new Point(24, y),
                Size = new Size(230, 30),
                Font = new Font("Segoe UI", 10),
                DecimalPlaces = 2,
                Minimum = 0.01m,
                Maximum = 10m,
                Value = 2.50m,
                Increment = 0.25m
            };
            nudRate.ValueChanged += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(nudRate);

            var lblTerm = new Label
            {
                Text = "Loan Term (Months): *",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(275, y - 22),
                AutoSize = true
            };
            pnlBody.Controls.Add(lblTerm);

            cboTerm = new ComboBox
            {
                Location = new Point(275, y),
                Size = new Size(239, 28),
                Font = new Font("Segoe UI", 10),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            cboTerm.Items.AddRange(new object[] { "6", "12", "18", "24", "36", "48", "60" });
            cboTerm.SelectedItem = "12";
            cboTerm.SelectedIndexChanged += (s, e) => UpdatePreview();
            pnlBody.Controls.Add(cboTerm);
            y += 48;

            // Amortization Preview
            pnlPreview = new Panel
            {
                Location = new Point(24, y),
                Size = new Size(490, 110),
                BackColor = Color.FromArgb(239, 246, 255),
                BorderStyle = BorderStyle.FixedSingle
            };

            pnlPreview.Controls.Add(new Label
            {
                Text = "AMORTIZATION PREVIEW (Flat Rate Method)",
                Font = new Font("Segoe UI", 8, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 64, 175),
                Location = new Point(12, 8),
                AutoSize = true
            });

            lblPreviewMonthly = new Label
            {
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Location = new Point(12, 30),
                AutoSize = true
            };
            lblPreviewInterest = new Label
            {
                Font = new Font("Segoe UI", 9),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(12, 56),
                AutoSize = true
            };
            lblPreviewTotal = new Label
            {
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                ForeColor = Color.FromArgb(22, 101, 52),
                Location = new Point(12, 80),
                AutoSize = true
            };

            pnlPreview.Controls.Add(lblPreviewMonthly);
            pnlPreview.Controls.Add(lblPreviewInterest);
            pnlPreview.Controls.Add(lblPreviewTotal);
            pnlBody.Controls.Add(pnlPreview);
            y += 125;

            // Footer buttons
            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 64, BackColor = UiTheme.CanvasBg, Padding = new Padding(16, 10, 16, 8) };
            var flpBottom = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnCancel.Click += (s, e) => this.Close();

            btnSubmit = new ModernActionButton { Text = "Submit Application", Variant = ActionButtonVariant.Primary };
            btnSubmit.Click += BtnSubmit_Click;

            flpBottom.Controls.AddRange(new Control[] { btnCancel, btnSubmit });
            pnlBottom.Controls.Add(flpBottom);

            this.Controls.Add(pnlBody);
            this.Controls.Add(pnlBottom);
            this.Controls.Add(pnlTop);
            pnlBody.BringToFront();

            UpdatePreview();
        }

        private void AddLabel(Panel parent, string text, ref int y)
        {
            parent.Controls.Add(new Label
            {
                Text = text,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(71, 85, 105),
                Location = new Point(24, y),
                AutoSize = true
            });
            y += 22;
        }

        private void LoadMembers()
        {
            try
            {
                _members = new LoanRepository().GetActiveMembers();
                cboMember.Items.Clear();
                foreach (var m in _members)
                    cboMember.Items.Add($"{m.MemberNo} — {m.LastName}");

                if (cboMember.Items.Count > 0)
                    cboMember.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not load members:\n{ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdatePreview()
        {
            if (cboTerm.SelectedItem == null) return;

            decimal principal = nudPrincipal.Value;
            decimal monthlyRate = nudRate.Value / 100m;
            int term = int.Parse(cboTerm.SelectedItem.ToString()!);

            decimal totalInterest = principal * monthlyRate * term;
            decimal totalPayable = principal + totalInterest;
            decimal monthlyAmort = Math.Round(totalPayable / term, 2);

            lblPreviewMonthly.Text = $"Monthly Amortization:  ₱ {monthlyAmort:N2}  × {term} installments";
            lblPreviewInterest.Text = $"Total Interest:              ₱ {totalInterest:N2}  ({nudRate.Value:N2}%/mo × {term} months)";
            lblPreviewTotal.Text = $"TOTAL PAYABLE:         ₱ {totalPayable:N2}";
        }

        private void BtnSubmit_Click(object? sender, EventArgs e)
        {
            if (cboMember.SelectedIndex < 0)
            {
                MessageBox.Show("Please select a member.", "Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var selectedMember = _members[cboMember.SelectedIndex];
            int term = int.Parse(cboTerm.SelectedItem!.ToString()!);
            decimal principal = nudPrincipal.Value;
            decimal rate = nudRate.Value;
            decimal monthlyRate = rate / 100m;
            decimal totalInterest = principal * monthlyRate * term;
            decimal totalPayable = principal + totalInterest;
            decimal monthlyAmort = Math.Round(totalPayable / term, 2);

            var confirm = MessageBox.Show(
                $"Submit loan application for {selectedMember.LastName}?\n\n" +
                $"Type:            {cboLoanType.SelectedItem}\n" +
                $"Principal:       ₱ {principal:N2}\n" +
                $"Interest Rate:   {rate:N2}% / month\n" +
                $"Term:            {term} months\n" +
                $"Monthly Amort:   ₱ {monthlyAmort:N2}\n" +
                $"Total Payable:   ₱ {totalPayable:N2}",
                "Confirm Loan Application",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (confirm == DialogResult.Yes)
            {
                ResultLoan = new Loan
                {
                    MemberId = selectedMember.MemberId,
                    LoanType = cboLoanType.SelectedItem!.ToString()!,
                    PrincipalAmount = principal,
                    InterestRate = rate,
                    TermMonths = term
                };
                IsConfirmed = true;
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
        }
    }
}