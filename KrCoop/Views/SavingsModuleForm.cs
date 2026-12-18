using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class SavingsModuleForm : Form
    {
        private readonly SavingsRepository _repo = new SavingsRepository();
        private SavingsAccount? _selectedAccount;

        private ModernActionButton btnTransact = null!;
        private TextBox txtSearch = null!;
        private Label lblTotalAccountsVal = null!;
        private Label lblTotalPoolVal = null!;
        private Label lblSelectedBalVal = null!;
        private Label lblLedgerTitle = null!;
        private DataGridView dgvAccounts = null!;
        private DataGridView dgvTransactions = null!;

        public SavingsModuleForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
            LoadAccounts();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Savings & Passbook Counter";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            btnTransact = new ModernActionButton
            {
                Text = "+ Deposit / Withdraw",
                Variant = ActionButtonVariant.Primary,
                Enabled = false
            };
            btnTransact.Click += (s, e) => OpenTransactionDialog();

            var pnlHeader = UiTheme.CreateLightHeader(
                "Savings & Passbook Counter",
                "Process member cash deposits and withdrawals with real-time overdraft protection",
                btnTransact);

            var pnlWorkspace = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(24, 16, 24, 20)
            };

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

            tlpCards.Controls.Add(CreateKpiCard("SAVINGS ACCOUNTS", out lblTotalAccountsVal, UiTheme.TextDark, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("TOTAL SAVINGS POOL", out lblTotalPoolVal, UiTheme.PrimaryBlue, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("SELECTED BALANCE", out lblSelectedBalVal, UiTheme.TextDark, 2), 2, 0);

            var pnlCard = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16, 14, 16, 14)
            };

            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(0, 4, 0, 10)
            };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search account no or member name...", false, 340, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) => LoadAccounts();

            var btnRefresh = new ModernActionButton
            {
                Text = "↻ Refresh",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Dock = DockStyle.Right
            };
            btnRefresh.Click += (s, e) => { txtSearch.Clear(); LoadAccounts(); };

            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(btnRefresh);

            var splitMain = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 240,
                SplitterWidth = 8,
                BackColor = UiTheme.CanvasBg
            };

            dgvAccounts = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvAccounts);
            dgvAccounts.SelectionChanged += DgvAccounts_SelectionChanged;
            dgvAccounts.CellPainting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgvAccounts.Columns[e.ColumnIndex].Name == "Status")
                    UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Active");
            };
            splitMain.Panel1.Controls.Add(dgvAccounts);

            var pnlLedgerHead = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Color.White };
            lblLedgerTitle = new Label
            {
                Text = "Passbook Transaction Ledger",
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlLedgerHead.Controls.Add(lblLedgerTitle);

            dgvTransactions = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvTransactions);
            dgvTransactions.CellPainting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgvTransactions.Columns[e.ColumnIndex].Name == "TransactionType")
                    UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Deposit");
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
                title, null, "\uE8C7", valColor, Color.FromArgb(236, 254, 255), valColor, out valLabel,
                new Padding(colIndex == 0 ? 0 : 8, 0, colIndex == 2 ? 0 : 8, 0));
        }

        private void LoadAccounts()
        {
            try
            {
                var accounts = _repo.GetAllAccounts(txtSearch.Text.Trim());
                dgvAccounts.DataSource = accounts;

                decimal totalPool = 0;
                foreach (var a in accounts) totalPool += a.Balance;
                lblTotalAccountsVal.Text = accounts.Count.ToString("N0");
                lblTotalPoolVal.Text = $"₱{totalPool:N2}";

                foreach (string c in new[] { "SavingsAccountId", "MemberId", "CreatedAt" })
                    if (dgvAccounts.Columns.Contains(c)) dgvAccounts.Columns[c]!.Visible = false;

                SetCol(dgvAccounts, "AccountNumber", "Account No", 100);
                SetCol(dgvAccounts, "MemberNo", "Member No", 95);
                SetCol(dgvAccounts, "MemberName", "Member Name", 160);
                SetCol(dgvAccounts, "ContactNo", "Contact", 95);
                SetCol(dgvAccounts, "Balance", "Balance", 110, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
                SetCol(dgvAccounts, "Status", "Status", 80, DataGridViewContentAlignment.MiddleCenter);

                if (dgvAccounts.Columns.Contains("AccountNumber"))
                {
                    dgvAccounts.Columns["AccountNumber"]!.DefaultCellStyle.ForeColor = UiTheme.PrimaryBlue;
                    dgvAccounts.Columns["AccountNumber"]!.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
                }
            }
            catch (Exception ex) { ErrorLogger.Log(ex, "SavingsModuleForm.LoadAccounts"); }
        }

        private void DgvAccounts_SelectionChanged(object? sender, EventArgs e)
        {
            _selectedAccount = dgvAccounts.CurrentRow?.DataBoundItem as SavingsAccount;
            btnTransact.Enabled = (_selectedAccount != null);

            if (_selectedAccount != null)
            {
                lblSelectedBalVal.Text = $"₱{_selectedAccount.Balance:N2}";
                lblLedgerTitle.Text = $"Passbook Ledger — {_selectedAccount.AccountNumber} ({_selectedAccount.MemberName})";
                LoadTransactions(_selectedAccount.SavingsAccountId);
            }
            else
            {
                lblSelectedBalVal.Text = "—";
                dgvTransactions.DataSource = null;
            }
        }

        private void LoadTransactions(int accountId)
        {
            var txns = _repo.GetTransactions(accountId);
            dgvTransactions.DataSource = txns;

            foreach (string c in new[] { "TransactionId", "SavingsAccountId", "TransactedBy" })
                if (dgvTransactions.Columns.Contains(c)) dgvTransactions.Columns[c]!.Visible = false;

            SetCol(dgvTransactions, "ReferenceNo", "Reference", 110);
            SetCol(dgvTransactions, "TransactionType", "Type", 90, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvTransactions, "Amount", "Amount", 100, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvTransactions, "BalanceAfter", "Balance After", 110, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvTransactions, "Remarks", "Remarks", 140);
            SetCol(dgvTransactions, "TransactedAt", "Date / Time", 120);
            SetCol(dgvTransactions, "TransactedByName", "Teller", 110);
        }

        private void OpenTransactionDialog()
        {
            if (_selectedAccount == null) return;
            using var dlg = new SavingsTransactionDialogForm(_selectedAccount);
            dlg.ShowDialog(this);
            if (dlg.IsTransactionPosted) LoadAccounts();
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