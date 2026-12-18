using System;
using System.Drawing;
using System.Windows.Forms;
using KrCoop.Data;
using KrCoop.Helpers;
using KrCoop.Services;

namespace KrCoop.Forms
{
    /// <summary>
    /// Phase 3 Sync Queue & Conflict Review Modal:
    /// Shows pending, synced, failed, and conflict items with Sync Now, Retry, and Discard controls.
    /// </summary>
    public class SyncStatusForm : Form
    {
        private Label lblSummary = null!;
        private DataGridView dgvQueue = null!;
        private ModernActionButton btnSyncNow = null!;
        private ModernActionButton btnRetry = null!;
        private ModernActionButton btnDiscard = null!;
        private ModernActionButton btnClose = null!;

        public SyncStatusForm()
        {
            this.DoubleBuffered = true;
            BuildUi();
            LoadQueue();
        }

        private void BuildUi()
        {
            this.Text = "Sync Queue & Offline Status";
            this.Size = new Size(880, 560);
            this.MinimumSize = new Size(760, 460);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = UiTheme.SurfaceWhite;
            this.Icon = UiTheme.GetAppIcon();

            // Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = UiTheme.SurfaceWhite,
                Padding = new Padding(24, 16, 24, 12)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var p = new Pen(UiTheme.BorderSubtle, 1f);
                e.Graphics.DrawLine(p, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = "Offline Sync Queue & Conflict Review",
                Font = UiTheme.GetFont(13f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(24, 14),
                AutoSize = true,
                UseMnemonic = false
            };

            lblSummary = new Label
            {
                Text = "Checking sync status...",
                Font = UiTheme.GetFont(9f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(24, 42),
                AutoSize = true,
                UseMnemonic = false
            };

            btnSyncNow = new ModernActionButton
            {
                Text = "Sync to Cloud",
                Variant = ActionButtonVariant.Primary,
                ButtonSize = ActionButtonSize.Medium,
                AutoSizeWidth = false,
                Size = new Size(146, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(pnlHeader.Width - 170, 19)
            };
            btnSyncNow.Click += async (s, e) => await RunManualSyncAsync();

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSummary);
            pnlHeader.Controls.Add(btnSyncNow);

            // Grid Container
            var pnlGrid = new Panel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(24, 16, 24, 12),
                BackColor = UiTheme.CanvasBg
            };

            dgvQueue = new DataGridView
            {
                Dock = DockStyle.Fill,
                BackgroundColor = UiTheme.SurfaceWhite,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                GridColor = UiTheme.BorderSubtle,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 42 }
            };

            dgvQueue.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgvQueue.ColumnHeadersHeight = 38;
            dgvQueue.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = UiTheme.CanvasBg,
                ForeColor = UiTheme.TextMuted,
                Font = UiTheme.GetFont(8.5f, FontStyle.Bold),
                Padding = new Padding(8, 0, 8, 0)
            };
            dgvQueue.DefaultCellStyle = new DataGridViewCellStyle
            {
                BackColor = UiTheme.SurfaceWhite,
                ForeColor = UiTheme.TextDark,
                Font = UiTheme.GetFont(9f),
                SelectionBackColor = Color.FromArgb(238, 241, 248),
                SelectionForeColor = UiTheme.TextDark,
                Padding = new Padding(8, 0, 8, 0)
            };

            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "QueueId", HeaderText = "#", FillWeight = 8 });
            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "EntityType", HeaderText = "MODULE / ENTITY", FillWeight = 18 });
            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Operation", HeaderText = "ACTION", FillWeight = 14 });
            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Status", HeaderText = "STATUS", FillWeight = 12 });
            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Retries", HeaderText = "RETRIES", FillWeight = 10 });
            dgvQueue.Columns.Add(new DataGridViewTextBoxColumn { Name = "Error", HeaderText = "DETAILS / ERROR", FillWeight = 38 });

            dgvQueue.SelectionChanged += (s, e) => UpdateButtons();
            pnlGrid.Controls.Add(dgvQueue);

            // Footer
            var pnlFooter = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 64,
                BackColor = UiTheme.SurfaceWhite,
                Padding = new Padding(24, 12, 24, 12)
            };
            pnlFooter.Paint += (s, e) =>
            {
                using var p = new Pen(UiTheme.BorderSubtle, 1f);
                e.Graphics.DrawLine(p, 0, 0, pnlFooter.Width, 0);
            };

            btnRetry = new ModernActionButton
            {
                Text = "Retry Selected",
                Variant = ActionButtonVariant.Secondary,
                ButtonSize = ActionButtonSize.Medium,
                AutoSizeWidth = false,
                Size = new Size(138, 38),
                Location = new Point(24, 13)
            };
            btnRetry.Click += async (s, e) => await RetrySelectedAsync();

            btnDiscard = new ModernActionButton
            {
                Text = "Discard Local Draft",
                Variant = ActionButtonVariant.OutlineDanger,
                ButtonSize = ActionButtonSize.Medium,
                AutoSizeWidth = false,
                Size = new Size(160, 38),
                Location = new Point(172, 13)
            };
            btnDiscard.Click += (s, e) => DiscardSelected();

            btnClose = new ModernActionButton
            {
                Text = "Close",
                Variant = ActionButtonVariant.Ghost,
                ButtonSize = ActionButtonSize.Medium,
                AutoSizeWidth = false,
                Size = new Size(100, 38),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(pnlFooter.Width - 124, 13)
            };
            btnClose.Click += (s, e) => this.Close();

            pnlFooter.Controls.Add(btnRetry);
            pnlFooter.Controls.Add(btnDiscard);
            pnlFooter.Controls.Add(btnClose);

            this.Controls.Add(pnlGrid);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(pnlFooter);
        }

        private void LoadQueue()
        {
            int pending = LocalDb.GetPendingSyncCount();
            string lastSync = ConnectionMonitor.LastSyncedAt.HasValue
                ? ConnectionMonitor.LastSyncedAt.Value.ToString("MMM dd, yyyy hh:mm tt")
                : "Not synced yet";
            string connLabel = ConnectionMonitor.IsOnline ? "Online" : "Offline";

            lblSummary.Text = $"Connection: {connLabel} ({Db.ServerName}) · Pending items: {pending} · Last synced: {lastSync}";

            dgvQueue.Rows.Clear();
            var items = SyncEngineService.GetQueueItems();
            foreach (var item in items)
            {
                int idx = dgvQueue.Rows.Add(
                    item.QueueId,
                    $"{item.EntityType} (#{item.EntityId})",
                    item.Operation,
                    item.Status.ToUpperInvariant(),
                    item.RetryCount,
                    string.IsNullOrWhiteSpace(item.ErrorMessage) ? $"{item.RoleName} · {item.TerminalId}" : item.ErrorMessage
                );
                dgvQueue.Rows[idx].Tag = item;

                if (item.Status is "conflict" or "failed")
                    dgvQueue.Rows[idx].Cells["Status"].Style.ForeColor = UiTheme.RedDanger;
                else if (item.Status == "synced")
                    dgvQueue.Rows[idx].Cells["Status"].Style.ForeColor = UiTheme.EmeraldText;
                else
                    dgvQueue.Rows[idx].Cells["Status"].Style.ForeColor = UiTheme.AmberText;
            }

            UpdateButtons();
        }

        private void UpdateButtons()
        {
            var selected = dgvQueue.SelectedRows.Count > 0 ? dgvQueue.SelectedRows[0].Tag as SyncQueueItemView : null;
            bool canAct = selected != null && selected.Status != "synced";
            btnRetry.Enabled = canAct;
            btnDiscard.Enabled = canAct;
        }

        private async System.Threading.Tasks.Task RunManualSyncAsync()
        {
            btnSyncNow.Enabled = false;
            btnSyncNow.Text = "Syncing...";
            try
            {
                var result = await SyncEngineService.SyncAllAsync(forceRetryPending: true);
                LoadQueue();
                MessageBox.Show(result.Message ?? "Sync finished.", "Sync Status", MessageBoxButtons.OK,
                    result.FailedOrConflictCount > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            }
            finally
            {
                btnSyncNow.Text = "Sync to Cloud";
                btnSyncNow.Enabled = true;
            }
        }

        private async System.Threading.Tasks.Task RetrySelectedAsync()
        {
            if (dgvQueue.SelectedRows.Count == 0 || dgvQueue.SelectedRows[0].Tag is not SyncQueueItemView item)
                return;

            SyncEngineService.RetryItem(item.QueueId);
            await RunManualSyncAsync();
        }

        private void DiscardSelected()
        {
            if (dgvQueue.SelectedRows.Count == 0 || dgvQueue.SelectedRows[0].Tag is not SyncQueueItemView item)
                return;

            var confirm = MessageBox.Show(
                $"Discard local {item.EntityType} {item.Operation} (#{item.EntityId})?\n\nThis will remove the unsynced local change from this device.",
                "Confirm Discard",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (confirm != DialogResult.Yes) return;

            SyncEngineService.DiscardItem(item.QueueId);
            LoadQueue();
        }
    }
}
