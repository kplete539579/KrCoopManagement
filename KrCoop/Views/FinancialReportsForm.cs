using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Text;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class FinancialReportsForm : Form
    {
        private readonly ReportsRepository _repo = new ReportsRepository();
        private string _activeReport = "SOA";

        private Label lblSavingsVal = null!;
        private Label lblCapitalVal = null!;
        private Label lblLoansVal = null!;
        private Label lblCollectedVal = null!;
        private AnalyticsSectionPanel analyticsSection = null!;
        private DateTimePicker dtpFrom = null!;
        private DateTimePicker dtpTo = null!;
        private TextBox txtSearch = null!;
        private readonly List<Button> _reportPills = new();
        private DataGridView dgvReport = null!;
        private readonly PrintDocument _printDoc = new PrintDocument();
        private readonly PrintPreviewDialog _printPreview = new PrintPreviewDialog();
        private int _printRowIndex = 0;

        public FinancialReportsForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            _printDoc.DefaultPageSettings.Landscape = true;
            _printDoc.PrintPage += PrintDoc_PrintPage;
            _printPreview.Document = _printDoc;
            _printPreview.Width = 980;
            _printPreview.Height = 720;
            BuildUi();
            LoadSummary();
            RunReport();
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Financial Reports";
            this.Size = new Size(1220, 780);
            this.BackColor = UiTheme.CanvasBg;

            var flpHeaderActions = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };

            var btnPrint = new ModernActionButton
            {
                Text = "Print Report",
                Variant = ActionButtonVariant.Secondary,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnPrint.Click += (s, e) =>
            {
                if (dgvReport.DataSource is not DataTable dt || dt.Rows.Count == 0)
                {
                    MessageBox.Show("No rows to print.", "Print Report");
                    return;
                }
                _printRowIndex = 0;
                _printPreview.ShowDialog(this);
            };

            var btnExport = new ModernActionButton
            {
                Text = "Export CSV",
                Variant = ActionButtonVariant.Secondary
            };
            btnExport.Click += BtnExportCsv_Click;

            flpHeaderActions.Controls.Add(btnPrint);
            flpHeaderActions.Controls.Add(btnExport);

            var pnlHeader = UiTheme.CreateLightHeader(
                "Financial & Executive Reports",
                "Statements of Account, Daily Cashier Collections, Loan Portfolio & Analytics",
                flpHeaderActions);

            var pnlWorkspace = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.CanvasBg, Padding = new Padding(24, 16, 24, 20) };

            var tlpCards = new TableLayoutPanel { Dock = DockStyle.Top, Height = 104, ColumnCount = 4, RowCount = 1, BackColor = Color.Transparent, Padding = new Padding(0, 0, 0, 12) };
            for (int i = 0; i < 4; i++) tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25f));

            tlpCards.Controls.Add(CreateKpiCard("SAVINGS POOL", out lblSavingsVal, UiTheme.PrimaryBlue, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("SHARE CAPITAL", out lblCapitalVal, UiTheme.TextDark, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("LOANS RELEASED", out lblLoansVal, UiTheme.AmberText, 2), 2, 0);
            tlpCards.Controls.Add(CreateKpiCard("TOTAL COLLECTED", out lblCollectedVal, UiTheme.EmeraldText, 3), 3, 0);

            analyticsSection = new AnalyticsSectionPanel();

            var pnlCard = new ShadowCardPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 14, 20, 14) };

            var pnlToolbar = new Panel { Dock = DockStyle.Top, Height = 50, BackColor = Color.White, Padding = new Padding(0, 2, 0, 10) };

            var flpLeft = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 2, 0, 0) };
            AddReportPill(flpLeft, "Statement of Accounts", "SOA", true);
            AddReportPill(flpLeft, "Daily Collections", "Collections");
            AddReportPill(flpLeft, "Loan Portfolio", "Loans");
            AddReportPill(flpLeft, "Capital & Savings", "Capital");

            var flpRight = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 2, 0, 0) };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Filter keyword...", false, 180, 32, UiTheme.InputBg);
            dtpFrom = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 105, Value = DateTime.Today.AddMonths(-1) };
            dtpTo = new DateTimePicker { Format = DateTimePickerFormat.Short, Width = 105, Value = DateTime.Today };
            var btnRun = new ModernActionButton
            {
                Text = "Generate",
                Variant = ActionButtonVariant.Primary,
                ButtonSize = ActionButtonSize.Small
            };
            btnRun.Click += (s, e) => RunReport();

            flpRight.Controls.AddRange(new Control[] { pnlSearch, dtpFrom, dtpTo, btnRun });
            pnlToolbar.Controls.Add(flpLeft);
            pnlToolbar.Controls.Add(flpRight);

            dgvReport = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvReport, 46);

            pnlCard.Controls.Add(dgvReport);
            pnlCard.Controls.Add(pnlToolbar);
            dgvReport.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            pnlWorkspace.Controls.Add(analyticsSection);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlCard.BringToFront();

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
        }

        private Panel CreateKpiCard(string title, out Label valLabel, Color valColor, int colIndex)
        {
            return UiTheme.CreateStandardKpiCard(
                title, null, "\uE9D9", valColor, Color.FromArgb(239, 246, 255), valColor, out valLabel,
                new Padding(colIndex == 0 ? 0 : 6, 0, colIndex == 3 ? 0 : 6, 0));
        }

        private void AddReportPill(FlowLayoutPanel host, string text, string tag, bool selected = false)
        {
            var pill = UiTheme.CreateFilterChip(text, selected, 148, 30);
            pill.Click += (s, e) =>
            {
                _activeReport = tag;
                foreach (var p in _reportPills)
                    UiTheme.ApplyFilterChipStyle(p, p == pill);
                RunReport();
            };
            _reportPills.Add(pill);
            host.Controls.Add(pill);
        }

        private void LoadSummary()
        {
            var s = _repo.GetExecutiveSummary();
            lblSavingsVal.Text = $"₱{s.TotalSavings:N2}";
            lblCapitalVal.Text = $"₱{s.TotalCapital:N2}";
            lblLoansVal.Text = $"₱{s.TotalLoansReleased:N2}";
            lblCollectedVal.Text = $"₱{s.TotalCollected:N2}";
            analyticsSection.LoadFromDatabase();
        }

        private void RunReport()
        {
            DataTable dt = _activeReport switch
            {
                "Collections" => _repo.GetDailyCollectionsReport(dtpFrom.Value.Date, dtpTo.Value.Date),
                "Loans" => _repo.GetLoanPortfolioReport("All"),
                "Capital" => _repo.GetCapitalAndSavingsReport(),
                _ => _repo.GetStatementOfAccountsReport(txtSearch.Text.Trim())
            };
            dgvReport.DataSource = dt;
        }

        private void BtnExportCsv_Click(object? sender, EventArgs e)
        {
            if (dgvReport.DataSource is not DataTable dt || dt.Rows.Count == 0)
            {
                MessageBox.Show("No rows to export.", "Export CSV");
                return;
            }

            using var sfd = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv",
                FileName = $"KrCoop_{_activeReport}_{DateTime.Now:yyyyMMdd_HHmm}.csv"
            };
            if (sfd.ShowDialog(this) == DialogResult.OK)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < dt.Columns.Count; i++)
                    sb.Append((i > 0 ? "," : "") + $"\"{dt.Columns[i].ColumnName}\"");
                sb.AppendLine();

                foreach (DataRow row in dt.Rows)
                {
                    for (int i = 0; i < dt.Columns.Count; i++)
                        sb.Append((i > 0 ? "," : "") + $"\"{row[i]?.ToString()?.Replace("\"", "\"\"")}\"");
                    sb.AppendLine();
                }

                File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
                MessageBox.Show("Report exported successfully.", "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
        }

        private void PrintDoc_PrintPage(object sender, PrintPageEventArgs e)
        {
            if (dgvReport.DataSource is not DataTable dt || e.Graphics == null) return;
            var g = e.Graphics;
            using var fTitle = new Font("Segoe UI", 13, FontStyle.Bold);
            using var fSub = new Font("Segoe UI", 9);
            using var fHdr = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            using var fCell = new Font("Segoe UI", 8.5f);

            int left = e.MarginBounds.Left;
            int top = e.MarginBounds.Top;
            int width = e.MarginBounds.Width;
            int y = top;

            g.DrawString("KR COOPERATIVE MANAGEMENT SYSTEM — FINANCIAL REPORT", fTitle, Brushes.Black, left, y); y += 24;
            g.DrawString($"Report: {_activeReport}   |   Period: {dtpFrom.Value:MMM dd, yyyy} - {dtpTo.Value:MMM dd, yyyy}   |   Generated: {DateTime.Now:MMM dd, yyyy hh:mm tt}", fSub, Brushes.DimGray, left, y); y += 24;
            g.DrawLine(Pens.Gray, left, y, left + width, y); y += 8;

            int colCount = Math.Min(dt.Columns.Count, 8);
            int colW = width / Math.Max(1, colCount);

            for (int c = 0; c < colCount; c++)
                g.DrawString(dt.Columns[c].ColumnName, fHdr, Brushes.Black, new RectangleF(left + c * colW, y, colW - 4, 22));
            y += 22;
            g.DrawLine(Pens.LightGray, left, y, left + width, y); y += 4;

            while (_printRowIndex < dt.Rows.Count)
            {
                if (y + 24 > e.MarginBounds.Bottom - 40)
                {
                    e.HasMorePages = true;
                    return;
                }
                var row = dt.Rows[_printRowIndex];
                for (int c = 0; c < colCount; c++)
                    g.DrawString(row[c]?.ToString() ?? "", fCell, Brushes.Black, new RectangleF(left + c * colW, y, colW - 4, 20));
                y += 20;
                _printRowIndex++;
            }

            y += 18;
            g.DrawLine(Pens.Gray, left, y, left + width, y); y += 10;
            g.DrawString($"Total Records: {dt.Rows.Count:N0}    |    Prepared By: {Session.CurrentUser?.FullName ?? "Staff"}", fSub, Brushes.Black, left, y);
            e.HasMorePages = false;
        }
    }
}
