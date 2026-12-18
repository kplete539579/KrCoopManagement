using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using KrCoop.Helpers;
using KrCoop.Models;
using KrCoop.Services;

namespace KrCoop.Forms
{
    /// <summary>
    /// Displays the exact QuestPDF A5-landscape Official Receipt preview with Save as PDF and Print actions.
    /// </summary>
    public class OfficialReceiptPreviewForm : Form
    {
        private readonly OfficialReceiptData _data;
        private PictureBox picPreview = null!;
        private Label lblTitle = null!;
        private Label lblSub = null!;
        private ModernActionButton btnRefreshPreview = null!;
        private ModernActionButton btnSaveCsv = null!;
        private ModernActionButton btnSavePdf = null!;
        private ModernActionButton btnPrint = null!;
        private ModernActionButton btnClose = null!;
        private System.Drawing.Image? _currentImage;

        public OfficialReceiptPreviewForm(OfficialReceiptData data)
        {
            _data = data;
            _data.IsReprint = OfficialReceiptPdfService.IsAlreadyPrinted(_data.ReceiptNumber);

            this.DoubleBuffered = true;
            BuildUi();
            RenderPreview();
        }

        private void BuildUi()
        {
            this.Text = $"Official Receipt — OR-{_data.ReceiptNumber}";
            this.Size = new Size(920, 680);
            this.MinimumSize = new Size(780, 560);
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = UiTheme.CanvasBg;
            this.Icon = UiTheme.GetAppIcon();

            // Header
            var pnlHeader = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                BackColor = UiTheme.SurfaceWhite,
                Padding = new Padding(24, 14, 24, 12)
            };
            pnlHeader.Paint += (s, e) =>
            {
                using var p = new Pen(UiTheme.BorderSubtle, 1f);
                e.Graphics.DrawLine(p, 0, pnlHeader.Height - 1, pnlHeader.Width, pnlHeader.Height - 1);
            };

            lblTitle = new Label
            {
                Text = _data.IsReprint
                    ? $"Official Receipt Preview · {_data.ReceiptNumber} (REPRINT)"
                    : $"Official Receipt Preview · {_data.ReceiptNumber}",
                Font = UiTheme.GetFont(12.5f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(24, 12),
                AutoSize = true,
                UseMnemonic = false
            };

            lblSub = new Label
            {
                Text = "A5 Landscape · Identical layout for Preview, PDF, and Printout",
                Font = UiTheme.GetFont(8.8f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(24, 38),
                AutoSize = true,
                UseMnemonic = false
            };

            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);

            // Preview Canvas
            var pnlCenter = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.CanvasBg,
                Padding = new Padding(24, 18, 24, 18)
            };

            var pnlPaper = new RoundedCardPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = 10,
                BackColor = Color.White,
                BorderColor = UiTheme.BorderSecondary,
                Padding = new Padding(12)
            };

