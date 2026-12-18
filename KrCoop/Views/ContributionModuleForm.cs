using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Forms
{
    public partial class ContributionModuleForm : Form
    {
        private readonly ContributionRepository _repo = new ContributionRepository();
        private ContributionAccount? _selectedAccount;
        private ContributionTransaction? _selectedTxn;

        private ModernActionButton btnPost = null!;
        private ModernActionButton btnPrintReceipt = null!;
        private ModernActionButton btnEditRemarks = null!;
        private ModernActionButton btnVoid = null!;
        private TextBox txtSearch = null!;
        private Label lblTotalCapitalVal = null!;
        private Label lblContributorsVal = null!;
        private Label lblReceiptsVal = null!;
        private Label lblLedgerTitle = null!;
        private DataGridView dgvAccounts = null!;
        private DataGridView dgvTransactions = null!;

        public ContributionModuleForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
            LoadAccounts();
            UpdateStats();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Share Capital Contributions";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            btnPost = new ModernActionButton
            {
                Text = "+ Post Contribution",
                Variant = ActionButtonVariant.Primary,
                Enabled = false
            };
            btnPost.Click += BtnPostContribution_Click;

            var pnlHeader = UiTheme.CreateLightHeader(
                "Share Capital & Contributions",
                "Track member share capital equity and issue atomic Official Receipts (OR)",
                btnPost);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };

            var tlpCards = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 104,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 14)
            };
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

            tlpCards.Controls.Add(CreateKpiCard("TOTAL SHARE CAPITAL", out lblTotalCapitalVal, UiTheme.PrimaryBlue, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("CONTRIBUTORS", out lblContributorsVal, UiTheme.TextDark, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("ISSUED RECEIPTS", out lblReceiptsVal, UiTheme.TextDark, 2), 2, 0);

            var pnlCard = new RoundedCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 14) };

            var pnlToolbar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(0, 4, 0, 10) };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search member or capital account...", false, 320, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) => LoadAccounts();

            var flpActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 2, 0, 0) };
            btnPrintReceipt = new ModernActionButton
            {
                Text = "Preview / Print OR",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Enabled = false,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnPrintReceipt.Click += (s, e) => OpenContributionReceiptPreview();

            btnEditRemarks = new ModernActionButton
            {
                Text = "Edit Remarks",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Enabled = false,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnEditRemarks.Click += BtnEditRemarks_Click;

            btnVoid = new ModernActionButton
            {
                Text = "Void OR",
                Variant = ActionButtonVariant.OutlineDanger,
                ButtonSize = ActionButtonSize.Small,
                Enabled = false
            };
            btnVoid.Click += BtnVoid_Click;

            flpActions.Controls.Add(btnPrintReceipt);
            flpActions.Controls.Add(btnEditRemarks);
            flpActions.Controls.Add(btnVoid);
            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(flpActions);

            var splitMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 240, SplitterWidth = 8, BackColor = UiTheme.CanvasBg };

            dgvAccounts = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvAccounts);
            dgvAccounts.SelectionChanged += DgvAccounts_SelectionChanged;
            splitMain.Panel1.Controls.Add(dgvAccounts);

            var pnlLedgerHead = new Panel { Dock = DockStyle.Top, Height = 38, BackColor = Color.White };
            lblLedgerTitle = new Label { Text = "Contribution Receipts Ledger", Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = UiTheme.TextDark, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
            pnlLedgerHead.Controls.Add(lblLedgerTitle);

            dgvTransactions = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvTransactions);
            dgvTransactions.SelectionChanged += (s, e) =>
            {
                _selectedTxn = dgvTransactions.CurrentRow?.DataBoundItem as ContributionTransaction;
                btnPrintReceipt.Enabled = _selectedTxn != null;
                btnEditRemarks.Enabled = _selectedTxn != null;
                btnVoid.Enabled = _selectedTxn != null;
            };

            splitMain.Panel2.Controls.Add(dgvTransactions);
            splitMain.Panel2.Controls.Add(pnlLedgerHead);
            dgvTransactions.BringToFront();

            pnlCard.Controls.Add(splitMain);
            pnlCard.Controls.Add(pnlToolbar);
            splitMain.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlCard.BringToFront();

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
        }

        private Panel CreateKpiCard(string title, out Label valLabel, Color valColor, int colIndex)
        {
            return UiTheme.CreateStandardKpiCard(
                title, null, "\uE825", valColor, Color.FromArgb(245, 243, 255), valColor, out valLabel,
                new Padding(colIndex == 0 ? 0 : 8, 0, colIndex == 2 ? 0 : 8, 0));
        }

        private void LoadAccounts()
        {
            var list = _repo.GetAccounts(txtSearch.Text.Trim());
            dgvAccounts.DataSource = list;
            foreach (string c in new[] { "ContributionAccountId", "MemberId", "CreatedAt" })
                if (dgvAccounts.Columns.Contains(c)) dgvAccounts.Columns[c]!.Visible = false;

            SetCol(dgvAccounts, "AccountNumber", "Account No", 105);
            SetCol(dgvAccounts, "MemberNo", "Member No", 95);
            SetCol(dgvAccounts, "MemberName", "Member Name", 160);
            SetCol(dgvAccounts, "TotalContributed", "Share Capital", 115, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");

            if (dgvAccounts.Columns.Contains("AccountNumber"))
            {
                dgvAccounts.Columns["AccountNumber"]!.DefaultCellStyle.ForeColor = UiTheme.PrimaryBlue;
                dgvAccounts.Columns["AccountNumber"]!.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            }
        }

        private void UpdateStats()
        {
            var stats = _repo.GetSummaryStats();
            lblTotalCapitalVal.Text = $"₱{stats.TotalCapital:N2}";
            lblContributorsVal.Text = stats.TotalContributors.ToString("N0");
            lblReceiptsVal.Text = stats.TotalReceipts.ToString("N0");
        }

        private void DgvAccounts_SelectionChanged(object? sender, EventArgs e)
        {
            _selectedAccount = dgvAccounts.CurrentRow?.DataBoundItem as ContributionAccount;
            btnPost.Enabled = (_selectedAccount != null);
            if (_selectedAccount != null)
            {
                lblLedgerTitle.Text = $"Official Receipts — {_selectedAccount.AccountNumber}";
                var txns = _repo.GetTransactions(_selectedAccount.ContributionAccountId);
                dgvTransactions.DataSource = txns;

                foreach (string c in new[] { "TransactionId", "ContributionAccountId", "TransactedBy" })
                    if (dgvTransactions.Columns.Contains(c)) dgvTransactions.Columns[c]!.Visible = false;

                SetCol(dgvTransactions, "OfficialReceiptNo", "OR Number", 110);
                SetCol(dgvTransactions, "Amount", "Amount", 100, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
                SetCol(dgvTransactions, "TotalAfter", "Capital After", 110, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
                SetCol(dgvTransactions, "Remarks", "Remarks", 140);
                SetCol(dgvTransactions, "TransactedByName", "Posted By", 100);
            }
            else dgvTransactions.DataSource = null;
        }

        private void BtnPostContribution_Click(object? sender, EventArgs e)
        {
            if (_selectedAccount == null) return;
            using var dlg = new ContributionDialogForm(_selectedAccount);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsConfirmed)
            {
                string orNo = _repo.PostContribution(_selectedAccount.ContributionAccountId, dlg.PostedAmount, dlg.Remarks, Session.CurrentUser?.UserId ?? 1);
                MessageBox.Show($"Contribution posted!\nOfficial Receipt: {orNo}", "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);
                LoadAccounts();
                UpdateStats();
            }
        }

        private void BtnEditRemarks_Click(object? sender, EventArgs e)
        {
            if (_selectedTxn == null) return;
            string input = Microsoft.VisualBasic.Interaction.InputBox("Update remarks:", "Edit Remarks", _selectedTxn.Remarks ?? "");
            if (!string.IsNullOrWhiteSpace(input))
            {
                _repo.UpdateRemarks(_selectedTxn.TransactionId, input);
                DgvAccounts_SelectionChanged(null, EventArgs.Empty);
            }
        }

        private void BtnVoid_Click(object? sender, EventArgs e)
        {
            if (_selectedTxn == null) return;
            string reason = Microsoft.VisualBasic.Interaction.InputBox($"Reason for voiding {_selectedTxn.OfficialReceiptNo}:", "Void Official Receipt");
            if (!string.IsNullOrWhiteSpace(reason))
            {
                _repo.VoidContribution(_selectedTxn.TransactionId, reason, Session.CurrentUser?.UserId ?? 1);
                LoadAccounts();
                UpdateStats();
            }
        }

        private void OpenContributionReceiptPreview()
        {
            if (_selectedTxn == null || _selectedAccount == null) return;

            string desc = string.IsNullOrWhiteSpace(_selectedTxn.Remarks)
                ? "Share Capital Contribution"
                : $"Share Capital Contribution ({_selectedTxn.Remarks})";

            var data = new OfficialReceiptData
            {
                ReceiptNumber = _selectedTxn.OfficialReceiptNo,
                TransactionDate = _selectedTxn.TransactionDate,
                MemberName = UiTheme.ToTitleCase(_selectedAccount.FullName),
                MemberNo = _selectedAccount.MemberNo,
                Items = new List<ReceiptLineItem>
                {
                    new ReceiptLineItem
                    {
                        Description = desc,
                        ReferenceNo = _selectedAccount.AccountNumber,
                        Amount = _selectedTxn.Amount
                    }
                },
                TotalAmount = _selectedTxn.Amount,
                PaymentMode = "Cash",
                RemainingLoanBalance = null,
                TellerName = string.IsNullOrWhiteSpace(_selectedTxn.TransactedByName)
                    ? (Session.CurrentUser?.FullName ?? "Teller")
                    : _selectedTxn.TransactedByName,
                IsReprint = OfficialReceiptPdfService.IsAlreadyPrinted(_selectedTxn.OfficialReceiptNo)
            };

            using var dlg = new OfficialReceiptPreviewForm(data);
            dlg.ShowDialog(this);
        }

        private static void SetCol(DataGridView dgv, string name, string header, int fill,
            DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft, string? format = null)
        {
            if (!dgv.Columns.Contains(name)) return;
            var col = dgv.Columns[name]!;
            col.HeaderText = header;
            col.FillWeight = fill;
            col.DefaultCellStyle ??= new DataGridViewCellStyle();
            col.DefaultCellStyle.Alignment = align;
            if (!string.IsNullOrEmpty(format)) col.DefaultCellStyle.Format = format;
        }
    }
}