using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using KrCoop.Controllers;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Forms
{
    public class PaymentManagementForm : Form
    {
        private readonly PaymentManagementController _controller = new PaymentManagementController();

        private Label lblCardUpcoming = null!, lblSubUpcoming = null!;
        private Label lblCardGrace = null!, lblSubGrace = null!;
        private Label lblCardOverdue = null!, lblSubOverdue = null!;
        private Label lblCardPenalties = null!, lblSubPenalties = null!;
        private Label lblCardDue7Days = null!, lblSubDue7Days = null!;

        private int _activeTabIndex = 0;
        private UnderlineTabButton btnTabMonitor = null!, btnTabPenalties = null!, btnTabNotif = null!;
        private Panel pnlTabHost = null!;
        private Panel pnlTabMonitor = null!, pnlTabPenalties = null!, pnlTabNotif = null!;
        private TextBox txtSearch = null!;
        private ComboBox cboDateRange = null!;
        private System.Windows.Forms.Timer _searchDebounce = null!;

        // Tab 1: Schedule Monitor
        private DataGridView dgvMonitor = null!;
        private string _monitorFilter = "All";
        private readonly List<Button> _monitorChips = new();
        private int _hoveredMonitorRow = -1;

        // Tab 2: Penalties
        private DataGridView dgvPenalties = null!;
        private string _penaltyFilter = "All";
        private readonly List<Button> _penaltyChips = new();
        private ModernActionButton btnWaivePenalty = null!;
        private ModernActionButton btnReversePenalty = null!;

        // Tab 3: Notifications
        private DataGridView dgvNotifications = null!;
        private string _notifFilter = "All";
        private readonly List<Button> _notifChips = new();
        private ModernActionButton btnMarkRead = null!;
        private ModernActionButton btnMarkAllRead = null!;

        // Slide-over Detail Drawer + Skeleton Overlay
        private Panel pnlDrawer = null!;
        private Label lblDrawerLoan = null!, lblDrawerMember = null!, lblDrawerDetails = null!;
        private SoftPillBadge pillDrawerStatus = null!;
        private System.Windows.Forms.Timer _drawerAnimTimer = null!;
        private int _drawerTargetWidth = 400;
        private InstallmentMonitorRow? _drawerRow;
        private Panel pnlSkeleton = null!;

        private ModernActionButton btnRunAutomation = null!;
        private ModernActionButton btnPolicy = null!;

        public PaymentManagementForm()
        {
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && pnlDrawer != null && pnlDrawer.Visible)
                {
                    CloseDrawer();
                    e.Handled = true;
                    return;
                }
                if (e.Control && e.Shift && e.KeyCode == Keys.D)
                {
                    e.Handled = true;
                    _ = OpenSimulateDialogAsync();
                }
            };
            _searchDebounce = new System.Windows.Forms.Timer { Interval = 220 };
            _searchDebounce.Tick += (s, e) =>
            {
                _searchDebounce.Stop();
                RefreshActiveTab();
            };
            BuildUi();
            LoadAllData();
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Payment Monitoring, Penalties & Notifications";
            this.Size = new Size(1260, 780);
            this.MinimumSize = new Size(920, 620);
            this.BackColor = UiTheme.Tokens.Canvas;

            string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
            bool isAdminOrManager = role.Contains("Admin", StringComparison.OrdinalIgnoreCase)
                                 || role.Contains("Manager", StringComparison.OrdinalIgnoreCase);
            bool isAdmin = role.Contains("Admin", StringComparison.OrdinalIgnoreCase);

            var flpHeaderActions = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.Tokens.Surface,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };

            btnRunAutomation = new ModernActionButton
            {
                Text = "Run Automation",
                Variant = ActionButtonVariant.Primary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, 0, isAdmin ? UiTheme.Tokens.Space8 : 0, 0)
            };
            btnRunAutomation.Click += async (s, e) => await RunAutomationNowAsync();

            btnPolicy = new ModernActionButton
            {
                Text = "Penalty Policy",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0),
                Visible = isAdmin
            };
            btnPolicy.Click += (s, e) => OpenPolicyDialog();

            flpHeaderActions.Controls.Add(btnRunAutomation);
            flpHeaderActions.Controls.Add(btnPolicy);

            var pnlHeader = UiTheme.CreateLightHeader(
                "Payment Monitoring, Penalties & Notifications",
                "Track upcoming dues, 3-day grace period, automated penalties & member reminders",
                flpHeaderActions);

            var pnlWorkspace = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(24, 14, 24, 18)
            };

            // 5 Summary Cards (Labels Left, Numerical Values Right)
            var tlpCards = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 100,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 12)
            };
            for (int i = 0; i < 5; i++)
                tlpCards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

            tlpCards.Controls.Add(CreateRightAlignedSummaryCard("UPCOMING PAYMENTS", UiTheme.Tokens.Primary, out lblCardUpcoming, out lblSubUpcoming, 0), 0, 0);
            tlpCards.Controls.Add(CreateRightAlignedSummaryCard("WITHIN GRACE PERIOD", UiTheme.AmberText, out lblCardGrace, out lblSubGrace, 1), 1, 0);
            tlpCards.Controls.Add(CreateRightAlignedSummaryCard("OVERDUE PAYMENTS", UiTheme.RedDanger, out lblCardOverdue, out lblSubOverdue, 2), 2, 0);
            tlpCards.Controls.Add(CreateRightAlignedSummaryCard("PENALTIES COLLECTED", UiTheme.EmeraldText, out lblCardPenalties, out lblSubPenalties, 3), 3, 0);
            tlpCards.Controls.Add(CreateRightAlignedSummaryCard("DUE IN NEXT 7 DAYS", UiTheme.Tokens.TextStrong, out lblCardDue7Days, out lblSubDue7Days, 4), 4, 0);

            // Main Card with Integrated Toolbar, Underline Tabs & Skeleton/Drawer
            var pnlMainCard = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(18, 12, 18, 14)
            };

            var pnlSegBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 44,
                BackColor = UiTheme.Tokens.Surface,
                Padding = new Padding(0)
            };
            pnlSegBar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.Tokens.Border, 1);
                e.Graphics.DrawLine(pen, 0, pnlSegBar.Height - 1, pnlSegBar.Width, pnlSegBar.Height - 1);
            };

            var flpSeg = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.Tokens.Surface,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            btnTabMonitor = new UnderlineTabButton("Schedule Monitor", true);
            btnTabPenalties = new UnderlineTabButton("Penalties & Waivers", false);
            btnTabNotif = new UnderlineTabButton("Notifications", false) { Margin = new Padding(0) };

            btnTabMonitor.Click += (s, e) => SwitchTab(0);
            btnTabPenalties.Click += (s, e) => SwitchTab(1);
            btnTabNotif.Click += (s, e) => SwitchTab(2);

            flpSeg.Controls.AddRange(new Control[] { btnTabMonitor, btnTabPenalties, btnTabNotif });
            pnlSegBar.Controls.Add(flpSeg);

            // Integrated Search + Date Range + Export CSV Toolbar
            var pnlCardToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = UiTheme.Tokens.Surface,
                Padding = new Padding(0, 8, 0, 2)
            };
            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search member, ID, or loan number...", false, 300, 34, UiTheme.Tokens.Canvas);
            pnlSearch.Dock = DockStyle.Left;
            txtSearch.TextChanged += (s, e) =>
            {
                _searchDebounce.Stop();
                _searchDebounce.Start();
            };

            var flpRightTools = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.Tokens.Surface,
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            cboDateRange = new ComboBox
            {
                Width = 140,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UiTheme.GetFont(9f),
                Margin = new Padding(0, 4, 8, 0)
            };
            cboDateRange.Items.AddRange(new object[] { "All Dates", "Next 7 Days", "Next 30 Days", "Overdue Only" });
            cboDateRange.SelectedIndex = 0;
            cboDateRange.SelectedIndexChanged += (s, e) => RefreshActiveTab();

            var btnExportCsv = new ModernActionButton
            {
                Text = "Export CSV",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0)
            };
            btnExportCsv.Click += (s, e) => ExportCurrentTabCsv();

            flpRightTools.Controls.Add(cboDateRange);
            flpRightTools.Controls.Add(btnExportCsv);
            pnlCardToolbar.Controls.Add(pnlSearch);
            pnlCardToolbar.Controls.Add(flpRightTools);

            pnlTabHost = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Tokens.Surface };

            // TAB 1: Schedule Monitor
            pnlTabMonitor = new Panel { Dock = DockStyle.Fill, BackColor = UiTheme.Tokens.Surface, Padding = new Padding(0, 8, 0, 0) };
            var pnlMonBar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = UiTheme.Tokens.Surface, Padding = new Padding(0, 2, 0, 8) };
            var flpMonChips = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
            AddChip(flpMonChips, _monitorChips, "All", true, f => { _monitorFilter = f; LoadMonitorGrid(); }, 78);
            AddChip(flpMonChips, _monitorChips, "Upcoming", false, f => { _monitorFilter = f; LoadMonitorGrid(); }, 104);
            AddChip(flpMonChips, _monitorChips, "Within Grace Period", false, f => { _monitorFilter = f; LoadMonitorGrid(); }, 166);
            AddChip(flpMonChips, _monitorChips, "Overdue", false, f => { _monitorFilter = f; LoadMonitorGrid(); }, 96);
            AddChip(flpMonChips, _monitorChips, "Penalty Applied", false, f => { _monitorFilter = f; LoadMonitorGrid(); }, 138);
            AddChip(flpMonChips, _monitorChips, "Paid", false, f => { _monitorFilter = f; LoadMonitorGrid(); }, 76);
            pnlMonBar.Controls.Add(flpMonChips);

            dgvMonitor = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvMonitor, 50);
            dgvMonitor.CellMouseEnter += (s, e) =>
            {
                if (_hoveredMonitorRow != e.RowIndex)
                {
                    _hoveredMonitorRow = e.RowIndex;
                    dgvMonitor.Invalidate();
                }
            };
            dgvMonitor.MouseLeave += (s, e) => { _hoveredMonitorRow = -1; dgvMonitor.Invalidate(); };
            dgvMonitor.CellFormatting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.CellStyle == null) return;
                if (dgvMonitor.Rows[e.RowIndex].DataBoundItem is InstallmentMonitorRow row && row.MonitorStatus == "Paid")
                    e.CellStyle.ForeColor = UiTheme.Tokens.TextFaint;
            };
            dgvMonitor.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = dgvMonitor.Columns[e.ColumnIndex].Name;
                if (col == "MonitorStatus")
                    DrawPaymentStatusPill(e, e.Value?.ToString() ?? "");
                else if (col == "MemberName" && dgvMonitor.Rows[e.RowIndex].DataBoundItem is InstallmentMonitorRow row)
                    UiTheme.DrawStackedCell(e, row.MemberName, row.MemberNo, row.MonitorStatus == "Paid" ? UiTheme.Tokens.TextFaint : null);
                else if (col == "ActionCol")
                {
                    e.PaintBackground(e.CellBounds, true);
                    bool hovered = e.RowIndex == _hoveredMonitorRow;
                    Color fg = hovered ? UiTheme.Tokens.Primary : UiTheme.Tokens.TextMuted;
                    TextRenderer.DrawText(e.Graphics!, "Details ›", UiTheme.GetFont(8.5f, hovered ? FontStyle.Bold : FontStyle.Regular),
                        e.CellBounds, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                    e.Handled = true;
                }
            };
            dgvMonitor.CellClick += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                if (dgvMonitor.Rows[e.RowIndex].DataBoundItem is InstallmentMonitorRow row)
                    OpenDrawer(row);
            };
            pnlTabMonitor.Controls.Add(dgvMonitor);
            pnlTabMonitor.Controls.Add(pnlMonBar);
            dgvMonitor.BringToFront();

            // TAB 2: Penalties
            pnlTabPenalties = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0, 8, 0, 0), Visible = false };
            var pnlPenBar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.White, Padding = new Padding(0, 2, 0, 8) };
            var flpPenChips = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
            AddChip(flpPenChips, _penaltyChips, "All", true, f => { _penaltyFilter = f; LoadPenaltiesGrid(); });
            AddChip(flpPenChips, _penaltyChips, "Unpaid", false, f => { _penaltyFilter = f; LoadPenaltiesGrid(); });
            AddChip(flpPenChips, _penaltyChips, "Paid", false, f => { _penaltyFilter = f; LoadPenaltiesGrid(); });
            AddChip(flpPenChips, _penaltyChips, "Waived", false, f => { _penaltyFilter = f; LoadPenaltiesGrid(); });
            AddChip(flpPenChips, _penaltyChips, "Reversed", false, f => { _penaltyFilter = f; LoadPenaltiesGrid(); });

            var flpPenActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            btnWaivePenalty = new ModernActionButton
            {
                Text = "Waive Penalty",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Visible = isAdminOrManager,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnWaivePenalty.Click += (s, e) => AdjustSelectedPenalty("Waived");

            btnReversePenalty = new ModernActionButton
            {
                Text = "Reverse Penalty",
                Variant = ActionButtonVariant.OutlineDanger,
                ButtonSize = ActionButtonSize.Small,
                Visible = isAdminOrManager,
                Enabled = false
            };
            btnReversePenalty.Click += (s, e) => AdjustSelectedPenalty("Reversed");

            flpPenActions.Controls.Add(btnWaivePenalty);
            flpPenActions.Controls.Add(btnReversePenalty);
            pnlPenBar.Controls.Add(flpPenChips);
            pnlPenBar.Controls.Add(flpPenActions);

            dgvPenalties = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvPenalties, 50);
            dgvPenalties.SelectionChanged += (s, e) => UpdatePenaltyButtons();
            dgvPenalties.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = dgvPenalties.Columns[e.ColumnIndex].Name;
                if (col == "Status")
                    DrawPaymentStatusPill(e, e.Value?.ToString() ?? "");
                else if (col == "MemberName" && dgvPenalties.Rows[e.RowIndex].DataBoundItem is LoanPenaltyRecord row)
                    UiTheme.DrawStackedCell(e, row.MemberName, row.MemberNo);
            };
            pnlTabPenalties.Controls.Add(dgvPenalties);
            pnlTabPenalties.Controls.Add(pnlPenBar);
            dgvPenalties.BringToFront();

            // TAB 3: Notifications
            pnlTabNotif = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new Padding(0, 8, 0, 0), Visible = false };
            var pnlNotifBar = new Panel { Dock = DockStyle.Top, Height = 42, BackColor = Color.White, Padding = new Padding(0, 2, 0, 8) };
            var flpNotifChips = new FlowLayoutPanel { Dock = DockStyle.Left, AutoSize = true, WrapContents = false };
            AddChip(flpNotifChips, _notifChips, "All", true, f => { _notifFilter = f; LoadNotificationsGrid(); });
            AddChip(flpNotifChips, _notifChips, "Unread", false, f => { _notifFilter = f; LoadNotificationsGrid(); });
            AddChip(flpNotifChips, _notifChips, "Read", false, f => { _notifFilter = f; LoadNotificationsGrid(); });

            var flpNotifActions = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false };
            btnMarkRead = new ModernActionButton
            {
                Text = "Mark Read",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Enabled = false,
                Margin = new Padding(0, 0, 8, 0)
            };
            btnMarkRead.Click += (s, e) => MarkSelectedNotificationRead();

            btnMarkAllRead = new ModernActionButton
            {
                Text = "Mark All Read",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.Small
            };
            btnMarkAllRead.Click += (s, e) =>
            {
                _controller.MarkAllNotificationsRead();
                LoadNotificationsGrid();
            };

            flpNotifActions.Controls.Add(btnMarkRead);
            flpNotifActions.Controls.Add(btnMarkAllRead);
            pnlNotifBar.Controls.Add(flpNotifChips);
            pnlNotifBar.Controls.Add(flpNotifActions);

            dgvNotifications = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvNotifications, 52);
            dgvNotifications.SelectionChanged += (s, e) =>
            {
                var row = dgvNotifications.CurrentRow?.DataBoundItem as PaymentNotificationRecord;
                btnMarkRead.Enabled = row != null && !row.IsRead;
            };
            dgvNotifications.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = dgvNotifications.Columns[e.ColumnIndex].Name;
                if (col == "PaymentStatus")
                    DrawPaymentStatusPill(e, e.Value?.ToString() ?? "");
                else if (col == "MemberName" && dgvNotifications.Rows[e.RowIndex].DataBoundItem is PaymentNotificationRecord row)
                    UiTheme.DrawStackedCell(e, row.MemberName, row.MemberNo);
            };
            pnlTabNotif.Controls.Add(dgvNotifications);
            pnlTabNotif.Controls.Add(pnlNotifBar);
            dgvNotifications.BringToFront();

            pnlTabHost.Controls.AddRange(new Control[] { pnlTabMonitor, pnlTabPenalties, pnlTabNotif });
            BuildSkeletonOverlay();
            pnlMainCard.Controls.Add(pnlTabHost);
            pnlMainCard.Controls.Add(pnlCardToolbar);
            pnlMainCard.Controls.Add(pnlSegBar);
            pnlTabHost.BringToFront();

            pnlWorkspace.Controls.Add(pnlMainCard);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlMainCard.BringToFront();

            BuildSlideOverDrawer();
            this.Controls.Add(pnlDrawer);
            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();
            pnlDrawer.BringToFront();
        }

        private Panel CreateRightAlignedSummaryCard(string label, Color accent, out Label valLbl, out Label subLbl, int index)
        {
            var card = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : 6, 0, index == 4 ? 0 : 6, 0),
                Padding = new Padding(14, 10, 14, 10)
            };

            var lblTitle = new Label
            {
                Text = label,
                Font = UiTheme.GetFont(7.4f, FontStyle.Bold),
                ForeColor = UiTheme.Tokens.TextMuted,
                Dock = DockStyle.Top,
                Height = 18,
                TextAlign = ContentAlignment.TopLeft,
                UseMnemonic = false
            };

            subLbl = new Label
            {
                Text = "0 records",
                Font = UiTheme.GetFont(7.8f),
                ForeColor = UiTheme.Tokens.TextMuted,
                Dock = DockStyle.Bottom,
                Height = 16,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            valLbl = new Label
            {
                Text = "₱0.00",
                Font = UiTheme.GetNumericFont(16f, FontStyle.Bold),
                ForeColor = UiTheme.Tokens.TextFaint,
                Tag = accent,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true,
                UseMnemonic = false
            };

            card.Controls.Add(valLbl);
            card.Controls.Add(lblTitle);
            card.Controls.Add(subLbl);
            valLbl.BringToFront();
            return card;
        }

        private void AddChip(FlowLayoutPanel host, List<Button> group, string text, bool selected, Action<string> onSelect, int width = 88)
        {
            var chip = UiTheme.CreateFilterChip(text, selected, width, 30);
            chip.Tag = text;
            chip.Margin = new Padding(0, 0, 6, 0);
            chip.Click += (s, e) =>
            {
                foreach (var c in group) UiTheme.ApplyFilterChipStyle(c, c == chip);
                onSelect(chip.Tag?.ToString() ?? text);
            };
            group.Add(chip);
            host.Controls.Add(chip);
        }

        private void LoadAllData()
        {
            LoadSummaryCards();
            LoadMonitorGrid();
            LoadPenaltiesGrid();
            LoadNotificationsGrid();
        }

        private void SwitchTab(int index)
        {
            _activeTabIndex = index;
            pnlTabMonitor.Visible = (index == 0);
            pnlTabPenalties.Visible = (index == 1);
            pnlTabNotif.Visible = (index == 2);

            btnTabMonitor.IsActive = (index == 0);
            btnTabPenalties.IsActive = (index == 1);
            btnTabNotif.IsActive = (index == 2);

            RefreshActiveTab();
        }

        private void RefreshActiveTab()
        {
            if (_activeTabIndex == 0) LoadMonitorGrid();
            else if (_activeTabIndex == 1) LoadPenaltiesGrid();
            else LoadNotificationsGrid();
        }

        private static void SetKpiAmount(Label valLbl, decimal amount)
        {
            valLbl.Text = $"₱{amount:N2}";
            Color semantic = valLbl.Tag is Color c ? c : UiTheme.Tokens.TextStrong;
            valLbl.ForeColor = amount == 0m ? UiTheme.Tokens.TextFaint : semantic;
        }

        private void LoadSummaryCards()
        {
            var s = _controller.GetMonitoringSummary();
            SetKpiAmount(lblCardUpcoming, s.UpcomingAmount);
            lblSubUpcoming.Text = $"{s.UpcomingCount} installment(s)";

            SetKpiAmount(lblCardGrace, s.GraceAmount);
            lblSubGrace.Text = $"{s.GraceCount} in grace period";

            SetKpiAmount(lblCardOverdue, s.OverdueAmount);
            lblSubOverdue.Text = $"{s.OverdueCount} overdue";

            SetKpiAmount(lblCardPenalties, s.PenaltiesCollected);
            lblSubPenalties.Text = $"{s.UnpaidPenaltiesCount} unpaid penalty(ies)";

            DateTime today = PaymentAutomationService.GetManilaToday();
            var due7 = _controller.GetInstallmentMonitorList("All", "")
                .Where(r => r.MonitorStatus != "Paid" && r.DueDate.Date >= today && r.DueDate.Date <= today.AddDays(7))
                .ToList();
            decimal due7Amt = due7.Sum(r => r.TotalPayable);
            SetKpiAmount(lblCardDue7Days, due7Amt);
            lblSubDue7Days.Text = $"{due7.Count} due within 7 days";
        }

        private void LoadMonitorGrid()
        {
            var allRows = _controller.GetInstallmentMonitorList("All", txtSearch.Text);

            // Update chip counts
            foreach (var chip in _monitorChips)
            {
                string key = chip.Tag?.ToString() ?? "All";
                int count = key == "All"
                    ? allRows.Count
                    : allRows.Count(r => string.Equals(r.MonitorStatus, key, StringComparison.OrdinalIgnoreCase));
                chip.Text = $"{key} ({count})";
                int measured = TextRenderer.MeasureText(chip.Text, chip.Font).Width + 24;
                chip.Width = Math.Max(74, measured);
            }

            IEnumerable<InstallmentMonitorRow> filtered = _monitorFilter == "All"
                ? allRows
                : allRows.Where(r => string.Equals(r.MonitorStatus, _monitorFilter, StringComparison.OrdinalIgnoreCase));

            DateTime today = PaymentAutomationService.GetManilaToday();
            string range = cboDateRange?.SelectedItem?.ToString() ?? "All Dates";
            if (range == "Next 7 Days")
                filtered = filtered.Where(r => r.DueDate.Date >= today && r.DueDate.Date <= today.AddDays(7));
            else if (range == "Next 30 Days")
                filtered = filtered.Where(r => r.DueDate.Date >= today && r.DueDate.Date <= today.AddDays(30));
            else if (range == "Overdue Only")
                filtered = filtered.Where(r => r.MonitorStatus != "Paid" && r.DueDate.Date < today);

            var list = filtered.ToList();
            dgvMonitor.DataSource = list;

            if (!dgvMonitor.Columns.Contains("ActionCol"))
            {
                dgvMonitor.Columns.Add(new DataGridViewTextBoxColumn
                {
                    Name = "ActionCol",
                    HeaderText = "",
                    ReadOnly = true,
                    SortMode = DataGridViewColumnSortMode.NotSortable
                });
            }

            foreach (string c in new[] { "ScheduleId", "LoanId", "MemberId", "DaysOffset", "MemberNo", "AmountPaid" })
                if (dgvMonitor.Columns.Contains(c)) dgvMonitor.Columns[c]!.Visible = false;

            SetCol(dgvMonitor, "LoanNumber", "LOAN NO", 92);
            SetCol(dgvMonitor, "MemberName", "MEMBER", 180);
            SetCol(dgvMonitor, "InstallmentNo", "INST #", 50, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvMonitor, "DueDate", "DUE DATE", 96, DataGridViewContentAlignment.MiddleLeft, "MMM dd, yyyy");
            SetCol(dgvMonitor, "OriginalDue", "INSTALLMENT", 94, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvMonitor, "OutstandingBalance", "OUTSTANDING", 96, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvMonitor, "UnpaidPenalty", "PENALTY", 84, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvMonitor, "TotalPayable", "TOTAL PAYABLE", 104, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvMonitor, "MonitorStatus", "STATUS", 122, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvMonitor, "ActionCol", "", 68, DataGridViewContentAlignment.MiddleCenter);
            if (dgvMonitor.Columns.Contains("ActionCol"))
                dgvMonitor.Columns["ActionCol"]!.DisplayIndex = dgvMonitor.Columns.Count - 1;
        }

        private void LoadPenaltiesGrid()
        {
            var list = _controller.GetPenalties(_penaltyFilter, txtSearch.Text);
            dgvPenalties.DataSource = list;

            foreach (string c in new[] { "PenaltyId", "MemberId", "LoanId", "ScheduleId", "MemberNo", "OriginalAmountDue", "PenaltyDate", "DatePaid" })
                if (dgvPenalties.Columns.Contains(c)) dgvPenalties.Columns[c]!.Visible = false;

            SetCol(dgvPenalties, "LoanNumber", "LOAN NO", 92);
            SetCol(dgvPenalties, "MemberName", "MEMBER", 170);
            SetCol(dgvPenalties, "InstallmentNo", "INST #", 50, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvPenalties, "DueDate", "DUE DATE", 90, DataGridViewContentAlignment.MiddleLeft, "MMM dd, yyyy");
            SetCol(dgvPenalties, "OutstandingBalanceAtAssessment", "BASIS BAL.", 92, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvPenalties, "PenaltyAmount", "PENALTY", 86, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvPenalties, "Status", "STATUS", 90, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvPenalties, "AdjustmentReason", "ADJUSTMENT REASON", 160);
            SetCol(dgvPenalties, "AdjustedByName", "ADJUSTED BY", 100);
            UpdatePenaltyButtons();
        }

        private void LoadNotificationsGrid()
        {
            var list = _controller.GetNotifications(_notifFilter, txtSearch.Text);
            int unreadCount = _controller.GetNotifications("Unread", "").Count;
            btnTabNotif.Text = unreadCount > 0 ? $"Notifications ({unreadCount})" : "Notifications";
            dgvNotifications.DataSource = list;

            foreach (string c in new[] { "NotificationId", "MemberId", "LoanId", "ScheduleId", "NotificationType", "DaysOffset", "MemberNo", "CreatedAt" })
                if (dgvNotifications.Columns.Contains(c)) dgvNotifications.Columns[c]!.Visible = false;

            SetCol(dgvNotifications, "LoanNumber", "LOAN NO", 88);
            SetCol(dgvNotifications, "MemberName", "MEMBER", 160);
            SetCol(dgvNotifications, "Title", "REMINDER", 135);
            SetCol(dgvNotifications, "Message", "DETAILS", 280);
            SetCol(dgvNotifications, "AmountDue", "AMOUNT DUE", 90, DataGridViewContentAlignment.MiddleRight, "₱#,##0.00");
            SetCol(dgvNotifications, "DueDate", "DUE DATE", 88, DataGridViewContentAlignment.MiddleLeft, "MMM dd, yyyy");
            SetCol(dgvNotifications, "PaymentStatus", "STATUS", 114, DataGridViewContentAlignment.MiddleCenter);
            SetCol(dgvNotifications, "IsRead", "READ", 48, DataGridViewContentAlignment.MiddleCenter);
        }

        private void UpdatePenaltyButtons()
        {
            var sel = dgvPenalties.CurrentRow?.DataBoundItem as LoanPenaltyRecord;
            bool canAdjust = sel != null && sel.Status == "Unpaid";
            btnWaivePenalty.Enabled = canAdjust;
            btnReversePenalty.Enabled = canAdjust;
        }

        private void AdjustSelectedPenalty(string targetStatus)
        {
            if (dgvPenalties.CurrentRow?.DataBoundItem is not LoanPenaltyRecord pen) return;

            string verb = targetStatus == "Waived" ? "Waive" : "Reverse";
            string reason = Microsoft.VisualBasic.Interaction.InputBox(
                $"Enter reason to {verb.ToLowerInvariant()} penalty of ₱{pen.PenaltyAmount:N2} on {pen.LoanNumber} ({pen.MemberName}):",
                $"{verb} Penalty");

            if (string.IsNullOrWhiteSpace(reason)) return;

            try
            {
                _controller.AdjustPenalty(pen.PenaltyId, targetStatus, reason, Session.CurrentUser?.UserId ?? 1);
                LoadAllData();
                UiTheme.ShowToast(this, $"Penalty marked as {targetStatus} and recorded in Audit Logs.");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Could not update penalty: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void MarkSelectedNotificationRead()
        {
            if (dgvNotifications.CurrentRow?.DataBoundItem is not PaymentNotificationRecord notif) return;
            _controller.MarkNotificationRead(notif.NotificationId);
            LoadNotificationsGrid();
            UiTheme.ShowToast(this, "Notification marked as read.");
        }

        private async System.Threading.Tasks.Task RunAutomationNowAsync()
        {
            btnRunAutomation.Enabled = false;
            btnRunAutomation.Text = "Running...";
            ShowSkeleton(true);
            try
            {
                var res = await _controller.RunAutomationAsync();
                LoadAllData();
                UiTheme.ShowToast(this, res.Summary);
            }
            finally
            {
                ShowSkeleton(false);
                btnRunAutomation.Text = "Run Automation";
                btnRunAutomation.Enabled = true;
            }
        }

        private void OpenPolicyDialog()
        {
            var current = _controller.GetPolicy();
            using var dlg = new Form
            {
                Text = "Configure Grace Period & Penalty Policy",
                Size = new Size(440, 350),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White
            };

            var cboType = new ComboBox { Location = new Point(24, 42), Width = 376, DropDownStyle = ComboBoxStyle.DropDownList };
            cboType.Items.AddRange(new object[] { "Percentage", "Fixed" });
            cboType.SelectedItem = current.PenaltyType;

            var nudRate = new NumericUpDown { Location = new Point(24, 100), Width = 376, DecimalPlaces = 2, Maximum = 100000m, Value = current.PenaltyRateOrAmount };
            var nudGrace = new NumericUpDown { Location = new Point(24, 158), Width = 376, DecimalPlaces = 0, Minimum = 0, Maximum = 30, Value = current.GracePeriodDays };

            var cboBasis = new ComboBox { Location = new Point(24, 216), Width = 376, DropDownStyle = ComboBoxStyle.DropDownList };
            cboBasis.Items.AddRange(new object[] { "RemainingBalance", "OriginalInstallment" });
            cboBasis.SelectedItem = current.PenaltyBasis;

            dlg.Controls.Add(new Label { Text = "Penalty Type:", Location = new Point(24, 22), AutoSize = true, Font = UiTheme.GetFont(8.5f, FontStyle.Bold) });
            dlg.Controls.Add(cboType);
            dlg.Controls.Add(new Label { Text = "Penalty Rate (%) or Fixed Amount (₱):", Location = new Point(24, 80), AutoSize = true, Font = UiTheme.GetFont(8.5f, FontStyle.Bold) });
            dlg.Controls.Add(nudRate);
            dlg.Controls.Add(new Label { Text = "Grace Period (Calendar Days):", Location = new Point(24, 138), AutoSize = true, Font = UiTheme.GetFont(8.5f, FontStyle.Bold) });
            dlg.Controls.Add(nudGrace);
            dlg.Controls.Add(new Label { Text = "Percentage Calculation Basis:", Location = new Point(24, 196), AutoSize = true, Font = UiTheme.GetFont(8.5f, FontStyle.Bold) });
            dlg.Controls.Add(cboBasis);

            var btnSave = new ModernActionButton { Text = "Save Policy", Variant = ActionButtonVariant.Primary, Location = new Point(276, 260) };
            var btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Location = new Point(176, 260) };
            btnCancel.Click += (s, e) => dlg.Close();
            btnSave.Click += (s, e) =>
            {
                try
                {
                    _controller.SavePolicy(new PenaltyPolicy
                    {
                        PenaltyType = cboType.SelectedItem?.ToString() ?? "Percentage",
                        PenaltyRateOrAmount = nudRate.Value,
                        GracePeriodDays = (int)nudGrace.Value,
                        PenaltyBasis = cboBasis.SelectedItem?.ToString() ?? "RemainingBalance"
                    });
                    dlg.DialogResult = DialogResult.OK;
                    dlg.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "Invalid Policy", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            };
            dlg.Controls.Add(btnCancel);
            dlg.Controls.Add(btnSave);

            if (dlg.ShowDialog(this) == DialogResult.OK)
                LoadAllData();
        }

        private async System.Threading.Tasks.Task OpenSimulateDialogAsync()
        {
            if (dgvMonitor.CurrentRow?.DataBoundItem is not InstallmentMonitorRow row || row.MonitorStatus == "Paid")
            {
                MessageBox.Show("Please select an unpaid installment row in the Schedule Monitor tab first.",
                    "Select Unpaid Installment", MessageBoxButtons.OK, MessageBoxIcon.Information);
                SwitchTab(0);
                return;
            }

            using var dlg = new Form
            {
                Text = "Test Due Date / Grace Period / Penalty",
                Size = new Size(440, 220),
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = Color.White
            };

            dlg.Controls.Add(new Label
            {
                Text = $"Selected: {row.LoanNumber} · Installment #{row.InstallmentNo} ({row.MemberName})",
                Location = new Point(22, 18),
                Size = new Size(380, 22),
                Font = UiTheme.GetFont(8.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark
            });

            var cboStage = new ComboBox
            {
                Location = new Point(22, 52),
                Width = 380,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = UiTheme.GetFont(9f)
            };
            var stages = new (string Label, int Offset)[]
            {
                ("3 Days Before Due Date (First Reminder)", 3),
                ("1 Day Before Due Date (Second Reminder)", 1),
                ("Due Today (Day 0 · No Penalty)", 0),
                ("Grace Period Day 1 (No Penalty)", -1),
                ("Grace Period Day 2 (No Penalty)", -2),
                ("Grace Period Day 3 (Final Grace Day)", -3),
                ("Overdue Day 4 (Apply Configured Penalty)", -4)
            };
            foreach (var st in stages) cboStage.Items.Add(st.Label);
            cboStage.SelectedIndex = 6; // Default to Day 4 so user can immediately see grace expiry + penalty

            var btnApply = new ModernActionButton { Text = "Apply & Run", Variant = ActionButtonVariant.Primary, Location = new Point(282, 114) };
            var btnCancel = new ModernActionButton { Text = "Cancel", Variant = ActionButtonVariant.Ghost, Location = new Point(182, 114) };
            btnCancel.Click += (s, e) => dlg.Close();
            btnApply.Click += (s, e) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };

            dlg.Controls.Add(cboStage);
            dlg.Controls.Add(btnCancel);
            dlg.Controls.Add(btnApply);

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            int offset = stages[cboStage.SelectedIndex].Offset;
            var res = await _controller.SimulateInstallmentDueDateAsync(row.ScheduleId, offset);
            LoadAllData();
            MessageBox.Show(res.Summary, "Test Simulation Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static void DrawPaymentStatusPill(DataGridViewCellPaintingEventArgs e, string status)
        {
            e.PaintBackground(e.CellBounds, true);
            Color bg, fg;
            switch (status.Trim().ToLowerInvariant())
            {
                case "paid":
                case "waived":
                    (fg, bg) = UiTheme.StatusColors(PaymentStatus.Paid);
                    break;
                case "upcoming":
                case "due today":
                    (fg, bg) = UiTheme.StatusColors(PaymentStatus.Upcoming);
                    break;
                case "within grace period":
                    (fg, bg) = UiTheme.StatusColors(PaymentStatus.Grace);
                    break;
                case "overdue":
                    (fg, bg) = UiTheme.StatusColors(PaymentStatus.Overdue);
                    break;
                case "penalty applied":
                case "unpaid":
                    (fg, bg) = UiTheme.StatusColors(PaymentStatus.Penalty);
                    break;
                default:
                    bg = UiTheme.Tokens.Border; fg = UiTheme.Tokens.TextMuted; break;
            }

            int w = Math.Min(e.CellBounds.Width - 8, 128);
            var rect = new Rectangle(e.CellBounds.X + (e.CellBounds.Width - w) / 2, e.CellBounds.Y + (e.CellBounds.Height - 22) / 2, w, 22);
            e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = UiTheme.CreateRoundedPath(rect, 11))
            using (var b = new SolidBrush(bg))
                e.Graphics.FillPath(b, p);
            TextRenderer.DrawText(e.Graphics, status, UiTheme.GetFont(7.6f, FontStyle.Bold), rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            e.Handled = true;
        }

        private static void SetCol(DataGridView dgv, string name, string header, int fill,
            DataGridViewContentAlignment align = DataGridViewContentAlignment.MiddleLeft, string? format = null)
        {
            if (!dgv.Columns.Contains(name)) return;
            var col = dgv.Columns[name]!;
            col.HeaderText = header;
            col.FillWeight = fill;
            col.HeaderCell.Style.Alignment = align;
            col.DefaultCellStyle ??= new DataGridViewCellStyle();
            col.DefaultCellStyle.Alignment = align;
            if (!string.IsNullOrEmpty(format)) col.DefaultCellStyle.Format = format;
        }

        private void BuildSkeletonOverlay()
        {
            pnlSkeleton = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.Tokens.Surface,
                Visible = false
            };
            pnlSkeleton.Paint += (s, e) =>
            {
                var g = e.Graphics;
                UiTheme.ApplyHighQualityGraphics(g);
                using var shimmer = new SolidBrush(UiTheme.Tokens.RowHover);
                for (int i = 0; i < 7; i++)
                {
                    int y = 52 + i * 50;
                    using var p = UiTheme.CreateRoundedPath(new Rectangle(12, y, pnlSkeleton.Width - 24, 30), 6);
                    g.FillPath(shimmer, p);
                }
            };
            pnlTabHost.Controls.Add(pnlSkeleton);
        }

        private void ShowSkeleton(bool visible)
        {
            if (pnlSkeleton == null) return;
            pnlSkeleton.Visible = visible;
            if (visible) pnlSkeleton.BringToFront();
        }

        private void BuildSlideOverDrawer()
        {
            pnlDrawer = new Panel
            {
                Dock = DockStyle.Right,
                Width = 0,
                Visible = false,
                BackColor = UiTheme.Tokens.Surface,
                Padding = new Padding(20)
            };
            pnlDrawer.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.Tokens.Border, 1);
                e.Graphics.DrawLine(pen, 0, 0, 0, pnlDrawer.Height);
            };

            var pnlTop = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = UiTheme.Tokens.Surface };
            var btnClose = new ModernActionButton
            {
                Text = "×",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.IconOnly,
                Dock = DockStyle.Right
            };
            btnClose.Click += (s, e) => CloseDrawer();

            lblDrawerLoan = new Label
            {
                Text = "LN-0000",
                Font = UiTheme.GetFont(13f, FontStyle.Bold),
                ForeColor = UiTheme.Tokens.TextStrong,
                Location = new Point(0, 2),
                AutoSize = true,
                UseMnemonic = false
            };
            lblDrawerMember = new Label
            {
                Text = "Member",
                Font = UiTheme.GetFont(9f),
                ForeColor = UiTheme.Tokens.TextMuted,
                Location = new Point(0, 30),
                AutoSize = true,
                UseMnemonic = false
            };
            pnlTop.Controls.Add(btnClose);
            pnlTop.Controls.Add(lblDrawerLoan);
            pnlTop.Controls.Add(lblDrawerMember);

            pillDrawerStatus = new SoftPillBadge
            {
                Dock = DockStyle.Top,
                Height = 28,
                Margin = new Padding(0, 8, 0, 12)
            };

            lblDrawerDetails = new Label
            {
                Dock = DockStyle.Fill,
                Font = UiTheme.GetBodyFont(),
                ForeColor = UiTheme.Tokens.TextBody,
                Padding = new Padding(0, 12, 0, 12),
                UseMnemonic = false
            };

            var pnlDrawerFoot = new Panel { Dock = DockStyle.Bottom, Height = 52, BackColor = UiTheme.Tokens.Surface };
            var btnSimRow = new ModernActionButton
            {
                Text = "Test Due Date",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Dock = DockStyle.Left
            };
            btnSimRow.Click += async (s, e) => await OpenSimulateDialogAsync();

            var btnDone = new ModernActionButton
            {
                Text = "Close",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.Small,
                Dock = DockStyle.Right
            };
            btnDone.Click += (s, e) => CloseDrawer();

            pnlDrawerFoot.Controls.Add(btnSimRow);
            pnlDrawerFoot.Controls.Add(btnDone);

            pnlDrawer.Controls.Add(lblDrawerDetails);
            pnlDrawer.Controls.Add(pillDrawerStatus);
            pnlDrawer.Controls.Add(pnlTop);
            pnlDrawer.Controls.Add(pnlDrawerFoot);

            _drawerAnimTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _drawerAnimTimer.Tick += (s, e) =>
            {
                int target = _drawerRow != null ? _drawerTargetWidth : 0;
                int diff = target - pnlDrawer.Width;
                if (Math.Abs(diff) <= 24)
                {
                    pnlDrawer.Width = target;
                    if (target == 0) pnlDrawer.Visible = false;
                    _drawerAnimTimer.Stop();
                }
                else
                {
                    pnlDrawer.Width += Math.Sign(diff) * Math.Max(24, Math.Abs(diff) / 3);
                }
            };
        }

        private void OpenDrawer(InstallmentMonitorRow row)
        {
            _drawerRow = row;
            lblDrawerLoan.Text = $"{row.LoanNumber} · Inst #{row.InstallmentNo}";
            lblDrawerMember.Text = $"{row.MemberName} ({row.MemberNo})";

            PaymentStatus ps = row.MonitorStatus.Trim().ToLowerInvariant() switch
            {
                "paid" => PaymentStatus.Paid,
                "within grace period" => PaymentStatus.Grace,
                "overdue" => PaymentStatus.Overdue,
                "penalty applied" => PaymentStatus.Penalty,
                _ => PaymentStatus.Upcoming
            };
            pillDrawerStatus.SetStatus(ps, row.MonitorStatus);

            lblDrawerDetails.Text =
                $"Due Date:          {row.DueDate:MMM dd, yyyy}\n\n" +
                $"Installment Due:   ₱{row.OriginalDue:N2}\n" +
                $"Amount Paid:       ₱{row.AmountPaid:N2}\n" +
                $"Outstanding:       ₱{row.OutstandingBalance:N2}\n" +
                $"Unpaid Penalty:    ₱{row.UnpaidPenalty:N2}\n\n" +
                $"Total Payable:     ₱{row.TotalPayable:N2}";

            pnlDrawer.Visible = true;
            pnlDrawer.BringToFront();
            if (UiTheme.AnimationsEnabled)
                _drawerAnimTimer.Start();
            else
                pnlDrawer.Width = _drawerTargetWidth;
        }

        private void CloseDrawer()
        {
            _drawerRow = null;
            if (UiTheme.AnimationsEnabled)
                _drawerAnimTimer.Start();
            else
            {
                pnlDrawer.Width = 0;
                pnlDrawer.Visible = false;
            }
        }

        private void ExportCurrentTabCsv()
        {
            DataGridView activeGrid = _activeTabIndex == 0 ? dgvMonitor : (_activeTabIndex == 1 ? dgvPenalties : dgvNotifications);
            string tabName = _activeTabIndex == 0 ? "schedule-monitor" : (_activeTabIndex == 1 ? "penalties" : "notifications");

            using var sfd = new SaveFileDialog
            {
                Filter = "CSV files (*.csv)|*.csv",
                FileName = $"krcoop-{tabName}-{DateTime.Now:yyyyMMdd-HHmm}.csv"
            };
            if (sfd.ShowDialog(this) != DialogResult.OK) return;

            var cols = activeGrid.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && c.Name != "ActionCol").ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols.Select(c => $"\"{(c.HeaderText ?? c.Name).Replace("\"", "\"\"")}\"")));

            foreach (DataGridViewRow r in activeGrid.Rows)
            {
                var vals = cols.Select(c =>
                {
                    string v = Convert.ToString(r.Cells[c.Index].Value) ?? "";
                    return $"\"{v.Replace("\"", "\"\"")}\"";
                });
                sb.AppendLine(string.Join(",", vals));
            }

            File.WriteAllText(sfd.FileName, sb.ToString(), Encoding.UTF8);
            UiTheme.ShowToast(this, $"Exported {activeGrid.Rows.Count} row(s) to CSV.");
        }
    }
}