            picPreview = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White
            };
            pnlPaper.Controls.Add(picPreview);
            pnlCenter.Controls.Add(pnlPaper);

            // Footer Action Bar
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

            var flpLeft = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.SurfaceWhite
            };

            btnRefreshPreview = new ModernActionButton
            {
                Text = "Preview",
                Variant = ActionButtonVariant.Ghost,
                Margin = new Padding(0)
            };
            btnRefreshPreview.Click += (s, e) => RenderPreview();
            flpLeft.Controls.Add(btnRefreshPreview);

            var flpRight = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.SurfaceWhite
            };

            btnClose = new ModernActionButton
            {
                Text = "Close",
                Variant = ActionButtonVariant.Ghost,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnClose.Click += (s, e) => this.Close();

            btnSaveCsv = new ModernActionButton
            {
                Text = "Export CSV",
                Variant = ActionButtonVariant.Secondary,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnSaveCsv.Click += BtnSaveCsv_Click;

            btnSavePdf = new ModernActionButton
            {
                Text = "Save as PDF",
                Variant = ActionButtonVariant.Secondary,
                Margin = new Padding(0, 0, 10, 0)
            };
            btnSavePdf.Click += BtnSavePdf_Click;

            btnPrint = new ModernActionButton
            {
                Text = "Print",
                Variant = ActionButtonVariant.Primary,
                Margin = new Padding(0)
            };
            btnPrint.Click += BtnPrint_Click;

            flpRight.Controls.AddRange(new Control[] { btnClose, btnSaveCsv, btnSavePdf, btnPrint });
            pnlFooter.Controls.Add(flpLeft);
            pnlFooter.Controls.Add(flpRight);

            this.Controls.Add(pnlCenter);
            this.Controls.Add(pnlHeader);
            this.Controls.Add(pnlFooter);
        }

        private void RenderPreview()
        {
            try
            {
                _data.IsReprint = OfficialReceiptPdfService.IsAlreadyPrinted(_data.ReceiptNumber);
                lblTitle.Text = _data.IsReprint
                    ? $"Official Receipt Preview · {_data.ReceiptNumber} (REPRINT)"
                    : $"Official Receipt Preview · {_data.ReceiptNumber}";

                var images = OfficialReceiptPdfService.RenderPreviewImages(_data, 180);
                if (images.Count > 0)
                {
                    _currentImage?.Dispose();
                    using var ms = new MemoryStream(images[0]);
                    _currentImage = Image.FromStream(ms);
                    picPreview.Image = _currentImage;
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "OfficialReceiptPreviewForm.RenderPreview");
                MessageBox.Show($"Unable to render receipt preview.\n\n{ex.Message}", "Preview Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void BtnSaveCsv_Click(object? sender, EventArgs e)
        {
            try
            {
                using var sfd = new SaveFileDialog
                {
                    Title = "Export Official Receipt as CSV",
                    Filter = "CSV File (*.csv)|*.csv",
                    FileName = $"OR-{_data.ReceiptNumber}.csv",
                    DefaultExt = "csv",
                    AddExtension = true
                };

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                OfficialReceiptPdfService.SaveCsv(_data, sfd.FileName);
                UiTheme.ShowToast(this, $"Official Receipt exported to CSV: OR-{_data.ReceiptNumber}.csv");
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "OfficialReceiptPreviewForm.BtnSaveCsv");
                MessageBox.Show($"Could not export the CSV file. Make sure the file is not open in another program.\n\nDetails: {ex.Message}",
                    "Export CSV Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSavePdf_Click(object? sender, EventArgs e)
        {
            try
            {
                using var sfd = new SaveFileDialog
                {
                    Title = "Save Official Receipt as PDF",
                    Filter = "PDF Document (*.pdf)|*.pdf",
                    FileName = $"OR-{_data.ReceiptNumber}.pdf",
                    DefaultExt = "pdf",
                    AddExtension = true
                };

                if (sfd.ShowDialog(this) != DialogResult.OK) return;

                OfficialReceiptPdfService.SavePdf(_data, sfd.FileName);
                RenderPreview();
                MessageBox.Show($"Official Receipt saved to:\n{sfd.FileName}", "PDF Saved",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "OfficialReceiptPreviewForm.BtnSavePdf");
                MessageBox.Show($"Could not save the PDF file. Make sure the file is not open in another program.\n\nDetails: {ex.Message}",
                    "Save PDF Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnPrint_Click(object? sender, EventArgs e)
        {
            try
            {
                bool printed = OfficialReceiptPdfService.PrintReceipt(_data, this);
                if (printed)
                {
                    RenderPreview();
                    MessageBox.Show($"Official Receipt {_data.ReceiptNumber} sent to printer.", "Print Complete",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "OfficialReceiptPreviewForm.BtnPrint");
                MessageBox.Show($"Could not print the receipt. Please check that a printer is connected and ready.\n\nDetails: {ex.Message}",
                    "Print Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _currentImage?.Dispose();
                _currentImage = null;
            }
            base.Dispose(disposing);
        }
    }
}
