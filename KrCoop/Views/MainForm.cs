using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using KrCoop.Controllers;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Services;

namespace KrCoop.Forms
{
    public partial class MainForm : Form
    {
        private GradientSidebarPanel pnlSidebar = null!;
        private Label lblBrandTitle = null!;
        private Label lblModuleCount = null!;
        private Button btnCollapseSidebar = null!;
        private RoundedCardPanel pnlUserCardRef = null!;
        private Label lblUserNameRef = null!;
        private Label lblUserRoleRef = null!;
        private ModernActionButton btnSignOutRef = null!;
        private bool _sidebarCollapsed;
        private FlowLayoutPanel flpNavMenu = null!;
        private SoftPillBadge pillConnection = null!;
        private ToolTip _tip = new();

        private Panel pnlRight = null!;
        private Panel pnlHeader = null!;
        private Panel pnlOfflineBanner = null!;
        private Label lblOfflineBanner = null!;
        private Label lblHeaderContext = null!;
        private System.Windows.Forms.Timer _pingTimer = null!;
        private System.Windows.Forms.Timer _automationTimer = null!;

        private Panel pnlDashboardView = null!;
        private Panel pnlModuleContainer = null!;
        private Panel pnlChildHost = null!;

        private Label lblKpiMembersVal = null!;
        private Label lblKpiMembersSub = null!;
        private Label lblKpiSavingsVal = null!;
        private Label lblKpiSavingsSub = null!;
        private Label lblKpiCapitalVal = null!;
        private Label lblKpiCapitalSub = null!;
        private Label lblKpiLoansVal = null!;
        private Label lblKpiLoansSub = null!;
        private Label lblKpiTodayVal = null!;
        private Label lblKpiTodaySub = null!;
        private Label lblMonUpcomingVal = null!;
        private Label lblMonGraceVal = null!;
        private Label lblMonOverdueVal = null!;
        private Label lblMonPenaltiesVal = null!;
        private Label lblMonOutstandingVal = null!;
        private AnalyticsSectionPanel analyticsSection = null!;
        private DataGridView dgvRecentLogs = null!;

        private Form? _currentChildForm;
        private readonly List<SidebarNavButton> _navItems = new();
        private SidebarNavButton? _activeNavItem;

        public MainForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            this.KeyPreview = true;
            this.KeyDown += MainForm_KeyDown;

            LocalDb.Initialize();
            BuildUi();
            RenderRoleNavigation();
            if (IsAdminDashboardRole())
                LoadDashboardData();

            ConnectionMonitor.StateChanged += OnConnectionStateChanged;
            SyncQueueService.QueueChanged += OnConnectionStateChanged;
            SyncEngineService.SyncCompleted += OnSyncCompleted;
            _pingTimer = new System.Windows.Forms.Timer { Interval = 15000 };
            _pingTimer.Tick += async (s, e) =>
            {
                bool wasOffline = !ConnectionMonitor.IsOnline;
                bool online = await ConnectionMonitor.PingServerAsync();
                if (online && (wasOffline || LocalDb.GetPendingSyncCount() > 0))
                    await SyncEngineService.SyncAllAsync();
            };
            _pingTimer.Start();
            _ = SyncEngineService.SyncAllAsync();

            _automationTimer = new System.Windows.Forms.Timer { Interval = 300000 }; // Every 5 minutes
            _automationTimer.Tick += async (s, e) => await PaymentAutomationService.RunAutomationAsync();
            _automationTimer.Start();
            _ = System.Threading.Tasks.Task.Run(async () =>
            {
                await PaymentAutomationService.RunAutomationAsync();
                if (!IsDisposed && pnlDashboardView != null && pnlDashboardView.Visible)
                    BeginInvoke((Action)LoadDashboardData);
            });
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Cooperative Management System";
            this.Icon = UiTheme.GetAppIcon();
            this.Size = new Size(1600, 900);
            this.MinimumSize = new Size(1180, 720);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = UiTheme.CanvasBg;

            BuildSidebar();
            BuildRightPanel();

            this.Controls.Add(pnlRight);
            this.Controls.Add(pnlSidebar);
            pnlRight.BringToFront();
        }

