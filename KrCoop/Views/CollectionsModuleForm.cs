using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Controllers;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Forms
{
    public partial class CollectionsModuleForm : Form
    {
        private readonly CollectionController _controller = new CollectionController();
        private Loan? _selectedLoan;
        private LoanPayment? _selectedPayment;

        private ModernActionButton btnCollect = null!;
        private ModernActionButton btnPreviewReceipt = null!;
        private ModernActionButton btnSaveCsvReceipt = null!;
        private ModernActionButton btnSavePdfReceipt = null!;
        private ModernActionButton btnPrintReceipt = null!;
        private TextBox txtSearch = null!;
        private Label lblTodayVal = null!;
        private Label lblMonthVal = null!;
        private Label lblReceiptsVal = null!;
        private DataGridView dgvLoans = null!;
        private DataGridView dgvPayments = null!;

        public CollectionsModuleForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;

            BuildUi();
            LoadData();
            UpdateStats();
        }

        private void BuildUi()
        {
            this.Text = "Kr Coop — Loan Collections & Official Receipts";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            btnCollect = new ModernActionButton
            {
                Text = "+ Collect Payment",
                Variant = ActionButtonVariant.Primary,
                Enabled = false
            };
            btnCollect.Click += BtnCollect_Click;

            var pnlHeader = UiTheme.CreateLightHeader(
                "Loan Collections & Official Receipts",
                "Collect monthly loan payments via waterfall allocation and print Official Receipts",
                btnCollect);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };

            var tlpCards = new TableLayoutPanel { Dock = DockStyle.Top, Height = 104, ColumnCount = 3, RowCount = 1, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 14) };
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

            tlpCards.Controls.Add(CreateKpiCard("TODAY'S COLLECTIONS", out lblTodayVal, UiTheme.PrimaryBlue, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("MONTH COLLECTIONS", out lblMonthVal, UiTheme.TextDark, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("TOTAL OFFICIAL RECEIPTS", out lblReceiptsVal, UiTheme.TextDark, 2), 2, 0);

            var pnlCard = new RoundedCardPanel { Dock = DockStyle.Fill, Padding = new Padding(16, 14, 16, 14) };

            var pnlToolbar = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White, Padding = new Padding(0, 4, 0, 10) };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search borrower, loan no, or OR number...", false, 340, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) => LoadData();

            var flpReceiptActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };

            btnPreviewReceipt = new ModernActionButton
            {
                Text = "Preview",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, 8, 0),
                Enabled = false
            };
            btnPreviewReceipt.Click += (s, e) => OpenReceiptPreview();

            btnSavePdfReceipt = new ModernActionButton
            {
                Text = "Save as PDF",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, 8, 0),
                Enabled = false
            };
            btnSavePdfReceipt.Click += (s, e) => SaveReceiptPdf();

            btnPrintReceipt = new ModernActionButton
            {
                Text = "Print",
                Variant = ActionButtonVariant.Primary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0),
                Enabled = false
            };
            btnPrintReceipt.Click += (s, e) => PrintReceiptDirect();

            btnSaveCsvReceipt = new ModernActionButton
            {
                Text = "Save CSV",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, 8, 0),
                Enabled = false
            };
            btnSaveCsvReceipt.Click += (s, e) => SaveReceiptCsv();

            flpReceiptActions.Controls.AddRange(new Control[] { btnPreviewReceipt, btnSaveCsvReceipt, btnSavePdfReceipt, btnPrintReceipt });

            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(flpReceiptActions);

            var splitMain = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal, SplitterDistance = 240, SplitterWidth = 8, BackColor = UiTheme.CanvasBg };

            dgvLoans = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvLoans);
            dgvLoans.SelectionChanged += (s, e) =>
            {
                _selectedLoan = dgvLoans.CurrentRow?.DataBoundItem as Loan;
                string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
                bool isManager = role.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0;
                btnCollect.Enabled = (_selectedLoan != null && !isManager);
            };
            dgvLoans.CellPainting += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && dgvLoans.Columns[e.ColumnIndex].Name == "Status")
                    UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Released");
            };
            splitMain.Panel1.Controls.Add(dgvLoans);

            var pnlPaymentsHead = new Panel { Dock = DockStyle.Top, Height = 36, BackColor = Color.White };
            pnlPaymentsHead.Controls.Add(new Label { Text = "Official Receipts History", Font = new Font("Segoe UI", 10f, FontStyle.Bold), ForeColor = UiTheme.TextDark, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft });

            dgvPayments = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvPayments);
            dgvPayments.SelectionChanged += (s, e) =>
            {
                _selectedPayment = dgvPayments.CurrentRow?.DataBoundItem as LoanPayment;
                bool hasSel = _selectedPayment != null;
                btnPreviewReceipt.Enabled = hasSel;
                btnSaveCsvReceipt.Enabled = hasSel;
                btnSavePdfReceipt.Enabled = hasSel;
                btnPrintReceipt.Enabled = hasSel;
            };

            splitMain.Panel2.Controls.Add(dgvPayments);
            splitMain.Panel2.Controls.Add(pnlPaymentsHead);
            dgvPayments.BringToFront();

            pnlCard.Controls.Add(splitMain);
            pnlCard.Controls.Add(pnlToolbar);
            splitMain.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlCard.BringToFront();

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();

            string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
            if (role.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0) btnCollect.Visible = false;
        }

        private Panel CreateKpiCard(string title, out Label valLabel, Color valColor, int colIndex)
        {
            return UiTheme.CreateStandardKpiCard(
                title, null, "\uE8A5", valColor, Color.FromArgb(239, 246, 255), valColor, out valLabel,
                new Padding(colIndex == 0 ? 0 : 8, 0, colIndex == 2 ? 0 : 8, 0));
        }

        private void LoadData()
        {
            string q = txtSearch.Text.Trim();
            dgvLoans.DataSource = _controller.GetLoansForCollection(q);

            foreach (string c in new[] { "LoanId", "MemberId", "ApprovedBy", "RejectionReason", "PrincipalAmount", "MonthlyAmortization", "TotalPayable", "TotalPaid", "RemainingBalance", "ApplicationDate", "ApprovedDate", "ReleaseDate", "ApprovedByName" })
                if (dgvLoans.Columns.Contains(c)) dgvLoans.Columns[c]!.Visible = false;

            SetCol(dgvLoans, "LoanNumber", "Loan No", 100);
            SetCol(dgvLoans, "FullName", "Member", 160);
            SetCol(dgvLoans, "DisplayMonthly", "Monthly Due", 100, DataGridViewContentAlignment.MiddleRight);
            SetCol(dgvLoans, "DisplayBalance", "Balance", 110, DataGridViewContentAlignment.MiddleRight);
            SetCol(dgvLoans, "Status", "Status", 90, DataGridViewContentAlignment.MiddleCenter);

            if (dgvLoans.Columns.Contains("LoanNumber"))
            {
                dgvLoans.Columns["LoanNumber"]!.DefaultCellStyle.ForeColor = UiTheme.PrimaryBlue;
                dgvLoans.Columns["LoanNumber"]!.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            }

            dgvPayments.DataSource = _controller.GetPaymentHistory(null, q);
            foreach (string c in new[] { "PaymentId", "LoanId", "ReceivedBy", "TotalAmountPaid", "PrincipalPaid", "InterestPaid", "PenaltyPaid", "PaymentDate" })
                if (dgvPayments.Columns.Contains(c)) dgvPayments.Columns[c]!.Visible = false;

            SetCol(dgvPayments, "OfficialReceiptNo", "OR Number", 110);
            SetCol(dgvPayments, "LoanNumber", "Loan No", 95);
            SetCol(dgvPayments, "MemberFullName", "Payor", 150);
            SetCol(dgvPayments, "DisplayTotal", "Total Paid", 100, DataGridViewContentAlignment.MiddleRight);
            SetCol(dgvPayments, "PaymentMode", "Mode", 70);
            SetCol(dgvPayments, "DisplayDate", "Date", 120);

            if (dgvPayments.Columns.Contains("OfficialReceiptNo"))
            {
                dgvPayments.Columns["OfficialReceiptNo"]!.DefaultCellStyle.ForeColor = UiTheme.PrimaryBlue;
                dgvPayments.Columns["OfficialReceiptNo"]!.DefaultCellStyle.Font = new Font("Segoe UI", 9.2f, FontStyle.Bold);
            }
        }

        private void UpdateStats()
        {
            var stats = _controller.GetSummaryStats();
            lblTodayVal.Text = $"₱{stats.TodayCollections:N2}";
            lblMonthVal.Text = $"₱{stats.MonthCollections:N2}";
            lblReceiptsVal.Text = stats.TotalReceipts.ToString("N0");
        }

        private bool _isProcessingPayment;

        private void BtnCollect_Click(object? sender, EventArgs e)
        {
            if (_selectedLoan == null || _isProcessingPayment) return;
            _isProcessingPayment = true;
            btnCollect.Enabled = false;

            try
            {
                int loanId = _selectedLoan.LoanId;
                using var dlg = new CollectionDialogForm(_selectedLoan);
                if (dlg.ShowDialog(this) != DialogResult.OK || !dlg.IsConfirmed) return;

                // 1. Save payment first (so even if preview/printing fails, payment stays recorded)
                string orNo = _controller.ProcessPayment(
                    loanId,
                    dlg.PaymentAmount,
                    dlg.PenaltyAmount,
                    dlg.PaymentMode,
                    Session.CurrentUser?.UserId ?? 1);

                LoadData();
                UpdateStats();

                // 2. Automatically open receipt preview for the member
                try
                {
                    var savedPayment = _controller.GetPaymentHistory(loanId, orNo)
                        .Find(p => string.Equals(p.OfficialReceiptNo, orNo, StringComparison.OrdinalIgnoreCase));

                    if (savedPayment != null)
                    {
                        using var preview = new OfficialReceiptPreviewForm(_controller.BuildReceiptData(savedPayment));
                        preview.ShowDialog(this);
                    }
                    else
                    {
                        MessageBox.Show($"Payment posted!\nOfficial Receipt: {orNo}", "Collection Posted",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "CollectionsModuleForm.AutoPreviewReceipt");
                    MessageBox.Show(
                        $"Payment was saved (OR: {orNo}), but the receipt preview could not be opened.\n" +
                        $"You can reprint it anytime from Official Receipts.\n\nDetails: {ex.Message}",
                        "Receipt Preview Unavailable",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "CollectionsModuleForm.BtnCollect");
                MessageBox.Show($"Failed to record payment: {ex.Message}", "Collection Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isProcessingPayment = false;
                string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
                bool isManager = role.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0;
                btnCollect.Enabled = (_selectedLoan != null && !isManager);
            }
        }

        private void OpenReceiptPreview()
        {
            if (_selectedPayment == null) return;
            using var dlg = new OfficialReceiptPreviewForm(_controller.BuildReceiptData(_selectedPayment));
            dlg.ShowDialog(this);
        }

        private void SaveReceiptCsv()
        {
            if (_selectedPayment == null) return;
            try
            {
                var data = _controller.BuildReceiptData(_selectedPayment);
                using var sfd = new SaveFileDialog
                {
                    Title = "Export Official Receipt as CSV",
                    Filter = "CSV File (*.csv)|*.csv",
                    FileName = $"OR-{data.ReceiptNumber}.csv",
                    DefaultExt = "csv",
                    AddExtension = true
                };
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                OfficialReceiptPdfService.SaveCsv(data, sfd.FileName);
                UiTheme.ShowToast(this, $"Receipt exported to CSV: OR-{data.ReceiptNumber}.csv");
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "CollectionsModuleForm.SaveReceiptCsv");
                MessageBox.Show($"Could not export the CSV file.\n\nDetails: {ex.Message}", "Export CSV Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SaveReceiptPdf()
        {
            if (_selectedPayment == null) return;
            try
            {
                var data = _controller.BuildReceiptData(_selectedPayment);
                using var sfd = new SaveFileDialog
                {
                    Title = "Save Official Receipt as PDF",
                    Filter = "PDF Document (*.pdf)|*.pdf",
                    FileName = $"OR-{data.ReceiptNumber}.pdf",
                    DefaultExt = "pdf",
                    AddExtension = true
                };
                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                OfficialReceiptPdfService.SavePdf(data, sfd.FileName);
                MessageBox.Show($"Official Receipt saved to:\n{sfd.FileName}", "PDF Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "CollectionsModuleForm.SaveReceiptPdf");
                MessageBox.Show($"Could not save the PDF file.\n\nDetails: {ex.Message}", "Save PDF Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PrintReceiptDirect()
        {
            if (_selectedPayment == null) return;
            try
            {
                var data = _controller.BuildReceiptData(_selectedPayment);
                if (OfficialReceiptPdfService.PrintReceipt(data, this))
                    MessageBox.Show($"Official Receipt {data.ReceiptNumber} sent to printer.", "Print Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "CollectionsModuleForm.PrintReceiptDirect");
                MessageBox.Show($"Could not print the receipt. Please check your printer connection.\n\nDetails: {ex.Message}", "Print Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private static void SetCol(DataGridView dgv, string name, string header, int fill, DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft)
        {
            if (!dgv.Columns.Contains(name)) return;
            var col = dgv.Columns[name]!;
            col.HeaderText = header;
            col.FillWeight = fill;
            col.DefaultCellStyle ??= new DataGridViewCellStyle();
            col.DefaultCellStyle.Alignment = align;
        }
    }
}