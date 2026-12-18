using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using KrCoop.Controllers;
using KrCoop.Helpers;

namespace KrCoop.Forms
{
    public partial class LoginForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        private TextBox txtUsername = null!;
        private TextBox txtPassword = null!;
        private GradientPillButton btnLogin = null!;
        private Label lblError = null!;
        private Panel pnlFormContainer = null!;
        private bool _passwordVisible = false;

        public LoginForm()
        {
            try { InitializeComponent(); } catch { }
            this.DoubleBuffered = true;
            BuildUi();
        }

        private void BuildUi()
        {
            this.Text = "KrCoop — Sign In";
            this.Icon = UiTheme.GetAppIcon();
            this.FormBorderStyle = FormBorderStyle.None;
            this.Size = new Size(920, 540);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = UiTheme.SurfaceWhite;

            this.Paint += (s, e) =>
            {
                using var pen = new Pen(UiTheme.BorderSubtle, 1.5f);
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };

            // 1. LEFT BRAND PANEL (#0F172A -> #1E293B + GEOMETRIC GRID & GLOW)
            var pnlLeft = new BrandShowcasePanel
            {
                Dock = DockStyle.Left,
                Width = 360,
                Padding = new Padding(32, 30, 32, 26)
            };
            pnlLeft.MouseDown += DragForm;

            var logoMark = UiTheme.CreateLogoBadge(40, 10);
            logoMark.Location = new Point(32, 28);

            var lblBrand = new Label
            {
                Text = "KrCoop",
                Font = UiTheme.GetFont(17f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Location = new Point(82, 32),
                AutoSize = true,
                UseMnemonic = false
            };

            var lblSystemSub = new Label
            {
                Text = "Cooperative Financial Management ERP",
                Font = UiTheme.GetFont(8.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                BackColor = Color.Transparent,
                Location = new Point(32, 78),
                AutoSize = true,
                UseMnemonic = false
            };

            var pillTrack = new SoftPillBadge
            {
                PillText = "IT13/L · IT PROFESSIONAL TRACK",
                FillColor = Color.FromArgb(20, 255, 255, 255),
                BorderColor = Color.FromArgb(35, 255, 255, 255),
                TextColor = Color.FromArgb(191, 219, 254),
                CornerRadius = 11,
                TextSize = 7.3f,
                Size = new Size(218, 24),
                Location = new Point(32, 112)
            };

            var lblValueHeadline = new Label
            {
                Text = "Unified workspace for modern\ncooperative finance.",
                Font = UiTheme.GetFont(13f, FontStyle.Bold),
                ForeColor = Color.FromArgb(241, 245, 249),
                BackColor = Color.Transparent,
                Location = new Point(32, 184),
                AutoSize = true,
                MaximumSize = new Size(296, 0),
                UseMnemonic = false
            };

            var pnlHighlights = new FlowLayoutPanel
            {
                Location = new Point(32, 248),
                Size = new Size(296, 150),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.Transparent
            };
            AddHighlightRow(pnlHighlights, "\uE716", "Role-Based Cooperative Operations");
            AddHighlightRow(pnlHighlights, "\uE825", "Flat-Rate Loan & Amortization Tracking");
            AddHighlightRow(pnlHighlights, "\uE8A5", "Real-Time Ledger & Audit Trails");

            var pillStation = new SoftPillBadge
            {
                PillText = "Station 01 — Main Office · LocalDB Ready",
                FillColor = Color.FromArgb(22, 33, 54),
                BorderColor = Color.FromArgb(42, 56, 84),
                TextColor = Color.FromArgb(203, 213, 225),
                DotColor = Color.FromArgb(34, 197, 94),
                CornerRadius = 12,
                TextSize = 7.8f,
                TextStyle = FontStyle.Regular,
                Size = new Size(288, 28),
                Location = new Point(32, 482)
            };

            pnlLeft.Controls.AddRange(new Control[]
            {
                logoMark, lblBrand, lblSystemSub, pillTrack,
                lblValueHeadline, pnlHighlights, pillStation
            });

            // 2. RIGHT SIGN-IN PANEL
            var pnlRight = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = UiTheme.SurfaceWhite
            };
            pnlRight.MouseDown += DragForm;

            var btnClose = new RoundedCloseButton
            {
                Size = new Size(32, 32),
                Location = new Point(pnlRight.Width - 44, 12),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            btnClose.Click += (s, e) =>
            {
                this.DialogResult = DialogResult.Cancel;
                this.Close();
            };

            pnlFormContainer = new Panel
            {
                Size = new Size(400, 368),
                BackColor = UiTheme.SurfaceWhite
            };

            var lblSignInTitle = new Label
            {
                Text = "Sign in to KrCoop",
                Font = UiTheme.GetFont(19f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 0),
                AutoSize = true,
                UseMnemonic = false
            };

            var lblSignInSub = new Label
            {
                Text = "Enter your authorized cooperative staff credentials below.",
                Font = UiTheme.GetFont(9f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(2, 44),
                AutoSize = true,
                MaximumSize = new Size(398, 0),
                UseMnemonic = false
            };

            var lblUser = new Label
            {
                Text = "Username",
                Font = UiTheme.GetFont(8.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 88),
                AutoSize = true
            };
            var pnlUsernameBox = CreateModernInput(out txtUsername, "\uE77B", "Enter staff username...", isPassword: false, 400, 42);
            pnlUsernameBox.Location = new Point(0, 110);

            var lblPass = new Label
            {
                Text = "Password",
                Font = UiTheme.GetFont(8.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 166),
                AutoSize = true
            };
            var pnlPasswordBox = CreateModernInput(out txtPassword, "\uE72E", "Enter password...", isPassword: true, 400, 42);
            pnlPasswordBox.Location = new Point(0, 188);

            btnLogin = new GradientPillButton
            {
                ButtonText = "Sign In to Workspace  →",
                CornerRadius = 10,
                Size = new Size(400, 44),
                Location = new Point(0, 250)
            };
            btnLogin.Click += BtnLogin_Click;

            lblError = new Label
            {
                Location = new Point(0, 306),
                Size = new Size(400, 48),
                Font = UiTheme.GetFont(8.5f),
                ForeColor = Color.FromArgb(185, 28, 28),
                BackColor = Color.FromArgb(254, 242, 242),
                Padding = new Padding(12, 6, 12, 6),
                TextAlign = ContentAlignment.MiddleLeft,
                Visible = false,
                UseMnemonic = false
            };

            pnlFormContainer.Controls.AddRange(new Control[]
            {
                lblSignInTitle, lblSignInSub,
                lblUser, pnlUsernameBox,
                lblPass, pnlPasswordBox,
                btnLogin, lblError
            });

            var pnlSecurityFooter = new Panel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                MinimumSize = new Size(0, 24),
                BackColor = UiTheme.SurfaceWhite
            };

            var lblShieldIcon = new Label
            {
                Text = "\uEA18",
                Font = new Font("Segoe MDL2 Assets", 9.5f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(0, 3),
                Size = new Size(18, 18),
                TextAlign = ContentAlignment.MiddleCenter
            };

            var lblSecurityNote = new Label
            {
                Text = "Protected by PBKDF2-SHA256 authentication & immutable audit logging.",
                Font = UiTheme.GetFont(7.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                Location = new Point(22, 3),
                AutoSize = true,
                MaximumSize = new Size(460, 0),
                UseMnemonic = false
            };

            pnlSecurityFooter.Controls.Add(lblShieldIcon);
            pnlSecurityFooter.Controls.Add(lblSecurityNote);

            void CenterForm()
            {
                pnlFormContainer.Location = new Point(
                    Math.Max(24, (pnlRight.Width - pnlFormContainer.Width) / 2),
                    Math.Max(48, (pnlRight.Height - pnlFormContainer.Height) / 2 - 12));
                pnlSecurityFooter.Location = new Point(
                    Math.Max(24, (pnlRight.Width - pnlSecurityFooter.Width) / 2),
                    pnlRight.Height - 40);
            }
            pnlRight.Resize += (s, e) => CenterForm();

            pnlRight.Controls.Add(btnClose);
            pnlRight.Controls.Add(pnlFormContainer);
            pnlRight.Controls.Add(pnlSecurityFooter);

            this.Controls.Add(pnlRight);
            this.Controls.Add(pnlLeft);
            CenterForm();

            txtUsername.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; BtnLogin_Click(s, e); } };
            txtPassword.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; BtnLogin_Click(s, e); } };
        }

