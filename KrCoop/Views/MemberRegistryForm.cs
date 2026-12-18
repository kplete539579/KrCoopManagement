using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Models;

namespace KrCoop.Forms
{
    public partial class MemberRegistryForm : Form
    {
        private readonly MemberRepository _repo = new MemberRepository();
        private string _statusFilter = "All";
        private bool _isReadOnly = false;

        private ModernActionButton btnNewMember = null!;
        private TextBox txtSearch = null!;
        private readonly List<Button> _filterPills = new();
        private Label lblTotalVal = null!;
        private Label lblActiveVal = null!;
        private Label lblArchivedVal = null!;
        private DataGridView dgvMembers = null!;
        private ContextMenuStrip rowMenu = null!;
        private Member? _menuMember;
        private System.Windows.Forms.Timer _searchDebounce = null!;
        private List<Member> _cachedMembers = new();

        public MemberRegistryForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
            LoadMembers();
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Member Registry";
            this.Size = new Size(1180, 740);
            this.BackColor = UiTheme.CanvasBg;

            btnNewMember = new ModernActionButton
            {
                Text = "+ Register Member",
                Variant = ActionButtonVariant.Primary
            };
            btnNewMember.Click += BtnNewMember_Click;

            var pnlHeader = UiTheme.CreateLightHeader(
                "Member Registry & Directory",
                "Manage member profiles, membership status, and auto-provisioned accounts",
                btnNewMember);

            var pnlWorkspace = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(24, 16, 24, 20)
            };

            // 3 Crisp KPI Cards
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

            tlpCards.Controls.Add(CreateKpiCard("TOTAL MEMBERS", "All registered profiles", "\uE716", UiTheme.PrimaryBlue, Color.FromArgb(239, 246, 255), out lblTotalVal, 0), 0, 0);
            tlpCards.Controls.Add(CreateKpiCard("ACTIVE MEMBERS", "Eligible for transactions", "\uE8FB", UiTheme.EmeraldText, Color.FromArgb(236, 253, 245), out lblActiveVal, 1), 1, 0);
            tlpCards.Controls.Add(CreateKpiCard("ARCHIVED", "Inactive or suspended", "\uE7B8", UiTheme.AmberText, Color.FromArgb(255, 247, 237), out lblArchivedVal, 2), 2, 0);