        private void BuildSidebar()
        {
            pnlSidebar = new GradientSidebarPanel
            {
                Dock = DockStyle.Left,
                Width = 268,
                Padding = new Padding(16, 20, 16, 16)
            };

            var pnlBrand = new Panel
            {
                Dock = DockStyle.Top,
                Height = 64,
                BackColor = Color.Transparent
            };

            var logoBadge = UiTheme.CreateLogoBadge(38, 10);
            logoBadge.Location = new Point(2, 4);

            lblBrandTitle = new Label
            {
                Text = "KrCoop",
                Font = UiTheme.GetFont(15.5f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(48, 2),
                AutoSize = true,
                UseMnemonic = false
            };

            lblModuleCount = new Label
            {
                Text = "Loading modules...",
                Font = UiTheme.GetFont(8.2f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(49, 32),
                AutoSize = true,
                UseMnemonic = false
            };

            btnCollapseSidebar = new Button
            {
                Text = "«",
                Size = new Size(26, 26),
                Location = new Point(208, 8),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = UiTheme.GetFont(10f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btnCollapseSidebar.FlatAppearance.BorderSize = 0;
            btnCollapseSidebar.FlatAppearance.MouseOverBackColor = Color.FromArgb(30, 41, 59);
            btnCollapseSidebar.Click += (s, e) => ToggleSidebarCollapse();
            _tip.SetToolTip(btnCollapseSidebar, "Collapse / expand sidebar");

            pnlBrand.Controls.Add(logoBadge);
            pnlBrand.Controls.Add(lblBrandTitle);
            pnlBrand.Controls.Add(lblModuleCount);
            pnlBrand.Controls.Add(btnCollapseSidebar);

            var pnlSidebarBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 164,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 0)
            };

            string rawName = Session.CurrentUser?.FullName ?? "Staff User";
            int parenIdx = rawName.IndexOf('(');
            string cleanName = UiTheme.ToTitleCase(parenIdx > 0 ? rawName.Substring(0, parenIdx).Trim() : rawName);
            string roleName = Session.CurrentUser?.RoleName ?? "Staff";

            pnlUserCardRef = new RoundedCardPanel
            {
                CornerRadius = 12,
                BackColor = Color.FromArgb(26, 36, 56),
                BorderColor = Color.FromArgb(42, 56, 84),
                Dock = DockStyle.Top,
                Height = 64,
                Padding = new Padding(12, 10, 12, 10)
            };

            var lblAvatar = new SoftPillBadge
            {
                PillText = GetInitials(cleanName),
                FillColor = UiTheme.PrimaryBlue,
                BorderColor = Color.Transparent,
                TextColor = Color.White,
                CornerRadius = 18,
                TextSize = 9.2f,
                Size = new Size(36, 36),
                Location = new Point(12, 14)
            };

            lblUserNameRef = new Label
            {
                Text = cleanName,
                Font = UiTheme.GetFont(9.2f, FontStyle.Bold),
                ForeColor = Color.White,
                Location = new Point(58, 13),
                Size = new Size(166, 18),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            lblUserRoleRef = new Label
            {
                Text = roleName,
                Font = UiTheme.GetFont(8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(58, 33),
                Size = new Size(166, 16),
                AutoEllipsis = true,
                UseMnemonic = false
            };

            pnlUserCardRef.Controls.Add(lblAvatar);
            pnlUserCardRef.Controls.Add(lblUserNameRef);
            pnlUserCardRef.Controls.Add(lblUserRoleRef);

            btnSignOutRef = new ModernActionButton
            {
                Text = "Switch role / Sign out",
                Variant = ActionButtonVariant.OutlineDanger,
                ButtonSize = ActionButtonSize.Small,
                AutoSizeWidth = false,
                Dock = DockStyle.Top,
                Height = 40,
                Margin = new Padding(0, 8, 0, 0)
            };
            btnSignOutRef.Click += (s, e) => Logout();
            _tip.SetToolTip(btnSignOutRef, "Switch role / Sign out");

            var pnlSpacer = new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Color.Transparent };

            pillConnection = new SoftPillBadge
            {
                PillText = "Online · v1.0.0",
                FillColor = Color.FromArgb(22, 33, 54),
                BorderColor = Color.FromArgb(42, 56, 84),
                TextColor = Color.FromArgb(148, 163, 184),
                DotColor = Color.FromArgb(34, 197, 94),
                CornerRadius = 11,
                TextSize = 7.8f,
                TextStyle = FontStyle.Regular,
                Dock = DockStyle.Bottom,
                Height = 26,
                Cursor = Cursors.Hand
            };
            pillConnection.Click += (s, e) =>
            {
                using var dlg = new SyncStatusForm();
                dlg.ShowDialog(this);
            };
            _tip.SetToolTip(pillConnection, $"Server: {Db.ServerName} ({Db.DatabaseName})");

            pnlSidebarBottom.Controls.Add(btnSignOutRef);
            pnlSidebarBottom.Controls.Add(pnlSpacer);
            pnlSidebarBottom.Controls.Add(pnlUserCardRef);
            pnlSidebarBottom.Controls.Add(pillConnection);

            flpNavMenu = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 6)
            };

            pnlSidebar.Controls.Add(flpNavMenu);
            pnlSidebar.Controls.Add(pnlBrand);
            pnlSidebar.Controls.Add(pnlSidebarBottom);
            flpNavMenu.BringToFront();
        }

        private void BuildRightPanel()
        {
            pnlRight = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg
            };

            BuildHeaderBar();
            BuildDashboardView();

            pnlModuleContainer = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Visible = false
            };

            pnlChildHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg
            };
            pnlModuleContainer.Controls.Add(pnlChildHost);

            pnlOfflineBanner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 32,
                BackColor = Color.FromArgb(254, 243, 199),
                Visible = false,
                Padding = new Padding(26, 0, 26, 0)
            };
            lblOfflineBanner = new Label
            {
                Text = "You are offline. Changes are saved on this device and will sync automatically.",
                Font = UiTheme.GetFont(8.4f, FontStyle.Bold),
                ForeColor = Color.FromArgb(146, 64, 14),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlOfflineBanner.Controls.Add(lblOfflineBanner);

            pnlRight.Controls.Add(pnlModuleContainer);
            pnlRight.Controls.Add(pnlDashboardView);
            pnlRight.Controls.Add(pnlOfflineBanner);
            pnlRight.Controls.Add(pnlHeader);

            pnlDashboardView.BringToFront();
        }

        private void BuildHeaderBar()
        {
            pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 52,
                BackColor = Color.White,
                Padding = new Padding(26, 0, 26, 0)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            lblHeaderContext = new Label
            {
                Text = "KrCoop  /  Overview",
                Font = UiTheme.GetFont(9f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(26, 17),
                AutoSize = true,
                UseMnemonic = false
            };

            var flpHeaderRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 11, 0, 0)
            };

            string roleName = Session.CurrentUser?.RoleName ?? "Super Admin";
            string email = !string.IsNullOrWhiteSpace(Session.CurrentUser?.Email)
                ? Session.CurrentUser!.Email
                : (Session.CurrentUser?.Username ?? "staff") + "@krcoop.local";

            var pillStation = new SoftPillBadge
            {
                PillText = "Main Office · Terminal 01",
                FillColor = UiTheme.CanvasBg,
                BorderColor = UiTheme.BorderSubtle,
                TextColor = UiTheme.TextMuted,
                CornerRadius = 14,
                TextStyle = FontStyle.Regular,
                TextSize = 8f,
                Size = new Size(158, 28),
                Margin = new Padding(0, 0, 8, 0)
            };

            var pillRole = new SoftPillBadge
            {
                PillText = roleName,
                FillColor = UiTheme.RowSelectBg,
                BorderColor = Color.FromArgb(219, 234, 254),
                TextColor = UiTheme.PrimaryBlue,
                CornerRadius = 14,
                TextStyle = FontStyle.Bold,
                TextSize = 8f,
                Size = new Size(Math.Max(110, roleName.Length * 8 + 24), 28),
                Margin = new Padding(0, 0, 10, 0)
            };

            var lblEmail = new Label
            {
                Text = email,
                Font = UiTheme.GetFont(8.3f),
                ForeColor = UiTheme.TextMuted,
                AutoSize = true,
                Padding = new Padding(0, 6, 0, 0),
                UseMnemonic = false
            };

            var btnSyncCloud = new ModernActionButton
            {
                Text = "Sync to Cloud",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Small,
                Margin = new Padding(0, -2, 10, 0)
            };
            _tip.SetToolTip(btnSyncCloud, $"Sync local & pending changes to {Db.ServerName} ({Db.DatabaseName})");
            btnSyncCloud.Click += async (s, e) =>
            {
                btnSyncCloud.Enabled = false;
                btnSyncCloud.Text = "Syncing...";
                try
                {
                    await ConnectionMonitor.PingServerAsync();
                    var result = await SyncEngineService.SyncAllAsync(forceRetryPending: true);
                    OnConnectionStateChanged();
                    if (pnlDashboardView.Visible) LoadDashboardData();

                    bool hasWarn = result.FailedOrConflictCount > 0 || !ConnectionMonitor.IsOnline;
                    UiTheme.ShowToast(this, result.Message ?? "Cloud sync completed.", isError: hasWarn);
                }
                catch (Exception ex)
                {
                    ErrorLogger.Log(ex, "MainForm.BtnSyncCloud");
                    UiTheme.ShowToast(this, $"Cloud sync failed: {ex.Message}", isError: true);
                }
                finally
                {
                    btnSyncCloud.Text = "Sync to Cloud";
                    btnSyncCloud.Enabled = true;
                }
            };

            flpHeaderRight.Controls.Add(btnSyncCloud);
            flpHeaderRight.Controls.Add(pillStation);
            flpHeaderRight.Controls.Add(pillRole);
            flpHeaderRight.Controls.Add(lblEmail);

            pnlHeader.Controls.Add(lblHeaderContext);
            pnlHeader.Controls.Add(flpHeaderRight);
        }

        private void BuildDashboardView()
        {
            pnlDashboardView = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(26, 16, 26, 18)
            };

            var pnlDashTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = Color.Transparent
            };

            var lblDashTitle = new Label
            {
                Text = "Overview",
                Font = UiTheme.GetFont(18f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 2),
                AutoSize = true,
                UseMnemonic = false
            };

            var pillLive = new SoftPillBadge
            {
                PillText = "LIVE",
                FillColor = Color.FromArgb(236, 253, 245),
                BorderColor = Color.FromArgb(209, 250, 229),
                TextColor = UiTheme.EmeraldText,
                DotColor = UiTheme.EmeraldText,
                CornerRadius = 11,
                TextSize = 7.2f,
                Size = new Size(56, 22),
                Location = new Point(142, 8)
            };

            string roleName = Session.CurrentUser?.RoleName ?? "Super Admin";
            var lblDashSub = new Label
            {
                Text = $"Operational overview for {roleName} · As of {DateTime.Today:MMM dd, yyyy}",
                Font = UiTheme.GetFont(8.8f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(2, 38),
                AutoSize = true,
                UseMnemonic = false
            };

            var flpActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 6, 0, 0)
            };

            var btnRefresh = new OutlinePillButton
            {
                ButtonText = "↻  Refresh",
                ShortcutText = "F5",
                FillColor = UiTheme.BtnSecondaryBg,
                HoverFillColor = UiTheme.BtnSecondaryHover,
                BorderColor = Color.Transparent,
                TextColor = UiTheme.BtnSecondaryText,
                Size = new Size(136, 38),
                Margin = new Padding(0, 0, 10, 0)
            };
            btnRefresh.Click += (s, e) => LoadDashboardData();

            var btnNewTxn = new GradientPillButton
            {
                ButtonText = "+ New Transaction",
                ShortcutText = "F3",
                Size = new Size(198, 38)
            };
            btnNewTxn.Click += (s, e) => TriggerQuickTransaction();

            flpActions.Controls.Add(btnRefresh);
            flpActions.Controls.Add(btnNewTxn);

            pnlDashTop.Controls.Add(lblDashTitle);
            pnlDashTop.Controls.Add(pillLive);
            pnlDashTop.Controls.Add(lblDashSub);
            pnlDashTop.Controls.Add(flpActions);

            var tlpKpis = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 132,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 6, 0, 12)
            };
            for (int i = 0; i < 5; i++)
                tlpKpis.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

            tlpKpis.Controls.Add(CreateKpiCard("ACTIVE MEMBERS", "\uE716", UiTheme.PrimaryBlue, Color.FromArgb(239, 246, 255), out lblKpiMembersVal, out lblKpiMembersSub, 0), 0, 0);
            tlpKpis.Controls.Add(CreateKpiCard("SAVINGS POOL", "\uE8C7", UiTheme.CyanText, Color.FromArgb(236, 254, 255), out lblKpiSavingsVal, out lblKpiSavingsSub, 1), 1, 0);
            tlpKpis.Controls.Add(CreateKpiCard("SHARE CAPITAL", "\uE825", UiTheme.PurpleText, Color.FromArgb(245, 243, 255), out lblKpiCapitalVal, out lblKpiCapitalSub, 2), 2, 0);
            tlpKpis.Controls.Add(CreateKpiCard("LOAN PORTFOLIO", "\uE8A5", UiTheme.AmberText, Color.FromArgb(255, 247, 237), out lblKpiLoansVal, out lblKpiLoansSub, 3), 3, 0);
            tlpKpis.Controls.Add(CreateKpiCard("TODAY'S COLLECTIONS", "\uE8C7", UiTheme.EmeraldText, Color.FromArgb(236, 253, 245), out lblKpiTodayVal, out lblKpiTodaySub, 4), 4, 0);

            var tlpMonitor = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 56,
                ColumnCount = 5,
                RowCount = 1,
                BackColor = Color.Transparent,
                Padding = new Padding(0, 0, 0, 10)
            };
            for (int i = 0; i < 5; i++)
                tlpMonitor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20f));

            tlpMonitor.Controls.Add(CreateCompactMonitorCard("UPCOMING PAYMENTS", UiTheme.PrimaryBlue, out lblMonUpcomingVal, 0), 0, 0);
            tlpMonitor.Controls.Add(CreateCompactMonitorCard("WITHIN GRACE PERIOD", UiTheme.AmberText, out lblMonGraceVal, 1), 1, 0);
            tlpMonitor.Controls.Add(CreateCompactMonitorCard("OVERDUE PAYMENTS", UiTheme.RedDanger, out lblMonOverdueVal, 2), 2, 0);
            tlpMonitor.Controls.Add(CreateCompactMonitorCard("PENALTIES COLLECTED", UiTheme.EmeraldText, out lblMonPenaltiesVal, 3), 3, 0);
            tlpMonitor.Controls.Add(CreateCompactMonitorCard("TOTAL OUTSTANDING", UiTheme.TextDark, out lblMonOutstandingVal, 4), 4, 0);

            analyticsSection = new AnalyticsSectionPanel();

            var pnlRecentCard = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(22, 14, 22, 14)
            };

            var lblRecentTitle = new Label
            {
                Text = "Recent System & Transaction Activity",
                Font = UiTheme.GetFont(10.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Top,
                Height = 32,
                UseMnemonic = false
            };

            dgvRecentLogs = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgvRecentLogs, 46);
            dgvRecentLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Event", HeaderText = "EVENT", FillWeight = 85 });
            dgvRecentLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Module", HeaderText = "MODULE / ACTOR", FillWeight = 95 });
            dgvRecentLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Details", HeaderText = "ACTION DETAILS", FillWeight = 230 });
            dgvRecentLogs.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "STATUS", FillWeight = 65 });
            dgvRecentLogs.Columns["Module"]!.DefaultCellStyle.ForeColor = UiTheme.TextDark;
            dgvRecentLogs.Columns["Module"]!.DefaultCellStyle.Font = UiTheme.GetFont(9f, FontStyle.Bold);
            dgvRecentLogs.CellPainting += (s, e) =>
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
                string col = dgvRecentLogs.Columns[e.ColumnIndex].Name;
                if (col == "Event")
                    UiTheme.DrawNeutralPill(e, UiTheme.ToTitleCase((e.Value?.ToString() ?? "EVENT").Replace("_", " ")));
                else if (col == "Status")
                    UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Success");
            };

            pnlRecentCard.Controls.Add(dgvRecentLogs);
            pnlRecentCard.Controls.Add(lblRecentTitle);
            dgvRecentLogs.BringToFront();

            pnlDashboardView.Controls.Add(pnlRecentCard);
            pnlDashboardView.Controls.Add(analyticsSection);
            pnlDashboardView.Controls.Add(tlpMonitor);
            pnlDashboardView.Controls.Add(tlpKpis);
            pnlDashboardView.Controls.Add(pnlDashTop);
            pnlRecentCard.BringToFront();
        }

        private Panel CreateCompactMonitorCard(string title, Color accent, out Label valLbl, int index)
        {
            var card = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : 7, 0, index == 4 ? 0 : 7, 0),
                Padding = new Padding(14, 6, 12, 6)
            };
            card.Paint += (s, e) =>
            {
                using var b = new SolidBrush(accent);
                e.Graphics.FillRectangle(b, 0, 10, 3, card.Height - 20);
            };
            var lbl = new Label
            {
                Text = title,
                Font = UiTheme.GetFont(7f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Left,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            valLbl = new Label
            {
                Text = "0",
                Font = UiTheme.GetFont(9.5f, FontStyle.Bold),
                ForeColor = accent,
                Dock = DockStyle.Right,
                AutoSize = true,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };
            card.Controls.Add(lbl);
            card.Controls.Add(valLbl);
            return card;
        }

        private Panel CreateKpiCard(string title, string glyph, Color iconFg, Color iconBg, out Label valLbl, out Label subLbl, int index)
        {
            var card = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = new Padding(index == 0 ? 0 : 7, 0, index == 4 ? 0 : 7, 0),
                Padding = new Padding(16, 12, 16, 12)
            };

            var pnlTopRow = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = title,
                Font = UiTheme.GetFont(7.4f, FontStyle.Bold),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };

            var iconBox = new Panel
            {
                Size = new Size(30, 30),
                Dock = DockStyle.Right,
                BackColor = Color.White
            };
            iconBox.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, iconBox.Width - 1, iconBox.Height - 1);
                using var path = UiTheme.CreateRoundedPath(r, 9);
                using var bg = new SolidBrush(iconBg);
                e.Graphics.FillPath(bg, path);
                using var f = new Font("Segoe MDL2 Assets", 10.5f);
                TextRenderer.DrawText(e.Graphics, glyph, f, r, iconFg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            };
            pnlTopRow.Controls.Add(lblTitle);
            pnlTopRow.Controls.Add(iconBox);

            subLbl = new Label
            {
                Text = "Loading...",
                Font = UiTheme.GetFont(7.6f),
                ForeColor = UiTheme.TextMuted,
                Dock = DockStyle.Bottom,
                Height = 18,
                TextAlign = ContentAlignment.BottomLeft,
                UseMnemonic = false
            };

            // Full-width right-aligned value so large currency amounts stay on one line
            valLbl = new Label
            {
                Text = "0",
                Font = UiTheme.GetFont(14f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            card.Controls.Add(valLbl);
            card.Controls.Add(pnlTopRow);
            card.Controls.Add(subLbl);
            valLbl.BringToFront();
            return card;
        }

        private static bool IsAdminDashboardRole()
        {
            string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
            return role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
        }

        private void RenderRoleNavigation()
        {
            flpNavMenu.Controls.Clear();
            _navItems.Clear();

            string role = Session.CurrentUser?.RoleName?.Trim() ?? "Super Admin";
            bool isSuperAdmin = role.IndexOf("Super", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isAdmin = role.Equals("Admin", StringComparison.OrdinalIgnoreCase);
            bool isManager = role.IndexOf("Manager", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isLoanOfficer = role.IndexOf("Loan", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isTeller = !isSuperAdmin && !isAdmin && !isManager && !isLoanOfficer;

            if (isAdmin)
            {
                AddNavItem("\uE80F", "Overview", (item) => SwitchToDashboard(item), isActive: true);
            }

            if (isTeller)
            {
                AddNavItem("\uE825", "Apply / Request Loan", (item) =>
                    SwitchToSingleForm(() => new LoanModuleForm(), item, "Apply / Request Loan"));
                AddNavItem("\uE8C7", "Savings Counter", (item) =>
                    SwitchToSingleForm(() => new SavingsModuleForm(), item, "Savings Deposit / Withdrawal"));
                AddNavItem("\uE716", "Member Contributions", (item) =>
                    SwitchToSingleForm(() => new ContributionModuleForm(), item, "Share Capital Contributions"));
                AddNavItem("\uE8A5", "Official Receipts", (item) =>
                    SwitchToSingleForm(() => new CollectionsModuleForm(), item, "Loan Payment Collection & OR"));
                AddNavItem("\uE787", "Payments & Penalties", (item) =>
                    SwitchToSingleForm(() => new PaymentManagementForm(), item, "Payment Monitoring, Penalties & Notifications"));
                AddNavItem("\uE9D9", "Financial Reports", (item) =>
                    SwitchToSingleForm(() => new FinancialReportsForm(), item, "Financial Reports"));
            }
            else if (isLoanOfficer)
            {
                AddNavItem("\uE825", "Loans & Approvals", (item) =>
                    SwitchToSingleForm(() => new LoanModuleForm(), item, "Loans & Credit Evaluation"));
                AddNavItem("\uE787", "Payments & Penalties", (item) =>
                    SwitchToSingleForm(() => new PaymentManagementForm(), item, "Payment Monitoring, Penalties & Notifications"));
                AddNavItem("\uE716", "Member Directory", (item) =>
                    SwitchToSingleForm(() => new MemberRegistryForm(), item, "Member Directory Lookup"));
            }
            else if (isManager)
            {
                AddNavItem("\uE716", "Member Registry", (item) =>
                    SwitchToSingleForm(() => new MemberRegistryForm(), item, "Member Registry"));
                AddNavItem("\uE825", "Monitor Loan Status", (item) =>
                    SwitchToSingleForm(() => new LoanModuleForm(), item, "Monitor Loan Status (Read-Only)"));
                AddNavItem("\uE8A5", "Monitor Collections", (item) =>
                    SwitchToSingleForm(() => new CollectionsModuleForm(), item, "Monitor Collection Status"));
                AddNavItem("\uE787", "Payments & Penalties", (item) =>
                    SwitchToSingleForm(() => new PaymentManagementForm(), item, "Payment Monitoring, Penalties & Notifications"));
                AddNavItem("\uE9D9", "Financial Reports", (item) =>
                    SwitchToSingleForm(() => new FinancialReportsForm(), item, "Financial Reports"));
            }
            else if (isSuperAdmin)
            {
                AddNavItem("\uE716", "Manage Admin Accounts", (item) =>
                    SwitchToSingleForm(() => new UserManagementForm(), item, "Manage Admin Accounts"));
                AddNavItem("\uE8C7", "Back Up & Restore Data", (item) =>
                    SwitchToSingleForm(() => new BackupRestoreForm(), item, "Back Up & Restore Data"));
                AddNavItem("\uE72C", "Deploy System Updates", (item) =>
                    MessageBox.Show("All database schemas and application patches are up to date (v1.0.0).", "Deploy System Updates", MessageBoxButtons.OK, MessageBoxIcon.Information));
                AddNavItem("\uE90F", "Troubleshoot Errors", (item) => ShowErrorLogsDialog());
                System.Threading.Tasks.Task.Run(() => new AdminRepository().RunDailyAutoBackupIfDue());
            }
            else if (isAdmin)
            {
                AddNavItem("\uE716", "Manage Users & Roles", (item) =>
                    SwitchToSingleForm(() => new UserManagementForm(), item, "Manage User Accounts & Roles"));
                AddNavItem("\uE787", "Payments & Penalties", (item) =>
                    SwitchToSingleForm(() => new PaymentManagementForm(), item, "Payment Monitoring, Penalties & Notifications"));
                AddNavItem("\uE8A5", "View Audit Logs", (item) =>
                    SwitchToSingleForm(() => new AuditTrailForm(), item, "View Audit Logs"));
                AddNavItem("\uE713", "Configure Settings", (item) => ShowSystemSettingsDialog());
            }

            lblModuleCount.Text = $"{_navItems.Count} modules · {role}";

            if (!isAdmin && _navItems.Count > 0)
            {
                _navItems[0].PerformClick();
            }
        }

        private void AddNavItem(string glyph, string title, Action<SidebarNavButton> onClick, bool isActive = false)
        {
            var item = new SidebarNavButton(glyph, title)
            {
                Width = _sidebarCollapsed ? 52 : 234,
                Height = 42,
                Margin = new Padding(0, 2, 0, 2),
                IsActive = isActive,
                IsCollapsed = _sidebarCollapsed
            };
            item.Click += (s, e) => onClick(item);
            _tip.SetToolTip(item, title);

            if (isActive) _activeNavItem = item;
            _navItems.Add(item);
            flpNavMenu.Controls.Add(item);
        }

        private void TriggerQuickTransaction()
        {
            if (_navItems.Count > 1)
                _navItems[1].PerformClick();
        }

        private void MainForm_KeyDown(object? sender, KeyEventArgs e)
        {
            if (!pnlDashboardView.Visible) return;

            if (e.KeyCode == Keys.F5)
            {
                LoadDashboardData();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.F3)
            {
                TriggerQuickTransaction();
                e.Handled = true;
            }
        }

        private void SwitchToDashboard(SidebarNavButton navItem)
        {
            DisposeCurrentChild();
            pnlModuleContainer.Visible = false;
            pnlDashboardView.Visible = true;
            pnlDashboardView.BringToFront();

            lblHeaderContext.Text = "KrCoop  /  Overview";
            SetActiveNav(navItem);
            LoadDashboardData();
        }

        private void SwitchToSingleForm(Func<Form> formFactory, SidebarNavButton navItem, string contextTitle)
        {
            EmbedChildForm(formFactory);
            lblHeaderContext.Text = $"KrCoop  /  {contextTitle}";
            SetActiveNav(navItem);
        }

        private void EmbedChildForm(Func<Form> formFactory)
        {
            try
            {
                DisposeCurrentChild();
                pnlDashboardView.Visible = false;

                var child = formFactory();
                _currentChildForm = child;
                child.TopLevel = false;
                child.FormBorderStyle = FormBorderStyle.None;
                child.Dock = DockStyle.Fill;

                pnlChildHost.SuspendLayout();
                pnlChildHost.Controls.Clear();
                pnlChildHost.Controls.Add(child);
                pnlModuleContainer.Visible = true;
                pnlModuleContainer.BringToFront();
                child.Show();
                pnlChildHost.ResumeLayout(true);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Unable to load module: {ex.Message}", "Module Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DisposeCurrentChild()
        {
            if (_currentChildForm != null)
            {
                _currentChildForm.Close();
                _currentChildForm.Dispose();
                _currentChildForm = null;
            }
            pnlChildHost.Controls.Clear();
        }

        private void SetActiveNav(SidebarNavButton active)
        {
            foreach (var item in _navItems)
                item.IsActive = (item == active);
            _activeNavItem = active;
        }

        private readonly DashboardController _dashboardController = new();

        private void LoadDashboardData()
        {
            if (!IsAdminDashboardRole()) return;

            var data = _dashboardController.GetOverviewData();
            lblKpiMembersVal.Text = data.ActiveMembers.ToString("N0");
            lblKpiMembersSub.Text = data.IsFromLocalCache
                ? $"{data.TotalMembers:N0} total (offline cache)"
                : $"{data.TotalMembers:N0} total member records";

            lblKpiSavingsVal.Text = $"₱{data.SavingsPool:N2}";
            lblKpiSavingsSub.Text = data.IsFromLocalCache
                ? $"{data.SavingsAccountsCount:N0} accounts (cached)"
                : $"{data.SavingsAccountsCount:N0} savings accounts";

            lblKpiCapitalVal.Text = $"₱{data.ShareCapital:N2}";
            lblKpiCapitalSub.Text = data.IsFromLocalCache ? "Cached contributions" : "Cumulative contributions";

            lblKpiLoansVal.Text = $"₱{data.LoanPortfolio:N2}";
            lblKpiLoansSub.Text = data.IsFromLocalCache
                ? $"{data.ActiveLoansCount:N0} active loans (cached)"
                : $"{data.ActiveLoansCount:N0} active loans";

            if (!data.IsFromLocalCache)
            {
                lblKpiTodayVal.Text = $"₱{data.TodayCollections:N2}";
                lblKpiTodaySub.Text = $"{data.TodayPaymentsCount:N0} loan payments posted";
            }

            dgvRecentLogs.Rows.Clear();
            foreach (var log in data.RecentLogs)
                dgvRecentLogs.Rows.Add(log.Action, log.Module, log.Details, log.Status);

            lblMonUpcomingVal.Text = $"{data.Monitoring.UpcomingCount:N0} (₱{data.Monitoring.UpcomingAmount:N0})";
            lblMonGraceVal.Text = $"{data.Monitoring.GraceCount:N0} (₱{data.Monitoring.GraceAmount:N0})";
            lblMonOverdueVal.Text = $"{data.Monitoring.OverdueCount:N0} (₱{data.Monitoring.OverdueAmount:N0})";
            lblMonPenaltiesVal.Text = $"₱{data.Monitoring.PenaltiesCollected:N2}";
            lblMonOutstandingVal.Text = $"₱{data.Monitoring.TotalOutstandingPayments:N2}";

            if (!data.IsFromLocalCache)
                analyticsSection.LoadFromDatabase();

            OnConnectionStateChanged();
        }

        private void OnSyncCompleted()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke((Action)OnSyncCompleted); return; }
            OnConnectionStateChanged();
            if (pnlDashboardView != null && pnlDashboardView.Visible)
                LoadDashboardData();
        }

        private void OnConnectionStateChanged()
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke((Action)OnConnectionStateChanged); return; }

            int pending = LocalDb.GetPendingSyncCount();
            string lastSync = ConnectionMonitor.LastSyncedAt.HasValue
                ? $"Last synced: {ConnectionMonitor.LastSyncedAt.Value:hh:mm tt}"
                : "Not synced yet";

            switch (ConnectionMonitor.CurrentState)
            {
                case SyncConnectionState.Syncing:
                    pillConnection.PillText = "Syncing...";
                    pillConnection.DotColor = Color.FromArgb(59, 130, 246);
                    pnlOfflineBanner.Visible = false;
                    break;
                case SyncConnectionState.Offline:
                    pillConnection.PillText = pending > 0 ? $"Offline · {pending} waiting" : "Offline · v1.0.0";
                    pillConnection.DotColor = UiTheme.AmberText;
                    lblOfflineBanner.Text = "You are offline. Changes are saved on this device and will sync automatically.";
                    pnlOfflineBanner.BackColor = Color.FromArgb(254, 243, 199);
                    lblOfflineBanner.ForeColor = Color.FromArgb(146, 64, 14);
                    pnlOfflineBanner.Visible = true;
                    break;
                case SyncConnectionState.SyncError:
                    pillConnection.PillText = "Sync error";
                    pillConnection.DotColor = UiTheme.RedDanger;
                    pnlOfflineBanner.Visible = false;
                    break;
                default:
                    pillConnection.PillText = pending > 0 ? $"Online · {pending} waiting" : "Online · v1.0.0";
                    pillConnection.DotColor = Color.FromArgb(34, 197, 94);
                    pnlOfflineBanner.Visible = false;
                    break;
            }
            pillConnection.Invalidate();
            _tip.SetToolTip(pillConnection, $"Server: {Db.ServerName} ({Db.DatabaseName}) · {lastSync}");
        }

        private static string GetInitials(string name)
        {
            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) return $"{char.ToUpper(parts[0][0])}{char.ToUpper(parts[1][0])}";
            return parts.Length == 1 && parts[0].Length >= 2 ? parts[0].Substring(0, 2).ToUpper() : "KR";
        }

        private void Logout()
        {
            int pending = LocalDb.GetPendingSyncCount();
            string msg = pending > 0
                ? $"There are {pending} unsynced offline change(s) saved safely on this device.\nThey will remain in the queue until synced.\n\nSwitch role or sign out now?"
                : "Switch role or sign out of your current session?";

            if (MessageBox.Show(msg, "Confirm Sign Out",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                Session.Clear();
                this.Close();
            }
        }

        private void ShowErrorLogsDialog()
        {
            using var dlg = new Form
            {
                Text = "KrCoop — System Error Logs",
                Size = new Size(860, 480),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = UiTheme.CanvasBg
            };

            var lblStatus = new Label
            {
                Dock = DockStyle.Top,
                Height = 36,
                Padding = new Padding(16, 0, 16, 0),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = UiTheme.GetFont(9.2f, FontStyle.Bold),
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = UiTheme.TextDark,
                Text = ConnectionMonitor.IsOnline
                    ? "Loading recent cloud error logs..."
                    : "Offline mode — remote error logs are unavailable while disconnected."
            };

            var dgv = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgv, 42);

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 56, BackColor = Color.White, Padding = new Padding(16, 6, 16, 6) };
            var flp = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            var btnRefresh = new ModernActionButton { Text = "Refresh", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            var btnClose = new ModernActionButton { Text = "Close", Variant = ActionButtonVariant.Ghost };
            btnClose.Click += (s, e) => dlg.Close();
            flp.Controls.AddRange(new Control[] { btnRefresh, btnClose });
            pnlBottom.Controls.Add(flp);

            async System.Threading.Tasks.Task LoadLogsAsync()
            {
                if (dlg.IsDisposed) return;
                btnRefresh.Enabled = false;
                lblStatus.BackColor = Color.FromArgb(241, 245, 249);
                lblStatus.ForeColor = UiTheme.TextDark;
                lblStatus.Text = "Checking server connection and loading error logs...";

                try
                {
                    var dt = await System.Threading.Tasks.Task.Run(() => new AdminRepository().GetErrorLogs());
                    if (dlg.IsDisposed) return;

                    dgv.DataSource = dt;
                    if (!ConnectionMonitor.IsOnline)
                    {
                        lblStatus.BackColor = Color.FromArgb(254, 243, 199);
                        lblStatus.ForeColor = Color.FromArgb(146, 64, 14);
                        lblStatus.Text = "Offline mode — remote cloud error logs cannot be fetched while disconnected.";
                    }
                    else if (dt.Rows.Count == 0)
                    {
                        lblStatus.BackColor = Color.FromArgb(220, 252, 231);
                        lblStatus.ForeColor = Color.FromArgb(22, 101, 52);
                        lblStatus.Text = "Online — no system error logs recorded.";
                    }
                    else
                    {
                        lblStatus.BackColor = Color.FromArgb(241, 245, 249);
                        lblStatus.ForeColor = UiTheme.TextDark;
                        lblStatus.Text = $"Showing latest {dt.Rows.Count} system error log(s) from {Db.ServerName}.";
                    }
                }
                catch (Exception ex)
                {
                    if (!dlg.IsDisposed)
                    {
                        lblStatus.BackColor = Color.FromArgb(254, 226, 226);
                        lblStatus.ForeColor = Color.FromArgb(153, 27, 27);
                        lblStatus.Text = $"Unable to load error logs: {ex.Message}";
                    }
                }
                finally
                {
                    if (!dlg.IsDisposed)
                        btnRefresh.Enabled = true;
                }
            }

            btnRefresh.Click += async (s, e) => await LoadLogsAsync();
            dlg.Shown += async (s, e) => await LoadLogsAsync();

            dlg.Controls.Add(dgv);
            dlg.Controls.Add(lblStatus);
            dlg.Controls.Add(pnlBottom);
            dlg.ShowDialog(this);
        }

        private void ShowSystemSettingsDialog()
        {
            var repo = new AdminRepository();
            using var dlg = new Form
            {
                Text = "KrCoop — System Settings",
                Size = new Size(760, 460),
                StartPosition = FormStartPosition.CenterParent,
                BackColor = UiTheme.CanvasBg
            };
            var dgv = new DataGridView { Dock = DockStyle.Fill };
            UiTheme.StyleDataGridView(dgv, 44);
            dgv.DataSource = repo.GetSystemSettings();

            var pnlBottom = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = Color.White, Padding = new Padding(16, 6, 16, 6) };
            var flp = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
            var btnClose = new ModernActionButton { Text = "Close", Variant = ActionButtonVariant.Ghost, Margin = new Padding(0, 0, 10, 0) };
            btnClose.Click += (s, e) => dlg.Close();

            var btnEdit = new ModernActionButton { Text = "Edit Selected Setting", Variant = ActionButtonVariant.Primary };
            btnEdit.Click += (s, e) =>
            {
                if (dgv.CurrentRow == null) return;
                string key = dgv.CurrentRow.Cells["SettingKey"].Value?.ToString() ?? "";
                string cur = dgv.CurrentRow.Cells["SettingValue"].Value?.ToString() ?? "";
                string val = Microsoft.VisualBasic.Interaction.InputBox($"Update value for '{key}':", "Configure Setting", cur);
                if (!string.IsNullOrWhiteSpace(val))
                {
                    repo.UpdateSystemSetting(key, val);
                    dgv.DataSource = repo.GetSystemSettings();
                }
            };
            flp.Controls.AddRange(new Control[] { btnClose, btnEdit });
            pnlBottom.Controls.Add(flp);

            dlg.Controls.Add(dgv);
            dlg.Controls.Add(pnlBottom);
            dlg.ShowDialog(this);
        }

        private class GradientSidebarPanel : Panel
        {
            public GradientSidebarPanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                var rect = ClientRectangle;
                if (rect.Width <= 0 || rect.Height <= 0) return;
                using var grad = new LinearGradientBrush(rect, UiTheme.SidebarTop, UiTheme.SidebarBottom, LinearGradientMode.Vertical);
                e.Graphics.FillRectangle(grad, rect);
            }
        }

        private void ToggleSidebarCollapse()
        {
            _sidebarCollapsed = !_sidebarCollapsed;
            pnlSidebar.SuspendLayout();
            pnlSidebar.Width = _sidebarCollapsed ? 74 : 268;
            pnlSidebar.Padding = _sidebarCollapsed ? new Padding(10, 20, 10, 16) : new Padding(16, 20, 16, 16);

            lblBrandTitle.Visible = !_sidebarCollapsed;
            lblModuleCount.Visible = !_sidebarCollapsed;
            lblUserNameRef.Visible = !_sidebarCollapsed;
            lblUserRoleRef.Visible = !_sidebarCollapsed;
            btnCollapseSidebar.Text = _sidebarCollapsed ? "»" : "«";
            btnCollapseSidebar.Location = new Point(_sidebarCollapsed ? 14 : 208, 8);
            btnSignOutRef.Text = _sidebarCollapsed ? "⎋" : "Switch role / Sign out";
            pillConnection.PillText = _sidebarCollapsed
                ? ""
                : (ConnectionMonitor.IsOnline ? "Online · v1.0.0" : "Offline · Local Mode");

            foreach (var item in _navItems)
            {
                item.IsCollapsed = _sidebarCollapsed;
                item.Width = _sidebarCollapsed ? 52 : 234;
            }
            pnlSidebar.ResumeLayout(true);
        }

        private class SidebarNavButton : Control
        {
            private readonly string _glyph;
            private readonly string _title;
            private bool _hover;
            private bool _active;
            private bool _collapsed;

            public bool IsActive
            {
                get => _active;
                set { _active = value; Invalidate(); }
            }

            public bool IsCollapsed
            {
                get => _collapsed;
                set { _collapsed = value; Invalidate(); }
            }

            public SidebarNavButton(string glyph, string title)
            {
                _glyph = glyph;
                _title = title;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            public void PerformClick() => OnClick(EventArgs.Empty);

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                if (_active)
                {
                    var rect = new Rectangle(1, 1, Width - 3, Height - 3);
                    using (var path = UiTheme.CreateRoundedPath(rect, 10))
                    using (var brush = new SolidBrush(UiTheme.BtnPrimaryHover)) // #2A3960 muted navy active
                        g.FillPath(brush, path);
                }
                else if (_hover)
                {
                    var rect = new Rectangle(1, 1, Width - 3, Height - 3);
                    using var path = UiTheme.CreateRoundedPath(rect, 10);
                    using var brush = new SolidBrush(Color.FromArgb(24, 255, 255, 255));
                    g.FillPath(brush, path);
                }

                Color fg = _active ? Color.White : Color.FromArgb(203, 213, 225);
                using (var iconFont = UiTheme.GetIconFont(10.5f))
                {
                    var iconRect = _collapsed
                        ? new Rectangle(0, 0, Width, Height - 2)
                        : new Rectangle(12, 0, 24, Height - 2);
                    TextRenderer.DrawText(g, _glyph, iconFont, iconRect, fg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }

                if (!_collapsed)
                {
                    using var textFont = UiTheme.GetFont(9.2f, _active ? FontStyle.Bold : FontStyle.Regular);
                    TextRenderer.DrawText(g, _title, textFont, new Rectangle(42, 0, Width - 52, Height - 2), fg,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                }
            }
        }
    }
}