        private void AddHighlightRow(FlowLayoutPanel host, string glyph, string text)
        {
            var row = new Panel
            {
                Size = new Size(292, 34),
                Margin = new Padding(0, 0, 0, 8),
                BackColor = Color.Transparent
            };

            var icon = new Label
            {
                Text = glyph,
                Font = new Font("Segoe MDL2 Assets", 10f),
                ForeColor = Color.FromArgb(96, 165, 250),
                BackColor = Color.Transparent,
                Location = new Point(0, 4),
                Size = new Size(24, 24),
                TextAlign = ContentAlignment.MiddleLeft
            };

            var lbl = new Label
            {
                Text = text,
                Font = UiTheme.GetFont(9f),
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.Transparent,
                Location = new Point(28, 5),
                AutoSize = true,
                UseMnemonic = false
            };

            row.Controls.Add(icon);
            row.Controls.Add(lbl);
            host.Controls.Add(row);
        }

        private Panel CreateModernInput(out TextBox innerTextBox, string leadingGlyph, string placeholder, bool isPassword, int width, int height)
        {
            bool focused = false;
            var wrapper = new Panel
            {
                Size = new Size(width, height),
                BackColor = Color.White,
                Padding = new Padding(38, 10, isPassword ? 38 : 12, 8)
            };

            var lblIcon = new Label
            {
                Text = leadingGlyph,
                Font = new Font("Segoe MDL2 Assets", 10f),
                ForeColor = UiTheme.TextMuted,
                BackColor = Color.White,
                Location = new Point(12, 11),
                Size = new Size(20, 20),
                TextAlign = ContentAlignment.MiddleCenter
            };

            var txt = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = UiTheme.GetFont(9.5f),
                ForeColor = UiTheme.TextDark,
                BackColor = Color.White,
                Dock = DockStyle.Fill,
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };

            txt.Enter += (s, e) => { focused = true; lblIcon.ForeColor = UiTheme.PrimaryBlue; wrapper.Invalidate(); };
            txt.Leave += (s, e) => { focused = false; lblIcon.ForeColor = UiTheme.TextMuted; wrapper.Invalidate(); };

            wrapper.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, wrapper.Width - 1, wrapper.Height - 1);
                using var path = UiTheme.CreateRoundedPath(rect, 8);
                using var fill = new SolidBrush(Color.White);
                using var pen = new Pen(focused ? UiTheme.PrimaryBlue : UiTheme.BorderInput, focused ? 1.6f : 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            };

            wrapper.Controls.Add(txt);
            wrapper.Controls.Add(lblIcon);

            if (isPassword)
            {
                var btnEye = new Button
                {
                    Text = "\uE7B3",
                    Font = new Font("Segoe MDL2 Assets", 10f),
                    ForeColor = UiTheme.TextMuted,
                    BackColor = Color.White,
                    FlatStyle = FlatStyle.Flat,
                    Size = new Size(28, 28),
                    Location = new Point(width - 34, 7),
                    Cursor = Cursors.Hand,
                    TabStop = false
                };
                btnEye.FlatAppearance.BorderSize = 0;
                btnEye.FlatAppearance.MouseOverBackColor = UiTheme.RowDivider;
                btnEye.Click += (s, e) =>
                {
                    _passwordVisible = !_passwordVisible;
                    txt.UseSystemPasswordChar = !_passwordVisible;
                    btnEye.ForeColor = _passwordVisible ? UiTheme.PrimaryBlue : UiTheme.TextMuted;
                };
                wrapper.Controls.Add(btnEye);
                btnEye.BringToFront();
            }

            innerTextBox = txt;
            return wrapper;
        }

        private void BtnLogin_Click(object? sender, EventArgs e)
        {
            lblError.Visible = false;
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                ShowError("Please enter both your username and password.");
                return;
            }

            btnLogin.Enabled = false;
            btnLogin.ButtonText = "Authenticating...";
            btnLogin.Invalidate();
            this.Cursor = Cursors.WaitCursor;

            try
            {
                var result = new AuthController().Login(username, password);
                if (result.Success)
                {
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                else
                {
                    ShowError(result.ErrorMessage ?? "Sign-in failed.");
                }
            }
            finally
            {
                btnLogin.Enabled = true;
                btnLogin.ButtonText = "Sign In to Workspace  →";
                btnLogin.Invalidate();
                this.Cursor = Cursors.Default;
            }
        }

        private void ShowError(string message)
        {
            lblError.Text = "⚠  " + message;
            lblError.Visible = true;
        }

        private void DragForm(object? sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(this.Handle, 0xA1, 0x2, 0);
            }
        }

        private class BrandShowcasePanel : Panel
        {
            public BrandShowcasePanel()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                var rect = ClientRectangle;
                if (rect.Width <= 0 || rect.Height <= 0) return;

                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                using (var grad = new LinearGradientBrush(rect, UiTheme.SidebarTop, UiTheme.SidebarBottom, LinearGradientMode.Vertical))
                    g.FillRectangle(grad, rect);

                using (var gridPen = new Pen(Color.FromArgb(10, 255, 255, 255), 1))
                {
                    for (int x = 32; x < rect.Width; x += 32)
                        g.DrawLine(gridPen, x, 0, x, rect.Height);
                    for (int y = 32; y < rect.Height; y += 32)
                        g.DrawLine(gridPen, 0, y, rect.Width, y);
                }

                var glowBounds = new Rectangle(rect.Width - 220, -90, 320, 320);
                using var path = new GraphicsPath();
                path.AddEllipse(glowBounds);
                using var pgb = new PathGradientBrush(path)
                {
                    CenterColor = Color.FromArgb(34, 37, 99, 235),
                    SurroundColors = new[] { Color.FromArgb(0, 37, 99, 235) }
                };
                g.FillEllipse(pgb, glowBounds);
            }
        }

        private class RoundedCloseButton : Control
        {
            private bool _hover;

            public RoundedCloseButton()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var r = new Rectangle(0, 0, Width - 1, Height - 1);

                if (_hover)
                {
                    using var path = UiTheme.CreateRoundedPath(r, 8);
                    using var brush = new SolidBrush(UiTheme.RowDivider);
                    g.FillPath(brush, path);
                }

                using var f = new Font("Segoe MDL2 Assets", 9f);
                TextRenderer.DrawText(g, "\uE8BB", f, r, _hover ? UiTheme.TextDark : UiTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