            // Unified Card
            var pnlCard = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 14, 20, 16)
            };

            // Decluttered Filter Bar (Search + Status Pills ONLY)
            var pnlToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 50,
                BackColor = Color.White,
                Padding = new Padding(0, 2, 0, 10)
            };
            pnlToolbar.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1);
                e.Graphics.DrawLine(pen, 0, pnlToolbar.Height - 1, pnlToolbar.Width, pnlToolbar.Height - 1);
            };

            var pnlSearch = UiTheme.CreateInputContainer(out txtSearch, "Search member name, no, or contact...", false, 320, 36, UiTheme.InputBg);
            pnlSearch.Dock = DockStyle.Left;
            _searchDebounce = new System.Windows.Forms.Timer { Interval = 220 };
            _searchDebounce.Tick += (s, e) => { _searchDebounce.Stop(); ApplyMemberFilter(); };
            txtSearch.TextChanged += (s, e) => { _searchDebounce.Stop(); _searchDebounce.Start(); };
            txtSearch.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; _searchDebounce.Stop(); ApplyMemberFilter(); } };

            var flpPills = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0)
            };
            AddFilterPill(flpPills, "All", true);
            AddFilterPill(flpPills, "Active");
            AddFilterPill(flpPills, "Archived");

            pnlToolbar.Controls.Add(pnlSearch);
            pnlToolbar.Controls.Add(flpPills);

            // Row-level More Actions (•••) Context Menu
            rowMenu = new ContextMenuStrip();
            var mnuEdit = new ToolStripMenuItem("Edit Member");
            mnuEdit.Click += (s, e) => { if (_menuMember != null) EditMember(_menuMember); };
            var mnuArchive = new ToolStripMenuItem("Archive / Reactivate");
            mnuArchive.Click += (s, e) => { if (_menuMember != null) ToggleArchiveMember(_menuMember); };
            var mnuDelete = new ToolStripMenuItem("Delete Permanently") { ForeColor = UiTheme.RedDanger };
            mnuDelete.Click += (s, e) => { if (_menuMember != null) DeleteMember(_menuMember); };
            rowMenu.Items.AddRange(new ToolStripItem[] { mnuEdit, mnuArchive, new ToolStripSeparator(), mnuDelete });

            dgvMembers = new DataGridView { Dock = DockStyle.Fill, AutoGenerateColumns = false };
            UiTheme.StyleDataGridView(dgvMembers, 52);
            ConfigureColumns();
            dgvMembers.CellPainting += DgvMembers_CellPainting;
            dgvMembers.CellClick += DgvMembers_CellClick;
            dgvMembers.CellDoubleClick += (s, e) =>
            {
                if (!_isReadOnly && e.RowIndex >= 0 && dgvMembers.Rows[e.RowIndex].DataBoundItem is Member m)
                    EditMember(m);
            };

            pnlCard.Controls.Add(dgvMembers);
            pnlCard.Controls.Add(pnlToolbar);
            dgvMembers.BringToFront();

            pnlWorkspace.Controls.Add(pnlCard);
            pnlWorkspace.Controls.Add(tlpCards);
            pnlCard.BringToFront();

            this.Controls.Add(pnlWorkspace);
            this.Controls.Add(pnlHeader);
            pnlWorkspace.BringToFront();

            string role = Session.CurrentUser?.RoleName?.Trim() ?? "";
            _isReadOnly = role.IndexOf("Loan", StringComparison.OrdinalIgnoreCase) >= 0;
            if (_isReadOnly)
            {
                btnNewMember.Visible = false;
                if (dgvMembers.Columns.Contains("Actions"))
                    dgvMembers.Columns["Actions"]!.Visible = false;
            }
        }

        private void ConfigureColumns()
        {
            dgvMembers.Columns.Clear();
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "FullName", HeaderText = "MEMBER", DataPropertyName = "FullName", FillWeight = 180 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "Gender", HeaderText = "GENDER", DataPropertyName = "Gender", FillWeight = 60 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "ContactNo", HeaderText = "CONTACT", DataPropertyName = "ContactNo", FillWeight = 90 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "Occupation", HeaderText = "OCCUPATION", DataPropertyName = "Occupation", FillWeight = 110 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "MonthlyIncome", HeaderText = "MONTHLY INCOME", DataPropertyName = "MonthlyIncome", FillWeight = 95 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "MembershipStatus", HeaderText = "STATUS", DataPropertyName = "MembershipStatus", FillWeight = 80 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "DateJoined", HeaderText = "JOINED", DataPropertyName = "DateJoined", FillWeight = 75 });
            dgvMembers.Columns.Add(new DataGridViewTextBoxColumn { Name = "Actions", HeaderText = "", FillWeight = 42 });

            dgvMembers.Columns["MonthlyIncome"]!.DefaultCellStyle.Format = "₱#,##0.00";
            dgvMembers.Columns["MonthlyIncome"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            dgvMembers.Columns["DateJoined"]!.DefaultCellStyle.Format = "MM/dd/yyyy";
            dgvMembers.Columns["Actions"]!.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        }

        private void DgvMembers_CellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string colName = dgvMembers.Columns[e.ColumnIndex].Name;

            if (colName == "MembershipStatus")
            {
                UiTheme.DrawStatusPill(e, e.Value?.ToString() ?? "Active");
                return;
            }

            if (colName == "Actions")
            {
                e.PaintBackground(e.CellBounds, true);
                using var f = UiTheme.GetFont(10f, FontStyle.Bold);
                TextRenderer.DrawText(e.Graphics!, "•••", f, e.CellBounds, UiTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.Handled = true;
                return;
            }

            if (dgvMembers.Rows[e.RowIndex].DataBoundItem is Member m)
            {
                if (colName == "FullName")
                {
                    UiTheme.DrawStackedCell(e, UiTheme.ToTitleCase(m.FullName), m.MemberNo);
                }
                else if (colName == "Occupation")
                {
                    e.PaintBackground(e.CellBounds, true);
                    using var f = UiTheme.GetFont(9f);
                    var r = new Rectangle(e.CellBounds.X + 8, e.CellBounds.Y, e.CellBounds.Width - 12, e.CellBounds.Height);
                    TextRenderer.DrawText(e.Graphics!, UiTheme.ToTitleCase(m.Occupation), f, r, UiTheme.TextDark,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                    e.Handled = true;
                }
            }
        }

        private void DgvMembers_CellClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (_isReadOnly || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            if (dgvMembers.Columns[e.ColumnIndex].Name == "Actions" &&
                dgvMembers.Rows[e.RowIndex].DataBoundItem is Member m)
            {
                _menuMember = m;
                bool active = m.MembershipStatus.Equals("Active", StringComparison.OrdinalIgnoreCase);
                rowMenu.Items[1].Text = active ? "Archive Member" : "Reactivate Member";
                var cellRect = dgvMembers.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, true);
                rowMenu.Show(dgvMembers, new Point(cellRect.Left - 80, cellRect.Bottom));
            }
        }

        private Panel CreateKpiCard(string title, string sub, string glyph, Color fg, Color bg, out Label valLabel, int colIndex)
        {
            return UiTheme.CreateStandardKpiCard(
                title, sub, glyph, fg, bg, UiTheme.TextDark, out valLabel,
                new Padding(colIndex == 0 ? 0 : 8, 0, colIndex == 2 ? 0 : 8, 0));
        }

        private void AddFilterPill(FlowLayoutPanel host, string status, bool selected = false)
        {
            var pill = UiTheme.CreateFilterChip(status, selected, 82, 30);
            pill.Margin = new Padding(6, 0, 0, 0);
            pill.Click += (s, e) =>
            {
                _statusFilter = status;
                foreach (var p in _filterPills)
                    UiTheme.ApplyFilterChipStyle(p, p == pill);
                ApplyMemberFilter();
            };
            _filterPills.Add(pill);
            host.Controls.Add(pill);
        }

        private void LoadMembers()
        {
            try
            {
                _cachedMembers = _repo.GetAll("", "All");
                int activeCnt = 0, archCnt = 0;
                foreach (var m in _cachedMembers)
                {
                    if (m.MembershipStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)) activeCnt++;
                    else archCnt++;
                }
                lblTotalVal.Text = _cachedMembers.Count.ToString("N0");
                lblActiveVal.Text = activeCnt.ToString("N0");
                lblArchivedVal.Text = archCnt.ToString("N0");

                ApplyMemberFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading members: {ex.Message}", "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ApplyMemberFilter()
        {
            string q = txtSearch.Text.Trim();
            var filtered = new List<Member>(_cachedMembers.Count);
            foreach (var m in _cachedMembers)
            {
                if (_statusFilter != "All" && !m.MembershipStatus.Equals(_statusFilter, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.IsNullOrEmpty(q) &&
                    m.FullName.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    m.MemberNo.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (m.ContactNo ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                filtered.Add(m);
            }
            dgvMembers.DataSource = null;
            dgvMembers.DataSource = filtered;
        }

        private void BtnNewMember_Click(object? sender, EventArgs e)
        {
            using var dlg = new MemberDialogForm();
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsSaved) LoadMembers();
        }

        private void EditMember(Member m)
        {
            using var dlg = new MemberDialogForm(m.MemberId);
            if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsSaved) LoadMembers();
        }

        private void ToggleArchiveMember(Member m)
        {
            bool active = m.MembershipStatus.Equals("Active", StringComparison.OrdinalIgnoreCase);
            if (MessageBox.Show($"{(active ? "Archive" : "Reactivate")} '{UiTheme.ToTitleCase(m.FullName)}'?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                if (active) _repo.Archive(m.MemberId); else _repo.Reactivate(m.MemberId);
                LoadMembers();
            }
        }

        private void DeleteMember(Member m)
        {
            if (MessageBox.Show($"Permanently delete '{UiTheme.ToTitleCase(m.FullName)}'?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes)
            {
                try { _repo.DeletePermanently(m.MemberId); LoadMembers(); }
                catch (Exception ex) { MessageBox.Show($"Blocked: {ex.Message}\nTip: Archive instead.", "Audit Protection"); }
            }
        }
    }
}
