using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using KrCoop.Controllers;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class LoanModuleForm : Form
    {
        private readonly LoanController _controller = new LoanController();
        private Loan? _selectedLoan;
        private string _activeStatusFilter = "All";

        // Per-LoanId cache so re-opening the same loan is instant
        private readonly Dictionary<int, (List<LoanSchedule> Schedule, CreditEvaluationDto Eval)> _loanCache = new();

        private Panel pnlHeader = null!;
        private Panel pnlWorkspace = null!;
        private ModernActionButton btnNewLoan = null!;

        private Label lblKpiAppsVal = null!;
        private Label lblKpiReleasedVal = null!;
        private Label lblKpiPendingVal = null!;

        private TextBox txtSearch = null!;
        private readonly List<Button> _filterPills = new();
        private DataGridView dgvLoans = null!;

        // Slide-Over Drawer Controls
        private DimOverlayPanel pnlBackdrop = null!;
        private DoubleBufferedPanel pnlDrawer = null!;
        private Label lblDrawerTitle = null!;
        private Label lblDrawerSub = null!;
        private SoftPillBadge pillDrawerStatus = null!;
        private ModernActionButton btnCloseDrawer = null!;

        private Label lblDrawerBalance = null!;
        private Label lblDrawerAmount = null!;
        private Label lblDrawerMonthly = null!;
        private Label lblDrawerTotalDue = null!;

        private DoubleBufferedPanel pnlDrawerBody = null!;
        private Panel pnlProgressWrap = null!;
        private Panel pnlProgressBar = null!;
        private Label lblProgressCount = null!;
        private Label lblProgressMoney = null!;
        private float _progressRatio = 0f;

        private RoundedCardPanel pnlNextPayment = null!;
        private Panel pnlGapNext = null!;
        private Label lblNextPayDate = null!;
        private Label lblNextPayAmount = null!;
        private SoftPillBadge pillNextPayStatus = null!;

        private RoundedCardPanel pnlCreditEval = null!;
        private SoftPillBadge lblCreditStanding = null!;
        private Label lblCreditReason = null!;
        private Label lblEvalEquityVal = null!;
        private Label lblEvalEquityIcon = null!;
        private Label lblEvalMaxVal = null!;
        private Label lblEvalMaxIcon = null!;
        private Label lblEvalDtiVal = null!;
        private Label lblEvalDtiIcon = null!;
        private Label lblEvalOtherVal = null!;
        private Label lblEvalOtherIcon = null!;

        private Label lblSchedHeader = null!;
        private Panel pnlScheduleHost = null!;
        private Panel pnlSkeleton = null!;
        private Label lblScheduleEmpty = null!;
        private Panel pnlTotalsBar = null!;
        private DataGridView dgvSchedule = null!;
        private Label lblTotalsSummary = null!;
        private int _nextInstallmentNo = -1;

        private Label lblReleasedNote = null!;
        private ModernActionButton btnApprove = null!;
        private ModernActionButton btnReject = null!;
        private ModernActionButton btnRelease = null!;
        private ModernActionButton btnCancel = null!;

        private System.Windows.Forms.Timer _drawerTimer = null!;
        private System.Windows.Forms.Timer _searchDebounce = null!;
        private double _drawerAnimProgress;
        private bool _drawerOpening;

        public LoanModuleForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && pnlDrawer.Visible)
                {
                    CloseDrawer();
                    e.Handled = true;
                }
            };

            BuildUi();
            LoadLoans();
            UpdateKpiCards();
            UpdateRolePermissions(null);
        }

        private int GetDrawerWidth()
        {
            int target = Math.Min(700, Math.Max(640, (int)(this.ClientSize.Width * 0.56)));
            return Math.Min(target, Math.Max(360, this.ClientSize.Width - 24));
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Loans & Credit Evaluation";
            this.Size = new Size(1240, 780);
            this.BackColor = UiTheme.CanvasBg;

            btnNewLoan = new ModernActionButton
            {
                Text = "+ New Loan",
                Variant = ActionButtonVariant.Primary
            };
            btnNewLoan.Click += BtnApply_Click;

            pnlHeader = UiTheme.CreateLightHeader(
                "Loans & Credit Evaluation",
                "Click any loan row to open the slide-over amortization schedule and actions",
                btnNewLoan);

            pnlWorkspace = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(24, 16, 24, 20)
            };
            pnlWorkspace.Click += (s, e) => { if (pnlDrawer.Visible) CloseDrawer(); };

            // 1. 3 Crisp KPI Cards
            var tlpCards = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 114,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 12)
            };
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));

            tlpCards.Controls.Add(CreateKpiCard("APPLICATIONS", "Total submitted", "\uE8A5", UiTheme.PrimaryBlue, Color.FromArgb(239, 246, 255), out lblKpiAppsVal, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("TOTAL RELEASED", "Disbursed principal", "\uE8C7", UiTheme.EmeraldText, Color.FromArgb(236, 253, 245), out lblKpiReleasedVal, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("PENDING REVIEW", "Awaiting loan officer", "\uE823", UiTheme.AmberText, Color.FromArgb(255, 247, 237), out lblKpiPendingVal, 2), 2, 0);

            // 2. Full-Height Loans Card
            var pnlMainCard = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 14, 20, 16)
            };

            var pnlCardToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Color.White,
                Padding = new Padding(0, 2, 0, 10)
            };
            pnlCardToolbar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 0, pnlCardToolbar.Height - 1, pnlCardToolbar.Width, pnlCardToolbar.Height - 1);
            };

            var pnlSearchBox = UiTheme.CreateInputContainer(out txtSearch, "Search member or loan no...", false, 320, 36, UiTheme.InputBg);
            pnlSearchBox.Dock = DockStyle.Left;
            _searchDebounce = new System.Windows.Forms.Timer { Interval = 220 };
            _searchDebounce.Tick += (s, e) => { _searchDebounce.Stop(); LoadLoans(); };
            txtSearch.TextChanged += (s, e) => { _searchDebounce.Stop(); _searchDebounce.Start(); };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _searchDebounce.Stop(); LoadLoans(); } };

            var flpPills = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0)
            };
            AddFilterPill(flpPills, "All", true);
            AddFilterPill(flpPills, "Pending");
            AddFilterPill(flpPills, "Approved");
            AddFilterPill(flpPills, "Released");

            pnlCardToolbar.Controls.Add(pnlSearchBox);
            pnlCardToolbar.Controls.Add(flpPills);

            dgvLoans = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvLoans, 52);
            dgvLoans.CellClick += DgvLoans_CellClick;
            dgvLoans.CellPainting += DgvLoans_CellPainting;

            pnlMainCard.Controls.Add(dgvLoans);
            pnlMainCard.Controls.Add(pnlCardToolbar);
            dgvLoans.BringToFront();

            pnlWorkspace.Controls.Add(pnlMainCard);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlMainCard.BringToFront();

            BuildSlideOverDrawer();

            pnlBackdrop = new DimOverlayPanel { Visible = false };
            pnlBackdrop.Click += (s, e) => CloseDrawer();

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(pnlBackdrop);
            this.Controls.Add(pnlDrawer);
            pnlWorkspace.BringToFront();
            pnlBackdrop.BringToFront();
            pnlDrawer.BringToFront();

            this.Resize += (s, e) =>
            {
                if (pnlBackdrop.Visible)
                {
                    pnlBackdrop.Bounds = new Rectangle(0, pnlHeader.Bottom, this.ClientSize.Width, Math.Max(100, this.ClientSize.Height - pnlHeader.Bottom));
                }
                if (pnlDrawer.Visible && !_drawerTimer.Enabled)
                {
                    int w = GetDrawerWidth();
                    pnlDrawer.Bounds = new Rectangle(this.ClientSize.Width - w, pnlHeader.Bottom, w, Math.Max(100, this.ClientSize.Height - pnlHeader.Bottom));
                }
            };

            _drawerTimer = new System.Windows.Forms.Timer { Interval = 16 };
            _drawerTimer.Tick += DrawerTimer_Tick;
        }

        private void BuildSlideOverDrawer()
        {
            pnlDrawer = new DoubleBufferedPanel
            {
                Width = 680,
                Visible = false,
                BackColor = Color.White,
                Padding = new Padding(24, 16, 24, 14),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Right
            };
            pnlDrawer.Paint += (s, e) =>
            {
                using var shadowPen = new Pen(Color.FromArgb(24, 15, 23, 42), 4);
                e.Graphics.DrawLine(shadowPen, 0, 0, 0, pnlDrawer.Height);
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 1, 0, 1, pnlDrawer.Height);
            };

            // 1. Fixed Header
            var pnlDrawerTop = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.White };

            var pnlTopRight = new Panel { Dock = DockStyle.Right, Width = 148, BackColor = Color.White };
            btnCloseDrawer = new ModernActionButton
            {
                Text = "✕",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.IconOnly,
                AutoSizeWidth = false,
                Size = new Size(32, 32),
                Location = new Point(116, 4),
                AccessibleName = "Close loan details drawer"
            };
            btnCloseDrawer.Click += (s, e) => CloseDrawer();

            pillDrawerStatus = new SoftPillBadge
            {
                PillText = "Pending",
                FillColor = Color.FromArgb(247, 239, 217),
                TextColor = Color.FromArgb(138, 106, 31),
                CornerRadius = 11,
                TextSize = 8f,
                Size = new Size(96, 24),
                Location = new Point(12, 8)
            };
            pnlTopRight.Controls.Add(pillDrawerStatus);
            pnlTopRight.Controls.Add(btnCloseDrawer);

            lblDrawerTitle = new Label
            {
                Text = "Loan Details",
                Font = UiTheme.GetFont(13f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 2),
                AutoSize = true,
                UseMnemonic = false
            };

            lblDrawerSub = new Label
            {
                Text = "Select a loan",
                Font = UiTheme.GetFont(8.8f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(0, 28),
                AutoSize = true,
                UseMnemonic = false
            };

            pnlDrawerTop.Controls.Add(lblDrawerTitle);
            pnlDrawerTop.Controls.Add(lblDrawerSub);
            pnlDrawerTop.Controls.Add(pnlTopRight);

            // Scrollable Body Container (so nothing overlaps at 1366x768 or 1920x1080)
            pnlDrawerBody = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = Color.White,
                Padding = new Padding(0, 6, 4, 8)
            };

            // 2. Balance Summary (Dock-based flow so Remaining Balance never overlaps Principal/Monthly/Total Due)
            var pnlBalanceCard = new RoundedCardPanel
            {
                CornerRadius = 10,
                BackColor = UiTheme.CanvasBg,
                BorderColor = UiTheme.BorderSubtle,
                Dock = DockStyle.Top,
                AutoSize = true,
                MinimumSize = new Size(0, 118),
                Padding = new Padding(16, 12, 16, 12)
            };

            var lblBalCap = new Label
            {
                Text = "REMAINING BALANCE",
                Font = UiTheme.GetFont(7.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 2),
                UseMnemonic = false
            };

            lblDrawerBalance = new Label
            {
                Text = "₱0.00",
                Font = UiTheme.GetFont(17.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 10),
                UseMnemonic = false
            };

            var tlpSubStats = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                ColumnCount = 3,
                RowCount = 1,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };
            for (int i = 0; i < 3; i++) tlpSubStats.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33f));
            tlpSubStats.Controls.Add(MakeInlineStat("PRINCIPAL", out lblDrawerAmount), 0, 0);
            tlpSubStats.Controls.Add(MakeInlineStat("MONTHLY", out lblDrawerMonthly), 1, 0);
            tlpSubStats.Controls.Add(MakeInlineStat("TOTAL DUE", out lblDrawerTotalDue), 2, 0);

            // WinForms Dock = Top stacks in reverse order of addition
            pnlBalanceCard.Controls.Add(tlpSubStats);
            pnlBalanceCard.Controls.Add(lblDrawerBalance);
            pnlBalanceCard.Controls.Add(lblBalCap);

            var pnlGap0 = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.White };

            // 3. Repayment Progress Bar (Hidden when unreleased)
            pnlProgressWrap = new Panel { Dock = DockStyle.Top, Height = 46, BackColor = Color.White, Padding = new Padding(0, 2, 0, 10) };
            lblProgressCount = new Label
            {
                Text = "0 of 0 payments",
                Font = UiTheme.GetFont(8.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 0),
                AutoSize = true
            };
            lblProgressMoney = new Label
            {
                Text = "₱0.00 paid · ₱0.00 remaining",
                Font = UiTheme.GetFont(8f),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.TopRight
            };
            var pnlProgressTop = new Panel { Dock = DockStyle.Top, Height = 18, BackColor = Color.White };
            pnlProgressTop.Controls.Add(lblProgressCount);
            pnlProgressTop.Controls.Add(lblProgressMoney);

            pnlProgressBar = new Panel { Dock = DockStyle.Bottom, Height = 8, BackColor = Color.White };
            pnlProgressBar.Paint += (s, e) =>
            {
                var g = e.Graphics;
                UiTheme.ApplyHighQualityGraphics(g);
                var track = new RectangleF(0, 0, pnlProgressBar.Width, 7);
                using (var tPath = UiTheme.CreateRoundedPathF(track, 3.5f))
                using (var tBrush = new SolidBrush(UiTheme.BtnSecondaryBg))
                    g.FillPath(tBrush, tPath);

                if (_progressRatio > 0.005f)
                {
                    float fillW = Math.Max(7f, pnlProgressBar.Width * Math.Clamp(_progressRatio, 0f, 1f));
                    var fillRect = new RectangleF(0, 0, fillW, 7);
                    using var fPath = UiTheme.CreateRoundedPathF(fillRect, 3.5f);
                    using var fBrush = new SolidBrush(UiTheme.BtnPrimaryBg);
                    g.FillPath(fBrush, fPath);
                }
            };
            pnlProgressWrap.Controls.Add(pnlProgressTop);
            pnlProgressWrap.Controls.Add(pnlProgressBar);

            // 4. Next Payment Highlight Card (Hidden until loan is Released)
            pnlNextPayment = new RoundedCardPanel
            {
                CornerRadius = 10,
                BackColor = Color.FromArgb(238, 241, 248),
                BorderColor = UiTheme.BorderSecondary,
                Dock = DockStyle.Top,
                Height = 56,
                Padding = new Padding(14, 8, 14, 8)
            };

            var lblNextHdr = new Label
            {
                Text = "NEXT PAYMENT",
                Font = UiTheme.GetFont(7f, FontStyle.Bold),
                ForeColor = UiTheme.BtnPrimaryBg,
                Location = new Point(14, 8),
                AutoSize = true,
                UseMnemonic = false
            };

            lblNextPayDate = new Label
            {
                Text = "—",
                Font = UiTheme.GetFont(9.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(14, 25),
                AutoSize = true,
                UseMnemonic = false
            };

            lblNextPayAmount = new Label
            {
                Text = "₱0.00",
                Font = UiTheme.GetFont(10.5f, FontStyle.Bold),
                ForeColor = UiTheme.BtnPrimaryBg,
                Size = new Size(130, 22),
                Location = new Point(pnlNextPayment.Width - 260, 17),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            pillNextPayStatus = new SoftPillBadge
            {
                PillText = "Pending",
                FillColor = Color.FromArgb(247, 239, 217),
                TextColor = Color.FromArgb(138, 106, 31),
                CornerRadius = 10,
                TextSize = 7.6f,
                Size = new Size(110, 22),
                Location = new Point(pnlNextPayment.Width - 122, 17),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            pnlNextPayment.Controls.Add(lblNextHdr);
            pnlNextPayment.Controls.Add(lblNextPayDate);
            pnlNextPayment.Controls.Add(lblNextPayAmount);
            pnlNextPayment.Controls.Add(pillNextPayStatus);

            pnlGapNext = new Panel { Dock = DockStyle.Top, Height = 10, BackColor = Color.White };

            // 5. Credit Evaluation Card (2x2 Grid + wrapping reason, Dock-stacked)
            pnlCreditEval = new RoundedCardPanel
            {
                CornerRadius = 10,
                BackColor = UiTheme.CanvasBg,
                BorderColor = UiTheme.BorderSubtle,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(14, 10, 14, 10)
            };

            var pnlCreditTopRow = new Panel { Dock = DockStyle.Top, Height = 26, BackColor = Color.Transparent };
            var lblCreditHdr = new Label
            {
                Text = "CREDIT EVALUATION",
                Font = UiTheme.GetFont(7.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(0, 5),
                AutoSize = true
            };

            lblCreditStanding = new SoftPillBadge
            {
                PillText = "CHECKING...",
                FillColor = UiTheme.RowDivider,
                TextColor = UiTheme.TextMuted,
                CornerRadius = 10,
                TextSize = 7.5f,
                Size = new Size(112, 22),
                Dock = DockStyle.Right
            };
            pnlCreditTopRow.Controls.Add(lblCreditHdr);
            pnlCreditTopRow.Controls.Add(lblCreditStanding);

            lblCreditReason = new Label
            {
                Text = "Evaluating share capital, DTI & active loans...",
                Font = UiTheme.GetFont(8.2f),
                ForeColor = Color.FromArgb(138, 106, 31),
                Dock = DockStyle.Top,
                AutoSize = true,
                MaximumSize = new Size(580, 0),
                Padding = new Padding(0, 2, 0, 6),
                UseMnemonic = false
            };

            var tlpEvalMetrics = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                ColumnCount = 2,
                RowCount = 2,
                BackColor = Color.Transparent,
                Margin = new Padding(0)
            };
            tlpEvalMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tlpEvalMetrics.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            tlpEvalMetrics.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));
            tlpEvalMetrics.RowStyles.Add(new RowStyle(SizeType.Percent, 50f));

            tlpEvalMetrics.Controls.Add(MakeEvalMetricRow("Equity", out lblEvalEquityVal, out lblEvalEquityIcon), 0, 0);
            tlpEvalMetrics.Controls.Add(MakeEvalMetricRow("Max Loanable (3×)", out lblEvalMaxVal, out lblEvalMaxIcon), 1, 0);
            tlpEvalMetrics.Controls.Add(MakeEvalMetricRow("DTI Ratio", out lblEvalDtiVal, out lblEvalDtiIcon), 0, 1);
            tlpEvalMetrics.Controls.Add(MakeEvalMetricRow("Other Active Loans", out lblEvalOtherVal, out lblEvalOtherIcon), 1, 1);

            pnlCreditEval.Controls.Add(tlpEvalMetrics);
            pnlCreditEval.Controls.Add(lblCreditReason);
            pnlCreditEval.Controls.Add(pnlCreditTopRow);

            // 6. Amortization Schedule Section
            lblSchedHeader = new Label
            {
                Text = "AMORTIZATION SCHEDULE",
                Font = UiTheme.GetFont(8f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Top,
                Height = 30,
                TextAlign = ContentAlignment.BottomLeft,
                Padding = new Padding(0, 6, 0, 4),
                UseMnemonic = false
            };

            pnlScheduleHost = new Panel
            {
                Dock = DockStyle.Top,
                Height = 280,
                BackColor = Color.White
            };

            pnlTotalsBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 32,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(10, 6, 10, 6)
            };
            pnlTotalsBar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 0, 0, pnlTotalsBar.Width, 0);
            };
            lblTotalsSummary = new Label
            {
                Text = "Total Principal: ₱0.00   ·   Total Interest: ₱0.00   ·   Total Due: ₱0.00",
                Font = UiTheme.GetFont(8.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };
            pnlTotalsBar.Controls.Add(lblTotalsSummary);

            lblScheduleEmpty = new Label
            {
                Text = "Schedule will be generated once the loan is released.",
                Font = UiTheme.GetFont(9f),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = UiTheme.CanvasBg,
                Visible = false,
                UseMnemonic = false
            };

            pnlSkeleton = BuildSkeletonPanel();

            dgvSchedule = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvSchedule, 42);
            dgvSchedule.ColumnHeadersHeight = 34;
            dgvSchedule.ColumnHeadersDefaultCellStyle.Font = UiTheme.GetFont(7.5f, FontStyle.Bold);
            dgvSchedule.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            ConfigureScheduleGridColumns();

            pnlScheduleHost.Controls.Add(dgvSchedule);
            pnlScheduleHost.Controls.Add(lblScheduleEmpty);
            pnlScheduleHost.Controls.Add(pnlSkeleton);
            pnlScheduleHost.Controls.Add(pnlTotalsBar);
            dgvSchedule.BringToFront();

            // Stack scrollable body sections in reverse order (Dock = Top)
            pnlDrawerBody.Controls.Add(pnlScheduleHost);
            pnlDrawerBody.Controls.Add(lblSchedHeader);
            pnlDrawerBody.Controls.Add(pnlCreditEval);
            pnlDrawerBody.Controls.Add(pnlGapNext);
            pnlDrawerBody.Controls.Add(pnlNextPayment);
            pnlDrawerBody.Controls.Add(pnlProgressWrap);
            pnlDrawerBody.Controls.Add(pnlGap0);
            pnlDrawerBody.Controls.Add(pnlBalanceCard);

            // 7. Fixed Action Bar
            var pnlDrawerActionsHost = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = Color.White,
                Padding = new Padding(0, 10, 0, 0)
            };
            pnlDrawerActionsHost.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 0, 0, pnlDrawerActionsHost.Width, 0);
            };

            lblReleasedNote = new Label
            {
                Text = "",
                Font = UiTheme.GetFont(8.2f),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                Padding = new Padding(0, 11, 0, 0),
                Visible = false,
                UseMnemonic = false
            };

            var pnlDrawerActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = Color.White
            };

            btnCancel = new ModernActionButton { Text = "Cancel Loan", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnCancel.Click += BtnCancel_Click;

            btnReject = new ModernActionButton { Text = "Reject", Variant = ActionButtonVariant.OutlineDanger, Margin = new Padding(0, 0, 10, 0) };
            btnReject.Click += BtnReject_Click;

            btnRelease = new ModernActionButton { Text = "Release Loan", Variant = ActionButtonVariant.Secondary, Margin = new Padding(0, 0, 10, 0) };
            btnRelease.Click += BtnRelease_Click;

            btnApprove = new ModernActionButton { Text = "Approve", Variant = ActionButtonVariant.Primary, Margin = new Padding(0) };
            btnApprove.Click += BtnApprove_Click;

            pnlDrawerActions.Controls.AddRange(new Control[] { btnCancel, btnReject, btnRelease, btnApprove });
            pnlDrawerActionsHost.Controls.Add(lblReleasedNote);
            pnlDrawerActionsHost.Controls.Add(pnlDrawerActions);

            pnlDrawer.Controls.Add(pnlDrawerBody);
            pnlDrawer.Controls.Add(pnlDrawerTop);
            pnlDrawer.Controls.Add(pnlDrawerActionsHost);
            pnlDrawerBody.BringToFront();
        }

        private Panel MakeInlineStat(string label, out Label valLbl)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
            valLbl = new Label
            {
                Text = "₱0.00",
                Font = UiTheme.GetFont(9.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Top,
                AutoSize = true,
                UseMnemonic = false
            };
            var lblTitle = new Label
            {
                Text = label,
                Font = UiTheme.GetFont(6.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(0, 0, 0, 2),
                UseMnemonic = false
            };
            p.Controls.Add(valLbl);
            p.Controls.Add(lblTitle);
            return p;
        }

        private Panel MakeEvalMetricRow(string label, out Label valLbl, out Label iconLbl)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0), Padding = new Padding(0, 2, 12, 2) };
            iconLbl = new Label
            {
                Text = "·",
                Font = UiTheme.GetFont(8.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Left,
                Width = 16,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };
            var lblName = new Label
            {
                Text = label,
                Font = UiTheme.GetFont(8f),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(2, 3, 4, 0),
                UseMnemonic = false
            };
            valLbl = new Label
            {
                Text = "—",
                Font = UiTheme.GetFont(8.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                Padding = new Padding(0, 3, 0, 0),
                UseMnemonic = false
            };
            p.Controls.Add(valLbl);
            p.Controls.Add(lblName);
            p.Controls.Add(iconLbl);
            return p;
        }

        private Panel BuildSkeletonPanel()
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Visible = false, Padding = new Padding(4, 12, 4, 8) };
            for (int i = 0; i < 5; i++)
            {
                int y = 8 + i * 42;
                var bar = new Panel
                {
                    Location = new Point(4, y),
                    Size = new Size(540, 26),
                    BackColor = UiTheme.RowDivider,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                host.Controls.Add(bar);
            }
            return host;
        }

        private Panel MakeSummaryStat(string label, out Label valLbl, int colIndex)
        {
            var p = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Margin = new Padding(colIndex == 0 ? 0 : 4, 0, colIndex == 3 ? 0 : 4, 0),
                Padding = new Padding(10, 8, 8, 6)
            };
            p.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            p.Controls.Add(new Label
            {
                Text = label,
                Font = UiTheme.GetFont(7f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(10, 8),
                AutoSize = true
            });
            valLbl = new Label
            {
                Text = "₱0.00",
                Font = UiTheme.GetFont(10.2f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(10, 26),
                AutoSize = true
            };
            p.Controls.Add(valLbl);
            return p;
        }

        private void OpenDrawer()
        {
            int w = GetDrawerWidth();
            int top = pnlHeader.Bottom;
            int h = Math.Max(100, this.ClientSize.Height - top);

            if (!pnlBackdrop.Visible)
            {
                pnlBackdrop.CaptureWorkspace(pnlWorkspace);
                pnlBackdrop.Bounds = new Rectangle(0, top, this.ClientSize.Width, h);
                pnlBackdrop.Visible = true;
                pnlBackdrop.BringToFront();
            }

            pnlDrawer.Size = new Size(w, h);
            pnlDrawer.Top = top;
            pnlDrawer.BringToFront();

            if (!UiTheme.AnimationsEnabled)
            {
                pnlDrawer.Left = this.ClientSize.Width - w;
                pnlDrawer.Visible = true;
                btnCloseDrawer.Focus();
                return;
            }

            if (!pnlDrawer.Visible)
            {
                pnlDrawer.Left = this.ClientSize.Width;
                pnlDrawer.Visible = true;
            }
            _drawerOpening = true;
            _drawerAnimProgress = 0.0;
            _drawerTimer.Start();
        }

        private void CloseDrawer()
        {
            if (!pnlDrawer.Visible) return;
            if (!UiTheme.AnimationsEnabled)
            {
                pnlDrawer.Visible = false;
                pnlBackdrop.Visible = false;
                dgvLoans.Focus();
                return;
            }

            _drawerOpening = false;
            _drawerAnimProgress = 0.0;
            _drawerTimer.Start();
        }

        private void DrawerTimer_Tick(object? sender, EventArgs e)
        {
            int w = pnlDrawer.Width;
            _drawerAnimProgress += _drawerOpening ? 0.14 : 0.16;
            double t = Math.Min(1.0, _drawerAnimProgress);
            double eased = _drawerOpening ? 1.0 - Math.Pow(1.0 - t, 3) : t * t;

            int closedLeft = this.ClientSize.Width;
            int openLeft = closedLeft - w;

            pnlDrawer.SuspendLayout();
            pnlDrawer.Left = _drawerOpening
                ? (int)(closedLeft - (w * eased))
                : (int)(openLeft + (w * eased));
            pnlDrawer.ResumeLayout(false);

            if (t >= 1.0)
            {
                _drawerTimer.Stop();
                if (!_drawerOpening)
                {
                    pnlDrawer.Visible = false;
                    pnlBackdrop.Visible = false;
                    dgvLoans.Focus();
                }
                else
                {
                    pnlDrawer.Left = openLeft;
                    btnCloseDrawer.Focus();
                }
            }
        }

        private Panel CreateKpiCard(string title, string sub, string glyph, Color fg, Color bg, out Label valLabel, int colIndex)
        {
            return UiTheme.CreateStandardKpiCard(
                title, sub, glyph, fg, bg, UiTheme.TextDark, out valLabel,
                new Padding(colIndex == 0 ? 0 : 8, 0, colIndex == 2 ? 0 : 8, 0));
        }

        private void AddFilterPill(FlowLayoutPanel host, string status, bool isSelected = false)
        {
            var pill = UiTheme.CreateFilterChip(status, isSelected, 82, 30);
            pill.Margin = new Padding(6, 0, 0, 0);

            pill.Click += (s, e) =>
            {
                _activeStatusFilter = status;
                foreach (var p in _filterPills)
                    UiTheme.ApplyFilterChipStyle(p, p == pill);
                LoadLoans();
            };

            _filterPills.Add(pill);
            host.Controls.Add(pill);
        }

        private void ConfigureScheduleGridColumns()
        {
            dgvSchedule.AutoGenerateColumns = false;
            dgvSchedule.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvSchedule.ScrollBars = ScrollBars.Horizontal;
            dgvSchedule.Columns.Clear();

            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DisplayDueDate", Name = "ColDueDate", HeaderText = "DUE DATE", FillWeight = 112, MinimumWidth = 104, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleLeft } });
            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DisplayPrincipalDue", Name = "ColPrincipal", HeaderText = "PRINCIPAL", FillWeight = 94, MinimumWidth = 86, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DisplayInterestDue", Name = "ColInterest", HeaderText = "INTEREST", FillWeight = 90, MinimumWidth = 82, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DisplayTotalDue", Name = "ColTotalDue", HeaderText = "TOTAL", FillWeight = 94, MinimumWidth = 86, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight, Font = UiTheme.GetFont(8.8f, FontStyle.Bold) } });
            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "DisplayRunningBalance", Name = "ColBalance", HeaderText = "BALANCE", FillWeight = 102, MinimumWidth = 94, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleRight } });
            dgvSchedule.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = "Status", Name = "ScheduleStatus", HeaderText = "STATUS", FillWeight = 90, MinimumWidth = 84, DefaultCellStyle = new DataGridViewCellStyle { Alignment = DataGridViewContentAlignment.MiddleCenter } });

            dgvSchedule.RowPrePaint += (s, e) =>
            {
                if (e.RowIndex < 0 || e.RowIndex >= dgvSchedule.Rows.Count) return;
                if (dgvSchedule.Rows[e.RowIndex].DataBoundItem is LoanSchedule item)
                {
                    if (item.InstallmentNo == _nextInstallmentNo)
                    {
                        using var b = new SolidBrush(Color.FromArgb(238, 241, 248)); // #EEF1F8 next due
                        e.Graphics.FillRectangle(b, e.RowBounds);
                        using var marker = new SolidBrush(UiTheme.BtnPrimaryBg);
                        e.Graphics.FillRectangle(marker, e.RowBounds.Left, e.RowBounds.Top + 2, 3, e.RowBounds.Height - 4);
                    }
                    else if (item.Status != "Paid" && item.DueDate.Date < DateTime.Today)
                    {
                        using var marker = new SolidBrush(Color.FromArgb(155, 74, 74)); // #9B4A4A overdue marker
                        e.Graphics.FillRectangle(marker, e.RowBounds.Left, e.RowBounds.Top + 2, 3, e.RowBounds.Height - 4);
                    }
                }
            };

            dgvSchedule.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = dgvSchedule.Columns[e.ColumnIndex].Name;
                var item = dgvSchedule.Rows[e.RowIndex].DataBoundItem as LoanSchedule;

                if (col == "ScheduleStatus" && item != null)
                {
                    string statusText = item.Status;
                    if (statusText != "Paid" && item.DueDate.Date < DateTime.Today) statusText = "Overdue";
                    DrawScheduleStatusPill(e, statusText);
                }
                else if (item != null && item.Status == "Paid")
                {
                    e.CellStyle!.ForeColor = UiTheme.TextMuted;
                }
            };
        }

        private static void DrawScheduleStatusPill(DataGridViewCellPaintingEventArgs e, string status)
        {
            e.PaintBackground(e.CellBounds, true);
            Color bg, fg;
            switch (status.Trim().ToLowerInvariant())
            {
                case "paid":
                    bg = Color.FromArgb(230, 242, 236); fg = Color.FromArgb(47, 107, 79); break;    // #2F6B4F on #E6F2EC
                case "overdue":
                    bg = Color.FromArgb(250, 236, 236); fg = Color.FromArgb(155, 74, 74); break;   // #9B4A4A on #FAECEC
                default:
                    bg = Color.FromArgb(247, 239, 217); fg = Color.FromArgb(138, 106, 31); break;  // #8A6A1F on #F7EFD9
            }

            int pillW = Math.Min(e.CellBounds.Width - 10, 72);
            int pillH = 22;
            var rect = new Rectangle(e.CellBounds.X + (e.CellBounds.Width - pillW) / 2, e.CellBounds.Y + (e.CellBounds.Height - pillH) / 2, pillW, pillH);
            e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = UiTheme.CreateRoundedPath(rect, 11))
            using (var brush = new SolidBrush(bg))
                e.Graphics.FillPath(brush, path);

            using var font = UiTheme.GetFont(7.8f, FontStyle.Regular);
            TextRenderer.DrawText(e.Graphics, status, font, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            e.Handled = true;
        }

        private void LoadLoans()
        {
            try
            {
                var loans = _controller.GetLoans(txtSearch.Text.Trim(), _activeStatusFilter);
                dgvLoans.DataSource = loans;

                string[] hideCols = {
                    "LoanId", "MemberId", "ApprovedBy", "RejectionReason",
                    "PrincipalAmount", "MonthlyAmortization", "TotalPayable",
                    "TotalPaid", "RemainingBalance", "ApplicationDate",
                    "ApprovedDate", "ReleaseDate", "ApprovedByName",
                    "LoanType", "MemberNo"
                };
                foreach (string c in hideCols)
                    if (dgvLoans.Columns.Contains(c)) dgvLoans.Columns[c]!.Visible = false;

                SetCol(dgvLoans, "LoanNumber", "LOAN / TYPE", 135);
                SetCol(dgvLoans, "FullName", "MEMBER", 190);
                SetCol(dgvLoans, "DisplayPrincipal", "AMOUNT", 105, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "InterestRate", "RATE %", 65, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "TermMonths", "TERM", 60, DataGridViewContentAlignment.MiddleCenter);
                SetCol(dgvLoans, "DisplayMonthly", "MONTHLY", 100, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "DisplayTotal", "TOTAL DUE", 105, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "DisplayTotalPaid", "PAID", 95, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "DisplayBalance", "BALANCE", 105, DataGridViewContentAlignment.MiddleRight);
                SetCol(dgvLoans, "Status", "STATUS", 95, DataGridViewContentAlignment.MiddleCenter);
                SetCol(dgvLoans, "DisplayAppDate", "APPLIED", 85);
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "LoanModuleForm.LoadLoans");
            }
        }

        private void SetCol(DataGridView dgv, string colName, string header, int fillWeight,
            DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft)
        {
            if (!dgv.Columns.Contains(colName)) return;
            var col = dgv.Columns[colName]!;
            col.HeaderText = header;
            col.FillWeight = fillWeight;
            col.DefaultCellStyle ??= new DataGridViewCellStyle();
            col.DefaultCellStyle.Alignment = align;
        }

        private void DgvLoans_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string colName = dgvLoans.Columns[e.ColumnIndex].Name;

            if (colName == "Status")
            {
                UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Pending");
                return;
            }

            if (dgvLoans.Rows[e.RowIndex].DataBoundItem is Loan loan)
            {
                if (colName == "LoanNumber")
                    UiTheme.DrawStackedCell(e, loan.LoanNumber, loan.LoanType, UiTheme.PrimaryBlue);
                else if (colName == "FullName")
                    UiTheme.DrawStackedCell(e, UiTheme.ToTitleCase(loan.FullName), loan.MemberNo);
            }
        }

        private void UpdateKpiCards()
        {
            try
            {
                var stats = _controller.GetSummaryStats();
                var pendingList = _controller.GetLoans("", "Pending");

                lblKpiAppsVal.Text = stats.TotalApplications.ToString("N0");
                lblKpiReleasedVal.Text = $"₱{stats.TotalReleased:N0}";
                lblKpiPendingVal.Text = $"{pendingList.Count} Review";
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "LoanModuleForm.UpdateKpiCards");
            }
        }

        private async void DgvLoans_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;
            if (dgvLoans.Rows[e.RowIndex].DataBoundItem is not Loan loan) return;

            _selectedLoan = loan;
            UpdateRolePermissions(loan);

            lblDrawerTitle.Text = $"{loan.LoanNumber} · {loan.LoanType}";
            lblDrawerSub.Text = $"{UiTheme.ToTitleCase(loan.FullName)} · {loan.MemberNo}";
            ApplyDrawerStatusPill(loan.Status);

            lblDrawerBalance.Text = loan.DisplayBalance;
            lblDrawerAmount.Text = loan.DisplayPrincipal;
            lblDrawerMonthly.Text = loan.DisplayMonthly;
            lblDrawerTotalDue.Text = loan.DisplayTotal;

            // Check cache for instant open
            if (_loanCache.TryGetValue(loan.LoanId, out var cached))
            {
                ApplyDrawerData(loan, cached.Schedule, cached.Eval);
                OpenDrawer();
                return;
            }

            // Show skeleton immediately and slide open before DB work
            bool isReleasedOrPaid = loan.Status == "Released" || loan.Status == "Fully Paid";
            pnlProgressWrap.Visible = isReleasedOrPaid;
            pnlNextPayment.Visible = isReleasedOrPaid;
            pnlGapNext.Visible = isReleasedOrPaid;
            lblScheduleEmpty.Visible = false;
            pnlTotalsBar.Visible = isReleasedOrPaid;
            dgvSchedule.Visible = false;
            pnlSkeleton.Visible = true;
            pnlScheduleHost.Height = isReleasedOrPaid ? 260 : 96;

            lblNextPayDate.Text = "Loading...";
            lblNextPayAmount.Text = "—";
            pillNextPayStatus.PillText = "Checking";
            pillNextPayStatus.FillColor = UiTheme.RowDivider;
            pillNextPayStatus.TextColor = UiTheme.TextMuted;
            pillNextPayStatus.Invalidate();

            lblCreditStanding.PillText = "CHECKING...";
            lblCreditStanding.FillColor = UiTheme.RowDivider;
            lblCreditStanding.TextColor = UiTheme.TextMuted;
            lblCreditStanding.Invalidate();
            lblCreditReason.Text = "Evaluating share capital, DTI & active loans...";
            lblCreditReason.ForeColor = UiTheme.TextMuted;
            OpenDrawer();

            int loanId = loan.LoanId;
            int memberId = loan.MemberId;
            decimal principal = loan.PrincipalAmount;
            decimal monthly = loan.MonthlyAmortization;
            decimal totalPayable = loan.TotalPayable;

            var evalTask = Task.Run(() => _controller.EvaluateMemberCredit(memberId, loanId, principal, monthly));
            var schedTask = Task.Run(() =>
            {
                var list = _controller.GetSchedule(loanId);

                // Reconcile any legacy rounding artifact on the final installment so Schedule Total == Total Due
                if (list.Count > 0)
                {
                    decimal rawSum = list.Sum(s => s.TotalDue);
                    decimal diff = totalPayable - rawSum;
                    if (diff != 0m && Math.Abs(diff) < 1m)
                    {
                        var last = list[^1];
                        last.InterestDue = Math.Max(0m, last.InterestDue + diff);
                        last.TotalDue = last.PrincipalDue + last.InterestDue;
                    }
                }

                decimal running = totalPayable;
                foreach (var item in list)
                {
                    running = Math.Max(0m, running - item.TotalDue);
                    item.RunningBalance = running;
                }
                if (list.Count > 0 && list[^1].RunningBalance < 1m)
                    list[^1].RunningBalance = 0m;
                return list;
            });

            await Task.WhenAll(evalTask, schedTask);
            var result = (schedTask.Result, evalTask.Result);
            _loanCache[loanId] = result;

            if (!IsDisposed && _selectedLoan?.LoanId == loanId)
                ApplyDrawerData(loan, result.Item1, result.Item2);
        }

        private void ApplyDrawerData(Loan loan, List<LoanSchedule> schedule, CreditEvaluationDto eval)
        {
            pnlSkeleton.Visible = false;
            bool hasSchedule = schedule.Count > 0;

            // Hide Progress & Next Payment cards for unreleased loans
            pnlProgressWrap.Visible = hasSchedule;
            pnlNextPayment.Visible = hasSchedule;
            pnlGapNext.Visible = hasSchedule;

            if (hasSchedule)
            {
                int paidCount = schedule.Count(s => s.Status == "Paid");
                int totalCount = Math.Max(schedule.Count, loan.TermMonths);
                _progressRatio = totalCount > 0 ? (float)paidCount / totalCount : 0f;
                lblProgressCount.Text = $"{paidCount} of {totalCount} payments";
                lblProgressMoney.Text = $"₱{loan.TotalPaid:N2} paid · ₱{loan.RemainingBalance:N2} remaining";
                pnlProgressBar.Invalidate();

                var next = schedule.FirstOrDefault(s => s.Status != "Paid");
                _nextInstallmentNo = next?.InstallmentNo ?? -1;

                if (next != null)
                {
                    decimal dueAmt = Math.Max(0m, next.TotalDue - next.AmountPaid);
                    lblNextPayDate.Text = $"Installment #{next.InstallmentNo} · {next.DueDate:MMM dd, yyyy}";
                    lblNextPayAmount.Text = $"₱{dueAmt:N2}";
                    int days = (next.DueDate.Date - DateTime.Today).Days;
                    if (days < 0)
                    {
                        pillNextPayStatus.PillText = $"Overdue {-days}d";
                        pillNextPayStatus.FillColor = Color.FromArgb(250, 236, 236);
                        pillNextPayStatus.TextColor = Color.FromArgb(155, 74, 74);
                    }
                    else if (days == 0)
                    {
                        pillNextPayStatus.PillText = "Due Today";
                        pillNextPayStatus.FillColor = Color.FromArgb(247, 239, 217);
                        pillNextPayStatus.TextColor = Color.FromArgb(138, 106, 31);
                    }
                    else
                    {
                        pillNextPayStatus.PillText = $"In {days} days";
                        pillNextPayStatus.FillColor = Color.FromArgb(247, 239, 217);
                        pillNextPayStatus.TextColor = Color.FromArgb(138, 106, 31);
                    }
                }
                else
                {
                    lblNextPayDate.Text = "All installments settled";
                    lblNextPayAmount.Text = "₱0.00";
                    pillNextPayStatus.PillText = "Fully Paid";
                    pillNextPayStatus.FillColor = Color.FromArgb(230, 242, 236);
                    pillNextPayStatus.TextColor = Color.FromArgb(47, 107, 79);
                }
                pillNextPayStatus.Invalidate();
            }

            // Credit Evaluation
            lblCreditStanding.PillText = eval.Standing;
            lblCreditStanding.FillColor = eval.BadgeBg;
            lblCreditStanding.TextColor = eval.BadgeFg;
            lblCreditStanding.Invalidate();

            lblCreditReason.Text = eval.Reason;
            lblCreditReason.ForeColor = eval.Standing == "ELIGIBLE" ? Color.FromArgb(47, 107, 79) : eval.BadgeFg;

            SetEvalMetric(lblEvalEquityVal, lblEvalEquityIcon, $"₱{eval.Equity:N2}", eval.EquityPass);
            SetEvalMetric(lblEvalMaxVal, lblEvalMaxIcon, $"₱{eval.MaxLoanable:N2}", eval.MaxLoanPass);
            SetEvalMetric(lblEvalDtiVal, lblEvalDtiIcon, $"{eval.Dti:0.#}%", eval.DtiPass);
            SetEvalMetric(lblEvalOtherVal, lblEvalOtherIcon, $"{eval.OtherActiveLoans}", eval.OtherLoansPass);

            // Amortization Schedule vs Empty State
            if (hasSchedule)
            {
                lblScheduleEmpty.Visible = false;
                dgvSchedule.Visible = true;
                pnlTotalsBar.Visible = true;

                decimal sumP = schedule.Sum(s => s.PrincipalDue);
                decimal sumI = schedule.Sum(s => s.InterestDue);
                decimal sumT = schedule.Sum(s => s.TotalDue);
                lblTotalsSummary.Text = $"Total Principal: ₱{sumP:N2}   ·   Total Interest: ₱{sumI:N2}   ·   Total Due: ₱{sumT:N2}";

                dgvSchedule.DataSource = schedule;
                int gridHeight = 36 + (schedule.Count * 42) + 4;
                pnlScheduleHost.Height = gridHeight + pnlTotalsBar.Height;
            }
            else
            {
                dgvSchedule.DataSource = null;
                dgvSchedule.Visible = false;
                pnlTotalsBar.Visible = false;
                lblScheduleEmpty.Visible = true;
                lblScheduleEmpty.Text = loan.Status switch
                {
                    "Rejected" => "This loan application was rejected.",
                    "Cancelled" => "This loan application was cancelled.",
                    _ => "Schedule will be generated once the loan is released."
                };
                pnlScheduleHost.Height = 96;
            }

            pnlDrawerBody.ScrollControlIntoView(pnlDrawerBody.Controls[pnlDrawerBody.Controls.Count - 1]);
        }

        private static void SetEvalMetric(Label valLbl, Label iconLbl, string value, bool pass)
        {
            valLbl.Text = value;
            iconLbl.Text = pass ? "✓" : "!";
            iconLbl.ForeColor = pass ? Color.FromArgb(47, 107, 79) : Color.FromArgb(155, 74, 74);
        }

        private void ApplyDrawerStatusPill(string status)
        {
            pillDrawerStatus.PillText = status;
            switch (status.Trim().ToLowerInvariant())
            {
                case "released":
                case "approved":
                case "fully paid":
                case "paid":
                    pillDrawerStatus.FillColor = Color.FromArgb(230, 242, 236);
                    pillDrawerStatus.TextColor = Color.FromArgb(47, 107, 79);
                    break;
                case "rejected":
                case "cancelled":
                case "overdue":
                    pillDrawerStatus.FillColor = Color.FromArgb(250, 236, 236);
                    pillDrawerStatus.TextColor = Color.FromArgb(155, 74, 74);
                    break;
                default:
                    pillDrawerStatus.FillColor = Color.FromArgb(247, 239, 217);
                    pillDrawerStatus.TextColor = Color.FromArgb(138, 106, 31);
                    break;
            }
            pillDrawerStatus.Invalidate();
        }

        private void UpdateRolePermissions(Loan? loan)
        {
            string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
            bool isTeller = role.IndexOf("Teller", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            role.IndexOf("Accountant", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isLoanOfficer = role.IndexOf("Loan", StringComparison.OrdinalIgnoreCase) >= 0;
            string status = loan?.Status ?? "";

            btnNewLoan.Visible = isTeller;

            if (isTeller)
            {
                bool canCancel = (status == "Pending");
                btnCancel.Visible = canCancel;
                btnCancel.Enabled = canCancel;
                btnApprove.Visible = false;
                btnReject.Visible = false;
                btnRelease.Visible = false;

                lblReleasedNote.Visible = (loan != null && !canCancel);
                lblReleasedNote.Text = status switch
                {
                    "Approved" => "Approved by Loan Officer — awaiting release.",
                    "Released" => "This loan has already been released.",
                    "Fully Paid" => "This loan is fully paid.",
                    "Rejected" => "This loan application was rejected.",
                    "Cancelled" => "This loan application was cancelled.",
                    _ => ""
                };
            }
            else if (isLoanOfficer)
            {
                bool isPending = (status == "Pending");
                bool isApproved = (status == "Approved");

                btnApprove.Visible = isPending;
                btnApprove.Enabled = isPending;
                btnReject.Visible = isPending;
                btnReject.Enabled = isPending;
                btnCancel.Visible = isPending;
                btnCancel.Enabled = isPending;
                btnRelease.Visible = isApproved;
                btnRelease.Enabled = isApproved;

                lblReleasedNote.Visible = (loan != null && !isPending && !isApproved);
                lblReleasedNote.Text = status switch
                {
                    "Released" => "This loan has already been released.",
                    "Fully Paid" => "This loan is fully paid.",
                    "Rejected" => "This loan application was rejected.",
                    "Cancelled" => "This loan application was cancelled.",
                    _ => ""
                };
            }
            else
            {
                btnApprove.Visible = false;
                btnReject.Visible = false;
                btnRelease.Visible = false;
                btnCancel.Visible = false;
                lblReleasedNote.Visible = (loan != null);
                lblReleasedNote.Text = loan != null ? $"View-only mode ({status})." : "";
            }
        }

        private void BtnApply_Click(object? sender, EventArgs e)
        {
            using var dlg = new LoanApplicationDialogForm();
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsConfirmed && dlg.ResultLoan != null)
            {
                try
                {
                    int userId = Session.CurrentUser?.UserId ?? 1;
                    int newId = _controller.ApplyLoan(dlg.ResultLoan, userId);
                    MessageBox.Show($"Loan application #{newId} submitted for Loan Officer approval.",
                        "Application Submitted", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    LoadLoans();
                    UpdateKpiCards();
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "LoanModuleForm.BtnApply");
                    MessageBox.Show($"Failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnApprove_Click(object? sender, EventArgs e)
        {
            if (_selectedLoan == null) return;
            if (MessageBox.Show($"Approve {_selectedLoan.LoanNumber} ({UiTheme.ToTitleCase(_selectedLoan.FullName)}) for {_selectedLoan.DisplayPrincipal}?",
                "Confirm Approval", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try
                {
                    _controller.ApproveLoan(_selectedLoan.LoanId, Session.CurrentUser?.UserId ?? 1);
                    _loanCache.Remove(_selectedLoan.LoanId);
                    LoadLoans();
                    UpdateKpiCards();
                    CloseDrawer();
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "LoanModuleForm.BtnApprove");
                    MessageBox.Show($"Failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnReject_Click(object? sender, EventArgs e)
        {
            if (_selectedLoan == null) return;
            string reason = Microsoft.VisualBasic.Interaction.InputBox($"Enter rejection reason for {_selectedLoan.LoanNumber}:", "Reject Loan");
            if (!string.IsNullOrWhiteSpace(reason))
            {
                try
                {
                    _controller.RejectLoan(_selectedLoan.LoanId, reason, Session.CurrentUser?.UserId ?? 1);
                    _loanCache.Remove(_selectedLoan.LoanId);
                    LoadLoans();
                    UpdateKpiCards();
                    CloseDrawer();
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "LoanModuleForm.BtnReject");
                    MessageBox.Show($"Failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnRelease_Click(object? sender, EventArgs e)
        {
            if (_selectedLoan == null) return;
            if (MessageBox.Show($"Release proceeds for {_selectedLoan.LoanNumber} and generate {_selectedLoan.TermMonths}-month schedule?",
                "Confirm Release", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                try
                {
                    _controller.ReleaseLoan(_selectedLoan.LoanId, Session.CurrentUser?.UserId ?? 1);
                    _loanCache.Remove(_selectedLoan.LoanId);
                    LoadLoans();
                    UpdateKpiCards();
                    CloseDrawer();
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "LoanModuleForm.BtnRelease");
                    MessageBox.Show($"Failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private void BtnCancel_Click(object? sender, EventArgs e)
        {
            if (_selectedLoan == null) return;
            if (MessageBox.Show($"Cancel pending loan {_selectedLoan.LoanNumber}?", "Confirm Cancel",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                try
                {
                    _controller.CancelApplication(_selectedLoan.LoanId);
                    _loanCache.Remove(_selectedLoan.LoanId);
                    LoadLoans();
                    UpdateKpiCards();
                    CloseDrawer();
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "LoanModuleForm.BtnCancel");
                    MessageBox.Show($"Failed: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }
        }

        private class DimOverlayPanel : Panel
        {
            private Bitmap? _snapshot;

            public DimOverlayPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
                BackColor = UiTheme.CanvasBg;
            }

            public void CaptureWorkspace(Control workspace)
            {
                _snapshot?.Dispose();
                _snapshot = null;
                if (workspace.Width <= 0 || workspace.Height <= 0) return;

                try
                {
                    var bmp = new Bitmap(workspace.Width, workspace.Height);
                    workspace.DrawToBitmap(bmp, new Rectangle(0, 0, workspace.Width, workspace.Height));
                    _snapshot = bmp;
                }
                catch
                {
                    _snapshot = null;
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (_snapshot != null)
                    e.Graphics.DrawImageUnscaled(_snapshot, 0, 0);
                else
                    base.OnPaint(e);

                using var b = new SolidBrush(Color.FromArgb(64, 15, 23, 42));
                e.Graphics.FillRectangle(b, ClientRectangle);
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    _snapshot?.Dispose();
                    _snapshot = null;
                }
                base.Dispose(disposing);
            }
        }
    }
}
