using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace KrCoop.Helpers
{
    public enum PaymentStatus
    {
        Paid,
        Upcoming,
        Grace,
        Overdue,
        Penalty
    }

    /// <summary>
    /// Modern SaaS/Fintech WinForms Theme Engine (100% Native C# .NET 8).
    /// </summary>
    public static class UiTheme
    {
        // ====================================================================
        // DESIGN TOKENS (8-PT GRID, RADII, SEMANTIC PALETTE)
        // ====================================================================
        public static class Tokens
        {
            public static readonly Color Canvas = Color.FromArgb(248, 250, 252);           // #F8FAFC
            public static readonly Color Surface = Color.White;                            // #FFFFFF
            public static readonly Color Border = Color.FromArgb(226, 232, 240);           // #E2E8F0
            public static readonly Color BorderSecondary = Color.FromArgb(203, 213, 225);  // #CBD5E1
            public static readonly Color RowHover = Color.FromArgb(241, 245, 249);         // #F1F5F9
            public static readonly Color RowSelect = Color.FromArgb(239, 246, 255);        // #EFF6FF

            public static readonly Color SidebarTop = Color.FromArgb(15, 23, 42);          // #0F172A
            public static readonly Color SidebarBottom = Color.FromArgb(30, 41, 59);       // #1E293B

            public static readonly Color TextStrong = Color.FromArgb(15, 23, 42);          // #0F172A
            public static readonly Color TextBody = Color.FromArgb(51, 65, 85);            // #334155
            public static readonly Color TextMuted = Color.FromArgb(100, 116, 139);        // #64748B
            public static readonly Color TextFaint = Color.FromArgb(148, 163, 184);        // #94A3B8

            public static readonly Color Primary = Color.FromArgb(37, 99, 235);            // #2563EB
            public static readonly Color PrimaryHover = Color.FromArgb(29, 78, 216);       // #1D4ED8
            public static readonly Color FocusRing = Color.FromArgb(191, 219, 254);        // #BFDBFE

            // 8-pt spacing scale
            public const int Space4 = 4;
            public const int Space8 = 8;
            public const int Space12 = 12;
            public const int Space16 = 16;
            public const int Space24 = 24;
            public const int Space32 = 32;

            // Radii
            public const int RadiusSm = 8;
            public const int RadiusMd = 12;
        }

        public static (Color Fg, Color Bg) StatusColors(PaymentStatus status) => status switch
        {
            PaymentStatus.Paid => (Color.FromArgb(22, 101, 52), Color.FromArgb(220, 252, 231)),     // #166534 / #DCFCE7
            PaymentStatus.Upcoming => (Color.FromArgb(29, 78, 216), Color.FromArgb(219, 234, 254)), // #1D4ED8 / #DBEAFE
            PaymentStatus.Grace => (Color.FromArgb(146, 64, 14), Color.FromArgb(254, 243, 199)),    // #92400E / #FEF3C7
            PaymentStatus.Overdue => (Color.FromArgb(185, 28, 28), Color.FromArgb(254, 226, 226)),  // #B91C1C / #FEE2E2
            PaymentStatus.Penalty => (Color.FromArgb(127, 29, 29), Color.FromArgb(254, 202, 202)),  // #7F1D1D / #FECACA
            _ => (Tokens.TextMuted, Tokens.RowHover)
        };

        // ====================================================================
        // MODERN SAAS / FINTECH COLOR PALETTE (BACKED BY TOKENS)
        // ====================================================================
        public static readonly Color SidebarTop = Tokens.SidebarTop;
        public static readonly Color SidebarBottom = Tokens.SidebarBottom;
        public static readonly Color SidebarBg = Tokens.SidebarTop;
        public static readonly Color SidebarHover = Tokens.SidebarBottom;
        public static readonly Color SidebarActiveBg = Tokens.Primary;
        public static readonly Color SidebarActiveBorder = Color.FromArgb(79, 70, 229);
        public static readonly Color SidebarAccent = Color.FromArgb(59, 130, 246);

        public static readonly Color GradientBlueStart = Tokens.Primary;
        public static readonly Color GradientBlueEnd = Color.FromArgb(79, 70, 229);
        public static readonly Color PrimaryBlue = Tokens.Primary;
        public static readonly Color PrimaryBlueHover = Tokens.PrimaryHover;

        public static readonly Color CanvasBg = Tokens.Canvas;
        public static readonly Color SurfaceWhite = Tokens.Surface;
        public static readonly Color InputBg = Tokens.Canvas;
        public static readonly Color RowDivider = Tokens.Border;
        public static readonly Color RowHoverBg = Tokens.RowHover;
        public static readonly Color BorderSubtle = Tokens.Border;
        public static readonly Color BorderSecondary = Tokens.BorderSecondary;
        public static readonly Color BorderInput = Tokens.BorderSecondary;

        public static readonly Color TextDark = Tokens.TextStrong;
        public static readonly Color TextMuted = Tokens.TextMuted;
        public static readonly Color RowSelectBg = Tokens.RowSelect;

        public static readonly Color EmeraldText = Color.FromArgb(5, 150, 105);         // #059669
        public static readonly Color CyanText = Color.FromArgb(8, 145, 178);            // #0891B2
        public static readonly Color PurpleText = Color.FromArgb(124, 58, 237);         // #7C3AED
        public static readonly Color AmberText = Color.FromArgb(217, 119, 6);           // #D97706
        public static readonly Color RedDanger = Color.FromArgb(220, 38, 38);           // #DC2626

        // Action Button Tokens (Primary #2563EB; Navy reserved for sidebar & headings)
        public static readonly Color BtnPrimaryBg = Tokens.Primary;
        public static readonly Color BtnPrimaryText = Tokens.Surface;
        public static readonly Color BtnPrimaryHover = Tokens.PrimaryHover;

        public static readonly Color BtnSecondaryBg = Color.FromArgb(232, 236, 243);    // #E8ECF3
        public static readonly Color BtnSecondaryText = Tokens.TextStrong;
        public static readonly Color BtnSecondaryHover = Color.FromArgb(218, 224, 235); // #DAE0EB

        public static readonly Color BtnDangerOutlineBg = Tokens.Surface;
        public static readonly Color BtnDangerOutlineText = Color.FromArgb(155, 74, 74);// #9B4A4A
        public static readonly Color BtnDangerOutlineBorder = Color.FromArgb(226, 207, 207); // #E2CFCF
        public static readonly Color BtnDangerOutlineHover = Color.FromArgb(250, 243, 243);  // #FAF3F3

        public static readonly Color BtnGhostBg = Color.Transparent;
        public static readonly Color BtnGhostText = Tokens.TextMuted;
        public static readonly Color BtnGhostHover = Tokens.RowHover;

        public static readonly Color BtnFocusRing = Tokens.FocusRing;
        public static bool AnimationsEnabled => SystemInformation.IsMenuAnimationEnabled && !SystemInformation.TerminalServerSession;

        // Compatibility aliases
        public static Color PrimaryGreen => PrimaryBlue;
        public static Color PrimaryHover => PrimaryBlueHover;
        public static Color PineDark => SidebarTop;
        public static Color MintAccent => SidebarAccent;
        public static Color ActionBlue => PrimaryBlue;
        public static Color ActionAmber => AmberText;
        public static Color ActionRed => RedDanger;

        private static readonly PrivateFontCollection _privateFonts = new PrivateFontCollection();
        private static readonly FontFamily? _embeddedInterFamily = TryLoadEmbeddedInter();
        private static readonly string _fontFamilyName = ResolveFontFamily();
        private static readonly string _iconFontFamilyName = ResolveIconFontFamily();
        private static readonly TextInfo _textInfo = CultureInfo.InvariantCulture.TextInfo;

        private static FontFamily? TryLoadEmbeddedInter()
        {
            try
            {
                string fontsDir = Path.Combine(AppContext.BaseDirectory, "Fonts");
                if (!Directory.Exists(fontsDir)) return null;

                foreach (string ttf in Directory.GetFiles(fontsDir, "Inter*.ttf"))
                    _privateFonts.AddFontFile(ttf);

                return _privateFonts.Families.FirstOrDefault(f =>
                    f.Name.Contains("Inter", StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveFontFamily()
        {
            if (_embeddedInterFamily != null) return _embeddedInterFamily.Name;
            try
            {
                using var fonts = new InstalledFontCollection();
                if (fonts.Families.Any(f => f.Name.Equals("Inter", StringComparison.OrdinalIgnoreCase)))
                    return "Inter";
                if (fonts.Families.Any(f => f.Name.Equals("Segoe UI Variable Text", StringComparison.OrdinalIgnoreCase)))
                    return "Segoe UI Variable Text";
                return "Segoe UI";
            }
            catch
            {
                return "Segoe UI";
            }
        }

        private static string ResolveIconFontFamily()
        {
            try
            {
                using var fonts = new InstalledFontCollection();
                if (fonts.Families.Any(f => f.Name.Equals("Segoe Fluent Icons", StringComparison.OrdinalIgnoreCase)))
                    return "Segoe Fluent Icons";
                return "Segoe MDL2 Assets";
            }
            catch
            {
                return "Segoe MDL2 Assets";
            }
        }

        public static Font GetFont(float size, FontStyle style = FontStyle.Regular)
            => _embeddedInterFamily != null
                ? new Font(_embeddedInterFamily, size, style)
                : new Font(_fontFamilyName, size, style);

        // Keep money columns in Segoe UI for aligned tabular digits
        public static Font GetNumericFont(float size, FontStyle style = FontStyle.Regular)
            => new Font("Segoe UI", size, style);

        public static Font GetIconFont(float size, FontStyle style = FontStyle.Regular)
            => new Font(_iconFontFamilyName, size, style);

        // Unified Type Scale (18pt/24px title, 21pt/28px KPI, 10.5pt/14px body, 9pt/12px label, 8.75pt table header)
        public static Font GetPageTitleFont() => GetFont(18f, FontStyle.Bold);
        public static Font GetKpiValueFont() => GetNumericFont(21f, FontStyle.Bold);
        public static Font GetBodyFont(FontStyle style = FontStyle.Regular) => GetFont(10.5f, style);
        public static Font GetLabelFont() => GetFont(9f, FontStyle.Bold);
        public static Font GetTableHeaderFont() => GetFont(8.75f, FontStyle.Bold);

        public static string ToTitleCase(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";
            return _textInfo.ToTitleCase(input.Trim().ToLowerInvariant());
        }

        // ====================================================================
        // SHARED MODULE HELPERS
        // ====================================================================
        public static Panel CreateLightHeader(string title, string subtitle, Control? rightActionControl = null)
        {
            var pnl = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Tokens.Surface,
                Padding = new Padding(Tokens.Space24, Tokens.Space12, Tokens.Space24, Tokens.Space12)
            };
            pnl.Paint += (s, e) =>
            {
                using var pen = new Pen(Tokens.Border, 1);
                e.Graphics.DrawLine(pen, 0, pnl.Height - 1, pnl.Width, pnl.Height - 1);
            };

            var lblTitle = new Label
            {
                Text = title,
                Font = GetPageTitleFont(),
                ForeColor = Tokens.TextStrong,
                Location = new Point(Tokens.Space24, 10),
                AutoSize = true,
                UseMnemonic = false
            };

            var lblSub = new Label
            {
                Text = subtitle,
                Font = GetFont(9f),
                ForeColor = Tokens.TextMuted,
                Location = new Point(Tokens.Space24 + 1, 44),
                AutoSize = true,
                UseMnemonic = false
            };

            pnl.Controls.Add(lblTitle);
            pnl.Controls.Add(lblSub);

            if (rightActionControl != null)
            {
                void PositionRightControl()
                {
                    int x = Math.Max(Tokens.Space24, pnl.ClientSize.Width - rightActionControl.Width - Tokens.Space24);
                    int y = Math.Max(8, (pnl.ClientSize.Height - rightActionControl.Height) / 2);
                    rightActionControl.Location = new Point(x, y);
                }

                rightActionControl.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                pnl.Controls.Add(rightActionControl);
                PositionRightControl();
                pnl.Resize += (s, e) => PositionRightControl();
                rightActionControl.SizeChanged += (s, e) => PositionRightControl();
            }

            return pnl;
        }

        public static Panel CreateInputContainer(out TextBox innerTextBox, string placeholder = "", bool isPassword = false, int width = 320, int height = 38, Color? bgColor = null)
        {
            bool focused = false;
            Color bg = bgColor ?? InputBg;

            var wrapper = new Panel
            {
                Size = new Size(width, height),
                BackColor = bg,
                Padding = new Padding(12, 9, 12, 8)
            };

            var txt = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = GetFont(9.2f),
                ForeColor = TextDark,
                BackColor = bg,
                Dock = DockStyle.Fill,
                PlaceholderText = placeholder,
                UseSystemPasswordChar = isPassword
            };

            txt.Enter += (s, e) => { focused = true; wrapper.Invalidate(); };
            txt.Leave += (s, e) => { focused = false; wrapper.Invalidate(); };

            wrapper.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                var rect = new Rectangle(0, 0, wrapper.Width - 1, wrapper.Height - 1);
                using var path = CreateRoundedPath(rect, 10);
                using var fill = new SolidBrush(bg);
                using var pen = new Pen(focused ? PrimaryBlue : BorderSubtle, focused ? 1.5f : 1f);
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            };

            wrapper.Controls.Add(txt);
            innerTextBox = txt;
            return wrapper;
        }

        public static Button CreateRoundedButton(string text, Color backColor, Color foreColor, int width = 128, int height = 36, int radius = 10)
        {
            var btn = new Button
            {
                Text = text,
                Size = new Size(width, height),
                BackColor = backColor,
                ForeColor = foreColor,
                FlatStyle = FlatStyle.Flat,
                Font = GetFont(8.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                UseMnemonic = false,
                Margin = new Padding(4, 0, 4, 0)
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.Resize += (s, e) => ApplyRoundedRegion(btn, radius);
            ApplyRoundedRegion(btn, radius);
            return btn;
        }

        public static Button CreateButton(string text, Color backColor, Color foreColor, int width = 128, int height = 36)
            => CreateRoundedButton(text, backColor, foreColor, width, height, 10);

        public static Button CreateFilterChip(string text, bool active, int width = 76, int height = 30)
        {
            var pill = new CrispFilterChipButton(text, active, width, height);
            return pill;
        }

        public static void ApplyFilterChipStyle(Button pill, bool active)
        {
            if (pill is CrispFilterChipButton chip)
            {
                chip.IsActive = active;
                return;
            }
            pill.BackColor = active ? BtnPrimaryBg : BtnSecondaryBg;
            pill.ForeColor = active ? BtnPrimaryText : BtnSecondaryText;
            pill.Font = GetFont(9.75f, FontStyle.Regular);
            pill.FlatAppearance.MouseOverBackColor = active ? BtnPrimaryHover : BtnSecondaryHover;
        }

        public static void ApplyHighQualityGraphics(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        }

        private static Image? _cachedEmblem;
        private static Icon? _cachedIcon;

        public static Image? GetLogoEmblem()
        {
            if (_cachedEmblem != null) return _cachedEmblem;
            try
            {
                var asm = Assembly.GetExecutingAssembly();
                string? resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.EndsWith("krcoop_logo.png", StringComparison.OrdinalIgnoreCase));
                if (resName == null) return null;

                using var stream = asm.GetManifestResourceStream(resName);
                if (stream == null) return null;
                using var full = Image.FromStream(stream);

                // Crop centered square emblem (3-people circle + Peso coin)
                int side = (int)(full.Height * 0.66f);
                int srcX = Math.Max(0, (full.Width - side) / 2);
                int srcY = Math.Max(0, (int)(full.Height * 0.03f));
                var bmp = new Bitmap(256, 256, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    ApplyHighQualityGraphics(g);
                    g.Clear(Color.Transparent);
                    g.DrawImage(full, new Rectangle(0, 0, 256, 256), new Rectangle(srcX, srcY, side, side), GraphicsUnit.Pixel);
                }
                _cachedEmblem = bmp;
                return _cachedEmblem;
            }
            catch
            {
                return null;
            }
        }

        public static Icon? GetAppIcon()
        {
            if (_cachedIcon != null) return _cachedIcon;
            try
            {
                if (GetLogoEmblem() is Bitmap bmp)
                {
                    using var small = new Bitmap(bmp, new Size(64, 64));
                    _cachedIcon = Icon.FromHandle(small.GetHicon());
                }
            }
            catch { }
            return _cachedIcon;
        }

        public static Panel CreateLogoBadge(int size = 40, int cornerRadius = 10)
        {
            var badge = new Panel
            {
                Size = new Size(size, size),
                BackColor = Color.Transparent
            };
            badge.Paint += (s, e) =>
            {
                var g = e.Graphics;
                ApplyHighQualityGraphics(g);

                var img = GetLogoEmblem();
                if (img != null)
                {
                    int pad = Math.Max(2, size / 14);
                    g.DrawImage(img, new Rectangle(pad, pad, badge.Width - pad * 2, badge.Height - pad * 2));
                }
            };
            return badge;
        }

        public static Panel CreateRoundedCard(int cornerRadius = 14)
            => new ShadowCardPanel { CornerRadius = cornerRadius };

        public static void StyleDataGridView(DataGridView dgv, int rowHeight = 50)
        {
            dgv.BackgroundColor = Tokens.Surface;
            dgv.BorderStyle = BorderStyle.None;
            dgv.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            dgv.GridColor = Tokens.Border;
            dgv.EnableHeadersVisualStyles = false;
            dgv.RowHeadersVisible = false;
            dgv.AllowUserToAddRows = false;
            dgv.AllowUserToDeleteRows = false;
            dgv.ReadOnly = true;
            dgv.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgv.MultiSelect = false;
            dgv.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgv.RowTemplate.Height = rowHeight;

            dgv.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            dgv.ColumnHeadersHeight = 40;
            dgv.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            dgv.ColumnHeadersDefaultCellStyle.BackColor = Tokens.Canvas;
            dgv.ColumnHeadersDefaultCellStyle.ForeColor = Tokens.TextMuted;
            dgv.ColumnHeadersDefaultCellStyle.Font = GetTableHeaderFont();
            dgv.ColumnHeadersDefaultCellStyle.SelectionBackColor = Tokens.Canvas;
            dgv.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            dgv.ColumnHeadersDefaultCellStyle.Padding = new Padding(8, 0, 8, 0);

            dgv.DefaultCellStyle.BackColor = Tokens.Surface;
            dgv.DefaultCellStyle.ForeColor = Tokens.TextStrong;
            dgv.DefaultCellStyle.Font = GetBodyFont();
            dgv.DefaultCellStyle.SelectionBackColor = Tokens.RowSelect;
            dgv.DefaultCellStyle.SelectionForeColor = Tokens.TextStrong;
            dgv.DefaultCellStyle.Padding = new Padding(8, 4, 8, 4);

            dgv.AlternatingRowsDefaultCellStyle.BackColor = Tokens.Surface;
            dgv.AlternatingRowsDefaultCellStyle.SelectionBackColor = Tokens.RowSelect;
            dgv.AlternatingRowsDefaultCellStyle.SelectionForeColor = Tokens.TextStrong;

            // Enable DoubleBuffered on DataGridView to eliminate scroll/hover flicker
            typeof(DataGridView).GetProperty("DoubleBuffered",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                ?.SetValue(dgv, true, null);

            EnableRowHover(dgv);
        }

        public static void EnableRowHover(DataGridView dgv)
        {
            int hoveredRow = -1;

            // Always draw 1px #E2E8F0 row divider above hover/selection backgrounds so lines never disappear
            dgv.RowPostPaint += (s, e) =>
            {
                if (e.RowIndex < 0) return;
                using var pen = new Pen(BorderSubtle, 1);
                e.Graphics.DrawLine(pen, e.RowBounds.Left, e.RowBounds.Bottom - 1, e.RowBounds.Right - 1, e.RowBounds.Bottom - 1);
            };

            dgv.CellMouseEnter += (s, e) =>
            {
                if (e.RowIndex >= 0 && e.RowIndex != hoveredRow)
                {
                    int prev = hoveredRow;
                    hoveredRow = e.RowIndex;
                    if (prev >= 0 && prev < dgv.Rows.Count)
                        dgv.Rows[prev].DefaultCellStyle.BackColor = SurfaceWhite;
                    dgv.Rows[hoveredRow].DefaultCellStyle.BackColor = RowHoverBg;
                }
            };
            dgv.MouseLeave += (s, e) =>
            {
                if (hoveredRow >= 0 && hoveredRow < dgv.Rows.Count)
                    dgv.Rows[hoveredRow].DefaultCellStyle.BackColor = SurfaceWhite;
                hoveredRow = -1;
            };
        }

        public static Panel CreateStandardKpiCard(
            string title,
            string? sub,
            string? glyph,
            Color iconFg,
            Color iconBg,
            Color valColor,
            out Label valLabel,
            Padding margin)
        {
            var card = new ShadowCardPanel
            {
                Dock = DockStyle.Fill,
                Margin = margin,
                Padding = new Padding(16, 10, 16, 10)
            };

            var pnlTopRow = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };
            var lblTitle = new Label
            {
                Text = title,
                Font = GetFont(7.6f, FontStyle.Bold),
                ForeColor = TextMuted,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false
            };
            pnlTopRow.Controls.Add(lblTitle);

            if (!string.IsNullOrEmpty(glyph))
            {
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
                    using var path = CreateRoundedPath(r, 9);
                    using var bg = new SolidBrush(iconBg);
                    e.Graphics.FillPath(bg, path);
                    using var f = new Font("Segoe MDL2 Assets", 10.5f);
                    TextRenderer.DrawText(e.Graphics, glyph, f, r, iconFg,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                };
                pnlTopRow.Controls.Add(iconBox);
            }

            Label? lblSub = null;
            if (!string.IsNullOrEmpty(sub))
            {
                lblSub = new Label
                {
                    Text = sub,
                    Font = GetFont(7.8f),
                    ForeColor = TextMuted,
                    Dock = DockStyle.Bottom,
                    Height = 16,
                    TextAlign = ContentAlignment.BottomLeft,
                    UseMnemonic = false
                };
            }

            valLabel = new Label
            {
                Text = "0",
                Font = GetFont(14f, FontStyle.Bold),
                ForeColor = valColor,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleRight,
                UseMnemonic = false
            };

            card.Controls.Add(valLabel);
            card.Controls.Add(pnlTopRow);
            if (lblSub != null) card.Controls.Add(lblSub);
            valLabel.BringToFront();
            return card;
        }

        public static void DrawStackedCell(DataGridViewCellPaintingEventArgs e, string topText, string bottomText, Color? topColor = null)
        {
            e.PaintBackground(e.CellBounds, true);

            var topRect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + 7, e.CellBounds.Width - 16, 18);
            var botRect = new Rectangle(e.CellBounds.X + 10, e.CellBounds.Y + 26, e.CellBounds.Width - 16, 16);

            using (var topFont = GetFont(9.2f, FontStyle.Bold))
            using (var botFont = GetFont(7.8f, FontStyle.Regular))
            {
                TextRenderer.DrawText(e.Graphics!, topText, topFont, topRect, topColor ?? TextDark,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(e.Graphics!, bottomText, botFont, botRect, TextMuted,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            e.Handled = true;
        }

        public static void DrawNeutralPill(DataGridViewCellPaintingEventArgs e, string text)
        {
            e.PaintBackground(e.CellBounds, true);

            int pillW = Math.Min(e.CellBounds.Width - 14, 130);
            int pillH = 24;
            var rect = new Rectangle(
                e.CellBounds.X + 8,
                e.CellBounds.Y + (e.CellBounds.Height - pillH) / 2,
                pillW, pillH);

            e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreateRoundedPath(rect, 12))
            using (var brush = new SolidBrush(RowDivider))
                e.Graphics.FillPath(brush, path);

            using var font = GetFont(7.8f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, text, font, rect, Color.FromArgb(71, 85, 105),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            e.Handled = true;
        }

        public static void DrawStatusPill(DataGridViewCellPaintingEventArgs e, string statusText)
        {
            e.PaintBackground(e.CellBounds, true);

            Color bg, fg;
            switch (statusText.Trim().ToLowerInvariant())
            {
                case "released":
                case "active":
                case "paid":
                case "approved":
                case "success":
                case "fully paid":
                    bg = Color.FromArgb(236, 253, 245);
                    fg = EmeraldText;
                    break;
                case "pending":
                case "partial":
                case "unpaid":
                case "warn":
                    bg = Color.FromArgb(255, 247, 237);
                    fg = AmberText;
                    break;
                case "rejected":
                case "overdue":
                case "cancelled":
                case "archived":
                    bg = Color.FromArgb(254, 242, 242);
                    fg = RedDanger;
                    break;
                default:
                    bg = RowDivider;
                    fg = TextMuted;
                    break;
            }

            int pillW = Math.Min(e.CellBounds.Width - 14, 92);
            int pillH = 24;
            var rect = new Rectangle(
                e.CellBounds.X + (e.CellBounds.Width - pillW) / 2,
                e.CellBounds.Y + (e.CellBounds.Height - pillH) / 2,
                pillW, pillH);

            e.Graphics!.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreateRoundedPath(rect, 12))
            using (var brush = new SolidBrush(bg))
                e.Graphics.FillPath(brush, path);

            using var font = GetFont(7.8f, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, statusText, font, rect, fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            e.Handled = true;
        }

        public static void ApplyRoundedRegion(Control ctrl, int radius)
        {
            if (ctrl.Width <= 0 || ctrl.Height <= 0) return;
            using var path = CreateRoundedPath(new Rectangle(0, 0, ctrl.Width, ctrl.Height), radius);
            ctrl.Region = new Region(path);
        }

        public static GraphicsPath CreateRoundedPathF(RectangleF bounds, float radius)
        {
            float d = Math.Max(1f, radius * 2f);
            var path = new GraphicsPath();
            if (radius <= 0 || bounds.Width < d || bounds.Height < d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            int d = Math.Max(1, radius * 2);
            var path = new GraphicsPath();
            if (radius <= 0 || bounds.Width < d || bounds.Height < d)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
        public static void ShowToast(Form? owner, string message, bool isError = false)
        {
            if (owner == null || owner.IsDisposed) return;

            var toast = new RoundedCardPanel
            {
                CornerRadius = Tokens.RadiusSm,
                BackColor = isError ? Color.FromArgb(127, 29, 29) : Tokens.TextStrong,
                BorderColor = isError ? Color.FromArgb(185, 28, 28) : Color.FromArgb(51, 65, 85),
                Height = 42,
                Width = Math.Min(460, Math.Max(260, TextRenderer.MeasureText(message, GetFont(9.5f)).Width + 48)),
                Padding = new Padding(14, 8, 14, 8)
            };

            var lbl = new Label
            {
                Text = message,
                Font = GetFont(9.5f, FontStyle.Regular),
                ForeColor = Tokens.Surface,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
                UseMnemonic = false
            };
            toast.Controls.Add(lbl);

            void PositionToast()
            {
                if (owner.IsDisposed || toast.IsDisposed) return;
                toast.Location = new Point(
                    Math.Max(16, owner.ClientSize.Width - toast.Width - 24),
                    Math.Max(16, owner.ClientSize.Height - toast.Height - 24));
            }

            owner.Controls.Add(toast);
            PositionToast();
            toast.BringToFront();

            EventHandler resizeHandler = (s, e) => PositionToast();
            owner.Resize += resizeHandler;

            var timer = new System.Windows.Forms.Timer { Interval = 3200 };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();
                if (!owner.IsDisposed)
                {
                    owner.Resize -= resizeHandler;
                    owner.Controls.Remove(toast);
                }
                toast.Dispose();
            };
            timer.Start();
        }
    }

    // ========================================================================
    // REUSABLE CONTROLS
    // ========================================================================
    public class RoundedCardPanel : Panel
    {
        public int CornerRadius { get; set; } = 14;
        public Color BorderColor { get; set; } = UiTheme.BorderSubtle;

        public RoundedCardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using var path = UiTheme.CreateRoundedPath(rect, CornerRadius);
            using var brush = new SolidBrush(BackColor);
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.FillPath(brush, path);
            e.Graphics.DrawPath(pen, path);
        }
    }

    public class ShadowCardPanel : Panel
    {
        private Bitmap? _cachedCardBitmap;
        private Size _cachedSize;
        private int _cachedRadius;
        private Color _cachedBorder;

        public int CornerRadius { get; set; } = UiTheme.Tokens.RadiusMd;
        public Color BorderColor { get; set; } = UiTheme.Tokens.Border;

        public ShadowCardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Padding = new Padding(2, 1, 2, 3);
        }

        private void EnsureCachedBitmap()
        {
            if (Width <= 4 || Height <= 4) return;
            if (_cachedCardBitmap != null &&
                _cachedSize == Size &&
                _cachedRadius == CornerRadius &&
                _cachedBorder == BorderColor)
            {
                return;
            }

            _cachedCardBitmap?.Dispose();
            _cachedCardBitmap = new Bitmap(Width, Height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(_cachedCardBitmap))
            {
                UiTheme.ApplyHighQualityGraphics(g);
                g.Clear(Color.Transparent);

                var shadowRect = new Rectangle(1, 2, Width - 3, Height - 3);
                using (var sPath = UiTheme.CreateRoundedPath(shadowRect, CornerRadius))
                using (var sBrush = new SolidBrush(Color.FromArgb(12, 15, 23, 42)))
                    g.FillPath(sBrush, sPath);

                var cardRect = new Rectangle(1, 0, Width - 3, Height - 3);
                using var path = UiTheme.CreateRoundedPath(cardRect, CornerRadius);
                using var fill = new SolidBrush(UiTheme.Tokens.Surface);
                using var pen = new Pen(BorderColor, 1);
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }

            _cachedSize = Size;
            _cachedRadius = CornerRadius;
            _cachedBorder = BorderColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            EnsureCachedBitmap();
            if (_cachedCardBitmap != null)
                e.Graphics.DrawImageUnscaled(_cachedCardBitmap, 0, 0);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _cachedCardBitmap?.Dispose();
                _cachedCardBitmap = null;
            }
            base.Dispose(disposing);
        }
    }

    public class GradientPillButton : Control
    {
        public string ButtonText { get; set; } = "";
        public string ShortcutText { get; set; } = "";
        public int CornerRadius { get; set; } = 10;
        private bool _hover;

        public GradientPillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);

            var rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (var path = UiTheme.CreateRoundedPath(rect, CornerRadius))
            using (var fill = new SolidBrush(_hover ? UiTheme.BtnPrimaryHover : UiTheme.BtnPrimaryBg))
                g.FillPath(fill, path);

            if (string.IsNullOrEmpty(ShortcutText))
            {
                using var font = UiTheme.GetFont(10.5f, FontStyle.Regular);
                TextRenderer.DrawText(g, ButtonText, font, rect, UiTheme.BtnPrimaryText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                var textRect = new Rectangle(14, 0, Width - 52, Height - 2);
                using var font = UiTheme.GetFont(10.5f, FontStyle.Regular);
                TextRenderer.DrawText(g, ButtonText, font, textRect, UiTheme.BtnPrimaryText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                var badgeRect = new Rectangle(Width - 38, (Height - 22) / 2, 26, 18);
                using var bPath = UiTheme.CreateRoundedPath(badgeRect, 5);
                using var bBrush = new SolidBrush(Color.FromArgb(55, 255, 255, 255));
                g.FillPath(bBrush, bPath);
                using var bFont = UiTheme.GetFont(7.2f, FontStyle.Bold);
                TextRenderer.DrawText(g, ShortcutText, bFont, badgeRect, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class OutlinePillButton : Control
    {
        public string ButtonText { get; set; } = "";
        public string ShortcutText { get; set; } = "";
        public int CornerRadius { get; set; } = 10;
        public Color FillColor { get; set; } = Color.White;
        public Color HoverFillColor { get; set; } = Color.FromArgb(248, 250, 252);
        public Color BorderColor { get; set; } = UiTheme.BorderSubtle;
        public Color TextColor { get; set; } = UiTheme.TextDark;
        private bool _hover;

        public OutlinePillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);

            var rect = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
            using (var path = UiTheme.CreateRoundedPathF(rect, CornerRadius))
            using (var fill = new SolidBrush(_hover ? HoverFillColor : FillColor))
            using (var pen = new Pen(BorderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            var textBounds = new Rectangle(1, 1, Width - 3, Height - 3);

            if (string.IsNullOrEmpty(ShortcutText))
            {
                using var font = UiTheme.GetFont(9f, FontStyle.Bold);
                TextRenderer.DrawText(g, ButtonText, font, textBounds, TextColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
            else
            {
                var textRect = new Rectangle(14, 0, Width - 52, Height - 2);
                using var font = UiTheme.GetFont(9f, FontStyle.Bold);
                TextRenderer.DrawText(g, ButtonText, font, textRect, TextColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

                var badgeRect = new Rectangle(Width - 38, (Height - 22) / 2, 26, 18);
                using var bPath = UiTheme.CreateRoundedPath(badgeRect, 5);
                using var bBrush = new SolidBrush(UiTheme.RowDivider);
                g.FillPath(bBrush, bPath);
                using var bFont = UiTheme.GetFont(7.2f, FontStyle.Bold);
                TextRenderer.DrawText(g, ShortcutText, bFont, badgeRect, UiTheme.TextMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class SoftPillBadge : Control
    {
        public string PillText { get; set; } = "";
        public Color FillColor { get; set; } = UiTheme.RowSelectBg;
        public Color BorderColor { get; set; } = Color.Transparent;
        public Color TextColor { get; set; } = UiTheme.PrimaryBlue;
        public Color DotColor { get; set; } = Color.Empty;
        public int CornerRadius { get; set; } = 12;
        public float TextSize { get; set; } = 8.2f;
        public FontStyle TextStyle { get; set; } = FontStyle.Bold;

        public void SetStatus(PaymentStatus status, string? text = null)
        {
            var (fg, bg) = UiTheme.StatusColors(status);
            TextColor = fg;
            FillColor = bg;
            BorderColor = Color.Transparent;
            if (!string.IsNullOrEmpty(text)) PillText = text;
            Invalidate();
        }

        public SoftPillBadge()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiTheme.CreateRoundedPath(rect, CornerRadius))
            using (var fill = new SolidBrush(FillColor))
            {
                g.FillPath(fill, path);
                if (BorderColor != Color.Transparent)
                {
                    using var pen = new Pen(BorderColor, 1);
                    g.DrawPath(pen, path);
                }
            }

            Rectangle textRect = rect;
            if (!DotColor.IsEmpty)
            {
                using var dotBrush = new SolidBrush(DotColor);
                g.FillEllipse(dotBrush, 10, (Height - 6) / 2, 6, 6);
                textRect = new Rectangle(18, 0, Width - 22, Height);
            }

            using var font = UiTheme.GetFont(TextSize, TextStyle);
            TextRenderer.DrawText(g, PillText, font, textRect, TextColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    public enum ActionButtonVariant
    {
        Primary,
        Secondary,
        OutlineDanger,
        Ghost
    }

    public enum ActionButtonSize
    {
        Small,
        Medium,
        Large,
        IconOnly
    }

    /// <summary>
    /// Reusable muted navy/slate action button (10px radius, 14px/10.5pt medium-regular,
    /// 0.15s hover transition, 3px focus ring, 1px pressed offset, 0.45 disabled opacity, no shadows/gradients).
    /// </summary>
    public class ModernActionButton : Control, IButtonControl
    {
        private ActionButtonVariant _variant = ActionButtonVariant.Primary;
        private ActionButtonSize _buttonSize = ActionButtonSize.Medium;
        private bool _hover;
        private bool _pressed;
        private float _hoverProgress;
        private readonly System.Windows.Forms.Timer _animTimer;

        public DialogResult DialogResult { get; set; } = DialogResult.None;
        public void NotifyDefault(bool value) { }
        public void PerformClick() { if (Enabled) OnClick(EventArgs.Empty); }

        public ActionButtonVariant Variant
        {
            get => _variant;
            set { _variant = value; Invalidate(); }
        }

        public ActionButtonSize ButtonSize
        {
            get => _buttonSize;
            set
            {
                _buttonSize = value;
                Font = value switch
                {
                    ActionButtonSize.Small => UiTheme.GetFont(9.75f, FontStyle.Regular),
                    ActionButtonSize.Large => UiTheme.GetFont(11.25f, FontStyle.Regular),
                    _ => UiTheme.GetFont(10.5f, FontStyle.Regular)
                };
                UpdateSize();
                Invalidate();
            }
        }

        public bool AutoSizeWidth { get; set; } = true;
        public int CornerRadius { get; set; } = 10;

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string Text
        {
            get => base.Text;
            set { base.Text = value ?? ""; UpdateSize(); Invalidate(); }
        }

        public ModernActionButton()
        {
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.SupportsTransparentBackColor |
                ControlStyles.Selectable,
                true);
            BackColor = Color.Transparent;
            Font = UiTheme.GetFont(10.5f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            Height = 46;

            _animTimer = new System.Windows.Forms.Timer { Interval = 15 };
            _animTimer.Tick += (s, e) =>
            {
                float target = (_hover && Enabled) ? 1f : 0f;
                float step = 0.15f;
                if (Math.Abs(_hoverProgress - target) <= step)
                {
                    _hoverProgress = target;
                    _animTimer.Stop();
                }
                else
                {
                    _hoverProgress += (_hoverProgress < target ? step : -step);
                }
                Invalidate();
            };
        }

        private void UpdateSize()
        {
            if (_buttonSize == ActionButtonSize.IconOnly)
            {
                Width = 42;  // 36x36 visual pill + 6px focus-ring margin
                Height = 42;
                return;
            }
            if (!AutoSizeWidth || string.IsNullOrEmpty(Text)) return;
            var measured = TextRenderer.MeasureText(Text, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPrefix);
            int padX = _buttonSize == ActionButtonSize.Small ? 28 : (_buttonSize == ActionButtonSize.Large ? 52 : 44);
            int h = _buttonSize == ActionButtonSize.Small ? 36 : (_buttonSize == ActionButtonSize.Large ? 52 : 46);
            Width = measured.Width + padX + 10;
            Height = h;
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.No;
            if (!Enabled)
            {
                _hover = false;
                _pressed = false;
                _hoverProgress = 0f;
                _animTimer.Stop();
            }
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            if (Enabled)
            {
                _hover = true;
                if (!UiTheme.AnimationsEnabled) { _hoverProgress = 1f; Invalidate(); }
                else _animTimer.Start();
            }
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            if (!UiTheme.AnimationsEnabled) { _hoverProgress = 0f; Invalidate(); }
            else _animTimer.Start();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (Enabled && e.Button == MouseButtons.Left)
            {
                _pressed = true;
                Focus();
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _animTimer.Dispose();
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);

            int pressOffset = (_pressed && Enabled) ? 1 : 0; // active/pressed translateY(1px)
            var btnRect = new Rectangle(4, 4 + pressOffset, Width - 9, Height - 10);
            var btnRectF = new RectangleF(4.5f, 4.5f + pressOffset, Width - 10f, Height - 11f);

            // Focus ring: 3px solid rgba(30,42,74,0.3) with 2px offset
            if (Focused && Enabled)
            {
                var focusRect = new Rectangle(1, 1 + pressOffset, Width - 3, Height - 4);
                using var focusPath = UiTheme.CreateRoundedPath(focusRect, CornerRadius + 2);
                using var focusPen = new Pen(UiTheme.BtnFocusRing, 3f);
                g.DrawPath(focusPen, focusPath);
            }

            Color baseBg, hoverBg, fg, border;
            switch (_variant)
            {
                case ActionButtonVariant.Primary:
                    baseBg = UiTheme.BtnPrimaryBg;
                    hoverBg = UiTheme.BtnPrimaryHover;
                    fg = UiTheme.BtnPrimaryText;
                    border = Color.Transparent;
                    break;
                case ActionButtonVariant.Secondary:
                    baseBg = UiTheme.BtnSecondaryBg;
                    hoverBg = UiTheme.BtnSecondaryHover;
                    fg = UiTheme.BtnSecondaryText;
                    border = Color.Transparent;
                    break;
                case ActionButtonVariant.OutlineDanger:
                    baseBg = UiTheme.BtnDangerOutlineBg;
                    hoverBg = UiTheme.BtnDangerOutlineHover;
                    fg = UiTheme.BtnDangerOutlineText;
                    border = UiTheme.BtnDangerOutlineBorder;
                    break;
                default: // Ghost
                    baseBg = UiTheme.SurfaceWhite;
                    hoverBg = UiTheme.BtnGhostHover;
                    fg = UiTheme.BtnGhostText;
                    border = Color.Transparent;
                    break;
            }

            Color fill = Enabled ? LerpColor(baseBg, hoverBg, _hoverProgress) : ApplyDisabledOpacity(baseBg);
            Color textCol = Enabled ? fg : ApplyDisabledOpacity(fg);
            Color borderCol = border == Color.Transparent ? Color.Transparent : (Enabled ? border : ApplyDisabledOpacity(border));

            using (var path = UiTheme.CreateRoundedPathF(btnRectF, CornerRadius))
            {
                if (_variant != ActionButtonVariant.Ghost || (_hoverProgress > 0.01f && Enabled))
                {
                    using var brush = new SolidBrush(fill);
                    g.FillPath(brush, path);
                }

                if (borderCol != Color.Transparent)
                {
                    using var pen = new Pen(borderCol, 1f);
                    g.DrawPath(pen, path);
                }
            }

            TextRenderer.DrawText(g, Text, Font, btnRect, textCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            return Color.FromArgb(
                (int)(a.A + (b.A - a.A) * t),
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        private static Color ApplyDisabledOpacity(Color c)
        {
            if (c == Color.Transparent) return Color.Transparent;
            return LerpColor(Color.White, c, 0.45f);
        }
    }

    /// <summary>
    /// Anti-aliased filter chip button (replaces jagged Region clipping with GraphicsPath + ClearType).
    /// </summary>
    public class CrispFilterChipButton : Button
    {
        private bool _isActive;
        private bool _hover;

        public bool IsActive
        {
            get => _isActive;
            set { _isActive = value; Invalidate(); }
        }

        public CrispFilterChipButton(string text, bool active, int width = 76, int height = 30)
        {
            _isActive = active;
            Text = text;
            Size = new Size(width, height);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = UiTheme.GetFont(9.75f, FontStyle.Regular);
            Cursor = Cursors.Hand;
            UseMnemonic = false;
            Margin = new Padding(4, 0, 4, 0);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);
            g.Clear(Parent?.BackColor ?? Color.White);

            Color bg = _isActive
                ? (_hover ? UiTheme.BtnPrimaryHover : UiTheme.BtnPrimaryBg)
                : (_hover ? UiTheme.BtnSecondaryHover : UiTheme.BtnSecondaryBg);
            Color fg = _isActive ? UiTheme.BtnPrimaryText : UiTheme.BtnSecondaryText;

            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var path = UiTheme.CreateRoundedPathF(rect, 10f))
            using (var brush = new SolidBrush(bg))
                g.FillPath(brush, path);

            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
    }

    /// <summary>
    /// Clean underline tab control with custom Tokens.FocusRing (suppresses default black dotted focus rectangle).
    /// </summary>
    public class UnderlineTabButton : Control
    {
        private bool _isActive;
        private bool _hover;

        protected override bool ShowFocusCues => false;

        public bool IsActive
        {
            get => _isActive;
            set
            {
                if (_isActive == value) return;
                _isActive = value;
                Font = UiTheme.GetFont(10f, _isActive ? FontStyle.Bold : FontStyle.Regular);
                RecalculateWidth();
                Invalidate();
            }
        }

        [System.Diagnostics.CodeAnalysis.AllowNull]
        public override string Text
        {
            get => base.Text;
            set
            {
                string next = value ?? string.Empty;
                if (base.Text == next) return;
                base.Text = next;
                RecalculateWidth();
                Invalidate();
            }
        }

        public UnderlineTabButton(string text, bool active)
        {
            _isActive = active;
            base.Text = text;
            Height = 38;
            Font = UiTheme.GetFont(10f, active ? FontStyle.Bold : FontStyle.Regular);
            Cursor = Cursors.Hand;
            Margin = new Padding(0, 0, UiTheme.Tokens.Space16, 0);
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable, true);
            RecalculateWidth();
        }

        private void RecalculateWidth()
        {
            var measured = TextRenderer.MeasureText(Text ?? string.Empty, Font, new Size(int.MaxValue, Height), TextFormatFlags.NoPrefix);
            Width = Math.Max(84, measured.Width + 20);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            UiTheme.ApplyHighQualityGraphics(g);
            g.Clear(Parent?.BackColor ?? UiTheme.Tokens.Surface);

            if (Focused)
            {
                var focusRect = new RectangleF(1.5f, 2.5f, Width - 3f, Height - 7f);
                using var focusPath = UiTheme.CreateRoundedPathF(focusRect, UiTheme.Tokens.RadiusSm);
                using var focusPen = new Pen(UiTheme.Tokens.FocusRing, 2f);
                g.DrawPath(focusPen, focusPath);
            }

            Color fg = _isActive
                ? UiTheme.Tokens.TextStrong
                : (_hover ? UiTheme.Tokens.TextBody : UiTheme.Tokens.TextMuted);

            TextRenderer.DrawText(
                g,
                Text,
                Font,
                new Rectangle(0, 0, Width, Height - 4),
                fg,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);

            if (_isActive)
            {
                using var underlineBrush = new SolidBrush(UiTheme.Tokens.Primary);
                g.FillRectangle(underlineBrush, 4, Height - 2, Width - 8, 2);
            }
        }
    }
}
