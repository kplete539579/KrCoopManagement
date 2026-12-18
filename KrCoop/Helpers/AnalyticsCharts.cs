using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Data.SqlClient;
using KrCoop.Data;

namespace KrCoop.Helpers
{
    public class FundSeriesPoint
    {
        public string Label { get; set; } = "";
        public decimal Collections { get; set; }
        public decimal SavingsAndCapital { get; set; }
    }

    public class AllocationSlice
    {
        public string Name { get; set; } = "";
        public decimal Value { get; set; }
        public Color Color { get; set; }
    }

    /// <summary>
    /// Responsive 65% / 35% Analytics Chart Section for Admin Overview & Financial Reports.
    /// </summary>
    public class AnalyticsSectionPanel : TableLayoutPanel
    {
        private readonly FundGrowthAreaChart _areaChart;
        private readonly PortfolioDonutChart _donutChart;
        private readonly List<Button> _timeframeBtns = new();
        private readonly Panel _pnlBreakdown;
        private string _activeTimeframe = "6M";

        public AnalyticsSectionPanel()
        {
            this.Dock = DockStyle.Top;
            this.Height = 336;
            this.ColumnCount = 2;
            this.RowCount = 1;
            this.BackColor = Color.Transparent;
            this.Padding = new Padding(0, 0, 0, 14);
            this.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 65f));
            this.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 35f));

            // LEFT CARD (65%): FUND GROWTH & COLLECTIONS
            var pnlLeftCard = new ShadowCardPanel
            {
                CornerRadius = 12,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 0, 8, 0),
                Padding = new Padding(20, 16, 20, 14)
            };

            var pnlLeftHeader = new Panel { Dock = DockStyle.Top, Height = 52, BackColor = Color.White };

            var lblLeftTitle = new Label
            {
                Text = "Cooperative Fund Growth & Collections",
                Font = UiTheme.GetFont(10.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 0),
                AutoSize = true,
                UseMnemonic = false
            };

            var lblLeftSub = new Label
            {
                Text = "Loan collections vs. savings & share capital inflows",
                Font = UiTheme.GetFont(8.2f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(0, 22),
                AutoSize = true,
                UseMnemonic = false
            };

            var flpControls = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 2, 0, 0)
            };

            _areaChart = new FundGrowthAreaChart { Dock = DockStyle.Fill, BackColor = Color.White };

            var legCollections = CreateLegendPill("Collections", Color.FromArgb(37, 99, 235), true,
                active => { _areaChart.ShowCollections = active; _areaChart.Invalidate(); });
            var legSavings = CreateLegendPill("Savings & Capital", Color.FromArgb(16, 185, 129), true,
                active => { _areaChart.ShowSavings = active; _areaChart.Invalidate(); });

            flpControls.Controls.Add(legCollections);
            flpControls.Controls.Add(legSavings);

            var pnlTimeframes = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                BackColor = UiTheme.RowDivider,
                Padding = new Padding(3),
                Margin = new Padding(10, 0, 0, 0)
            };
            foreach (var tf in new[] { "7D", "30D", "6M", "1Y" })
            {
                var btn = UiTheme.CreateFilterChip(tf, tf == _activeTimeframe, 42, 24);
                btn.Margin = new Padding(1);
                btn.Click += (s, e) =>
                {
                    _activeTimeframe = tf;
                    foreach (var b in _timeframeBtns)
                        UiTheme.ApplyFilterChipStyle(b, b == btn);
                    LoadFromDatabase(_activeTimeframe);
                };
                _timeframeBtns.Add(btn);
                pnlTimeframes.Controls.Add(btn);
            }
            flpControls.Controls.Add(pnlTimeframes);

            pnlLeftHeader.Controls.Add(lblLeftTitle);
            pnlLeftHeader.Controls.Add(lblLeftSub);
            pnlLeftHeader.Controls.Add(flpControls);

            pnlLeftCard.Controls.Add(_areaChart);
            pnlLeftCard.Controls.Add(pnlLeftHeader);
            _areaChart.BringToFront();

            // RIGHT CARD (35%): CAPITAL & PORTFOLIO ALLOCATION DONUT
            var pnlRightCard = new ShadowCardPanel
            {
                CornerRadius = 12,
                Dock = DockStyle.Fill,
                Margin = new Padding(8, 0, 0, 0),
                Padding = new Padding(20, 16, 20, 14)
            };

            var pnlRightHeader = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Color.White };
            pnlRightHeader.Controls.Add(new Label
            {
                Text = "Capital & Portfolio Allocation",
                Font = UiTheme.GetFont(10.8f, FontStyle.Bold),
                ForeColor = UiTheme.TextDark,
                Location = new Point(0, 0),
                AutoSize = true,
                UseMnemonic = false
            });
            pnlRightHeader.Controls.Add(new Label
            {
                Text = "Current cooperative fund distribution",
                Font = UiTheme.GetFont(8.2f),
                ForeColor = UiTheme.TextMuted,
                Location = new Point(0, 22),
                AutoSize = true,
                UseMnemonic = false
            });

            _pnlBreakdown = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 76,
                BackColor = Color.White,
                Padding = new Padding(0, 6, 0, 0)
            };

            _donutChart = new PortfolioDonutChart { Dock = DockStyle.Fill, BackColor = Color.White };

            pnlRightCard.Controls.Add(_donutChart);
            pnlRightCard.Controls.Add(_pnlBreakdown);
            pnlRightCard.Controls.Add(pnlRightHeader);
            _donutChart.BringToFront();

            this.Controls.Add(pnlLeftCard, 0, 0);
            this.Controls.Add(pnlRightCard, 1, 0);
        }

        private Button CreateLegendPill(string text, Color dotColor, bool initial, Action<bool> onToggle)
        {
            bool active = initial;
            var btn = new Button
            {
                Text = "  " + text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.Flat,
                BackColor = UiTheme.CanvasBg,
                ForeColor = UiTheme.TextDark,
                Font = UiTheme.GetFont(7.8f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 2, 6, 0),
                Padding = new Padding(14, 0, 6, 0),
                UseMnemonic = false
            };
            btn.FlatAppearance.BorderSize = 1;
            btn.FlatAppearance.BorderColor = UiTheme.BorderSubtle;
            btn.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using var b = new SolidBrush(active ? dotColor : UiTheme.BorderSecondary);
                e.Graphics.FillEllipse(b, 8, (btn.Height - 8) / 2, 8, 8);
            };
            btn.Click += (s, e) =>
            {
                active = !active;
                btn.ForeColor = active ? UiTheme.TextDark : UiTheme.TextMuted;
                btn.Invalidate();
                onToggle(active);
            };
            return btn;
        }

        public void LoadFromDatabase(string? timeframe = null)
        {
            if (!string.IsNullOrEmpty(timeframe)) _activeTimeframe = timeframe;

            if (!ConnectionMonitor.IsOnline || !Db.IsRemoteHostReachable(2000))
            {
                if (ConnectionMonitor.IsOnline)
                    ConnectionMonitor.SetOffline("Database unreachable — showing cached analytics.");
                LoadFromLocalDb();
                return;
            }

            try
            {
                using var conn = Db.GetOpenConnection();

                var points = BuildBuckets(_activeTimeframe, out DateTime startDate, out bool daily);

                string colSql = daily
                    ? @"SELECT CAST(PaymentDate AS DATE) AS Bucket, ISNULL(SUM(TotalAmountPaid), 0) AS Total
                        FROM dbo.LoanPayments WHERE PaymentDate >= @Start GROUP BY CAST(PaymentDate AS DATE)"
                    : @"SELECT DATEFROMPARTS(YEAR(PaymentDate), MONTH(PaymentDate), 1) AS Bucket, ISNULL(SUM(TotalAmountPaid), 0) AS Total
                        FROM dbo.LoanPayments WHERE PaymentDate >= @Start GROUP BY YEAR(PaymentDate), MONTH(PaymentDate)";

                using (var cmd = new SqlCommand(colSql, conn))
                {
                    cmd.Parameters.AddWithValue("@Start", startDate);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        DateTime d = Convert.ToDateTime(r["Bucket"]).Date;
                        if (points.TryGetValue(d, out var pt))
                            pt.Collections += Convert.ToDecimal(r["Total"]);
                    }
                }

                string savSql = daily
                    ? @"SELECT CAST(TransactionDate AS DATE) AS Bucket, ISNULL(SUM(Amount), 0) AS Total
                        FROM dbo.SavingsTransactions WHERE TransactionType = 'Deposit' AND TransactionDate >= @Start GROUP BY CAST(TransactionDate AS DATE)"
                    : @"SELECT DATEFROMPARTS(YEAR(TransactionDate), MONTH(TransactionDate), 1) AS Bucket, ISNULL(SUM(Amount), 0) AS Total
                        FROM dbo.SavingsTransactions WHERE TransactionType = 'Deposit' AND TransactionDate >= @Start GROUP BY YEAR(TransactionDate), MONTH(TransactionDate)";

                using (var cmd = new SqlCommand(savSql, conn))
                {
                    cmd.Parameters.AddWithValue("@Start", startDate);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        DateTime d = Convert.ToDateTime(r["Bucket"]).Date;
                        if (points.TryGetValue(d, out var pt))
                            pt.SavingsAndCapital += Convert.ToDecimal(r["Total"]);
                    }
                }

                string capSql = daily
                    ? @"SELECT CAST(TransactionDate AS DATE) AS Bucket, ISNULL(SUM(Amount), 0) AS Total
                        FROM dbo.ContributionTransactions WHERE TransactionDate >= @Start GROUP BY CAST(TransactionDate AS DATE)"
                    : @"SELECT DATEFROMPARTS(YEAR(TransactionDate), MONTH(TransactionDate), 1) AS Bucket, ISNULL(SUM(Amount), 0) AS Total
                        FROM dbo.ContributionTransactions WHERE TransactionDate >= @Start GROUP BY YEAR(TransactionDate), MONTH(TransactionDate)";

                using (var cmd = new SqlCommand(capSql, conn))
                {
                    cmd.Parameters.AddWithValue("@Start", startDate);
                    using var r = cmd.ExecuteReader();
                    while (r.Read())
                    {
                        DateTime d = Convert.ToDateTime(r["Bucket"]).Date;
                        if (points.TryGetValue(d, out var pt))
                            pt.SavingsAndCapital += Convert.ToDecimal(r["Total"]);
                    }
                }

                _areaChart.SetData(points.Values.ToList());

                decimal shareCap = 0m, savingsPool = 0m, loanPortfolio = 0m;
                using (var cmd = new SqlCommand("SELECT ISNULL(SUM(TotalContributed), 0) FROM dbo.ContributionAccounts", conn))
                    shareCap = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                using (var cmd = new SqlCommand("SELECT ISNULL(SUM(Balance), 0) FROM dbo.SavingsAccounts", conn))
                    savingsPool = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);
                using (var cmd = new SqlCommand("SELECT ISNULL(SUM(RemainingBalance), 0) FROM dbo.Loans WHERE Status = 'Released'", conn))
                    loanPortfolio = Convert.ToDecimal(cmd.ExecuteScalar() ?? 0m);

                var slices = new List<AllocationSlice>
                {
                    new AllocationSlice { Name = "Share Capital", Value = shareCap, Color = Color.FromArgb(37, 99, 235) },
                    new AllocationSlice { Name = "Savings Pool", Value = savingsPool, Color = Color.FromArgb(14, 165, 233) },
                    new AllocationSlice { Name = "Loan Portfolio", Value = loanPortfolio, Color = Color.FromArgb(139, 92, 246) }
                };

                _donutChart.SetData(slices);
                RenderBreakdown(slices);
            }
            catch (SqlException)
            {
                ConnectionMonitor.SetOffline("Database unreachable — showing cached analytics.");
                LoadFromLocalDb();
            }
            catch (Exception ex)
            {
                ErrorLogger.Log(ex, "AnalyticsSectionPanel.LoadFromDatabase");
            }
        }

        private void LoadFromLocalDb()
        {
            try
            {
                LocalDb.Initialize();
                using var conn = LocalDb.GetOpenConnection();

                var points = BuildBuckets(_activeTimeframe, out DateTime startDate, out bool daily);

                void AccumulateLocal(string sql, Action<FundSeriesPoint, decimal> apply)
                {
                    try
                    {
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = sql;
                        using var r = cmd.ExecuteReader();
                        while (r.Read())
                        {
                            if (r.IsDBNull(0) || r.IsDBNull(1)) continue;
                            if (!DateTime.TryParse(r.GetValue(0)?.ToString(), out var dt)) continue;
                            if (dt < startDate) continue;

                            var bucket = daily ? dt.Date : new DateTime(dt.Year, dt.Month, 1);
                            if (points.TryGetValue(bucket, out var pt))
                                apply(pt, Convert.ToDecimal(r.GetDouble(1)));
                        }
                    }
                    catch { }
                }

                AccumulateLocal("SELECT PaymentDate, TotalAmountPaid FROM LocalLoanPayments;",
                    (pt, val) => pt.Collections += val);
                AccumulateLocal("SELECT TransactionDate, Amount FROM LocalSavingsTransactions WHERE TransactionType = 'Deposit';",
                    (pt, val) => pt.SavingsAndCapital += val);
                AccumulateLocal("SELECT TransactionDate, Amount FROM LocalContributionTransactions;",
                    (pt, val) => pt.SavingsAndCapital += val);

                _areaChart.SetData(points.Values.ToList());

                decimal ReadScalar(string sql)
                {
                    try
                    {
                        using var cmd = conn.CreateCommand();
                        cmd.CommandText = sql;
                        var val = cmd.ExecuteScalar();
                        return val == null || val == DBNull.Value ? 0m : Convert.ToDecimal(val);
                    }
                    catch { return 0m; }
                }

                decimal shareCap = ReadScalar("SELECT COALESCE(SUM(TotalContributed), 0) FROM LocalContributionAccounts;");
                decimal savingsPool = ReadScalar("SELECT COALESCE(SUM(Balance), 0) FROM LocalSavingsAccounts;");
                decimal loanPortfolio = ReadScalar("SELECT COALESCE(SUM(RemainingBalance), 0) FROM LocalLoans WHERE Status = 'Released';");

                var slices = new List<AllocationSlice>
                {
                    new AllocationSlice { Name = "Share Capital", Value = shareCap, Color = Color.FromArgb(37, 99, 235) },
                    new AllocationSlice { Name = "Savings Pool", Value = savingsPool, Color = Color.FromArgb(14, 165, 233) },
                    new AllocationSlice { Name = "Loan Portfolio", Value = loanPortfolio, Color = Color.FromArgb(139, 92, 246) }
                };

                _donutChart.SetData(slices);
                RenderBreakdown(slices);
            }
            catch
            {
                // Keep UI responsive if local cache is empty
            }
        }

        private static Dictionary<DateTime, FundSeriesPoint> BuildBuckets(string tf, out DateTime startDate, out bool daily)
        {
            var dict = new Dictionary<DateTime, FundSeriesPoint>();
            if (tf == "7D")
            {
                daily = true;
                startDate = DateTime.Today.AddDays(-6);
                for (int i = 0; i < 7; i++)
                {
                    var d = startDate.AddDays(i);
                    dict[d] = new FundSeriesPoint { Label = d.ToString("MMM dd") };
                }
            }
            else if (tf == "30D")
            {
                daily = true;
                startDate = DateTime.Today.AddDays(-29);
                for (int i = 0; i < 30; i++)
                {
                    var d = startDate.AddDays(i);
                    dict[d] = new FundSeriesPoint { Label = (i % 5 == 0 || i == 29) ? d.ToString("MMM dd") : "" };
                }
            }
            else if (tf == "1Y")
            {
                daily = false;
                startDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-11);
                for (int i = 0; i < 12; i++)
                {
                    var d = startDate.AddMonths(i);
                    dict[d] = new FundSeriesPoint { Label = d.ToString("MMM yy") };
                }
            }
            else
            {
                daily = false;
                startDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-5);
                for (int i = 0; i < 6; i++)
                {
                    var d = startDate.AddMonths(i);
                    dict[d] = new FundSeriesPoint { Label = d.ToString("MMM yy") };
                }
            }
            return dict;
        }

        private void RenderBreakdown(List<AllocationSlice> slices)
        {
            _pnlBreakdown.Controls.Clear();
            decimal total = slices.Sum(x => x.Value);
            int y = 4;

            foreach (var s in slices)
            {
                decimal pct = total > 0 ? (s.Value / total) * 100m : 0m;
                var row = new Panel { Location = new Point(0, y), Size = new Size(_pnlBreakdown.Width, 22), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };

                var dot = new Panel { Size = new Size(8, 8), Location = new Point(2, 7), BackColor = s.Color };
                UiTheme.ApplyRoundedRegion(dot, 4);

                var lblName = new Label
                {
                    Text = s.Name,
                    Font = UiTheme.GetFont(8.2f),
                    ForeColor = UiTheme.TextMuted,
                    Location = new Point(16, 2),
                    AutoSize = true
                };

                var lblVal = new Label
                {
                    Text = $"₱{s.Value:N0}  ({pct:0.#}%)",
                    Font = UiTheme.GetFont(8.2f, FontStyle.Bold),
                    ForeColor = UiTheme.TextDark,
                    Dock = DockStyle.Right,
                    AutoSize = true,
                    TextAlign = ContentAlignment.MiddleRight
                };

                row.Controls.Add(dot);
                row.Controls.Add(lblName);
                row.Controls.Add(lblVal);
                _pnlBreakdown.Controls.Add(row);
                y += 23;
            }
        }
    }

    internal class FundGrowthAreaChart : Control
    {
        private List<FundSeriesPoint> _data = new();
        private int _hoverIndex = -1;
        public bool ShowCollections { get; set; } = true;
        public bool ShowSavings { get; set; } = true;

        public FundGrowthAreaChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Cross;
        }

        public void SetData(List<FundSeriesPoint> data)
        {
            _data = data ?? new();
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_data.Count < 2) return;
            var plot = new Rectangle(58, 12, Math.Max(40, Width - 74), Math.Max(40, Height - 42));
            float step = (float)plot.Width / (_data.Count - 1);
            int idx = (int)Math.Round((e.X - plot.Left) / step);
            idx = Math.Clamp(idx, 0, _data.Count - 1);
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            var plot = new Rectangle(58, 12, Math.Max(40, Width - 74), Math.Max(40, Height - 42));

            decimal maxVal = 0m;
            if (_data.Count > 0)
            {
                if (ShowCollections) maxVal = Math.Max(maxVal, _data.Max(d => d.Collections));
                if (ShowSavings) maxVal = Math.Max(maxVal, _data.Max(d => d.SavingsAndCapital));
            }
            if (maxVal <= 0m) maxVal = 20000m;
            else maxVal *= 1.18m;

            using (var gridPen = new Pen(UiTheme.RowDivider, 1) { DashStyle = DashStyle.Dash })
            using (var axisFont = UiTheme.GetFont(7.8f))
            {
                for (int i = 0; i <= 4; i++)
                {
                    int y = plot.Bottom - (int)(plot.Height * (i / 4f));
                    g.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    decimal tick = maxVal * (i / 4m);
                    string lbl = FormatCompactPeso(tick);
                    TextRenderer.DrawText(g, lbl, axisFont, new Rectangle(0, y - 9, plot.Left - 8, 18),
                        Color.FromArgb(148, 163, 184), TextFormatFlags.Right | TextFormatFlags.VerticalCenter);
                }
            }

            if (_data.Count < 2) return;

            var colPts = new PointF[_data.Count];
            var savPts = new PointF[_data.Count];
            float step = (float)plot.Width / (_data.Count - 1);

            for (int i = 0; i < _data.Count; i++)
            {
                float x = plot.Left + i * step;
                colPts[i] = new PointF(x, plot.Bottom - (float)(_data[i].Collections / maxVal) * plot.Height);
                savPts[i] = new PointF(x, plot.Bottom - (float)(_data[i].SavingsAndCapital / maxVal) * plot.Height);

                if (!string.IsNullOrEmpty(_data[i].Label))
                {
                    using var xFont = UiTheme.GetFont(7.8f);
                    TextRenderer.DrawText(g, _data[i].Label, xFont,
                        new Rectangle((int)x - 28, plot.Bottom + 6, 56, 18),
                        Color.FromArgb(148, 163, 184), TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
                }
            }

            if (ShowCollections)
            {
                using var areaPath = new GraphicsPath();
                areaPath.AddCurve(colPts, 0.35f);
                areaPath.AddLine(colPts[^1].X, plot.Bottom, colPts[0].X, plot.Bottom);
                areaPath.CloseFigure();

                using (var fill = new LinearGradientBrush(plot, Color.FromArgb(48, 37, 99, 235), Color.FromArgb(0, 37, 99, 235), LinearGradientMode.Vertical))
                    g.FillPath(fill, areaPath);

                using var linePen = new Pen(Color.FromArgb(37, 99, 235), 2.4f);
                g.DrawCurve(linePen, colPts, 0.35f);
            }

            if (ShowSavings)
            {
                using var savPen = new Pen(Color.FromArgb(16, 185, 129), 2f) { DashStyle = DashStyle.Dash };
                g.DrawCurve(savPen, savPts, 0.35f);
            }

            if (_hoverIndex >= 0 && _hoverIndex < _data.Count)
            {
                float hx = colPts[_hoverIndex].X;
                using (var crossPen = new Pen(UiTheme.BorderSecondary, 1) { DashStyle = DashStyle.Dot })
                    g.DrawLine(crossPen, hx, plot.Top, hx, plot.Bottom);

                if (ShowCollections) DrawHoverDot(g, colPts[_hoverIndex], Color.FromArgb(37, 99, 235));
                if (ShowSavings) DrawHoverDot(g, savPts[_hoverIndex], Color.FromArgb(16, 185, 129));

                var pt = _data[_hoverIndex];
                string tipTitle = string.IsNullOrEmpty(pt.Label) ? $"Day {_hoverIndex + 1}" : pt.Label;
                string line1 = $"Collections: ₱{pt.Collections:N2}";
                string line2 = $"Savings/Cap: ₱{pt.SavingsAndCapital:N2}";

                int boxW = 196, boxH = 62;
                int bx = (int)hx + 12;
                if (bx + boxW > Width - 4) bx = (int)hx - boxW - 12;
                int by = plot.Top + 6;

                var tipRect = new Rectangle(bx, by, boxW, boxH);
                using (var path = UiTheme.CreateRoundedPath(tipRect, 8))
                using (var bg = new SolidBrush(UiTheme.TextDark))
                    g.FillPath(bg, path);

                using var fBold = UiTheme.GetFont(7.8f, FontStyle.Bold);
                using var fReg = UiTheme.GetFont(7.8f);
                TextRenderer.DrawText(g, tipTitle, fBold, new Rectangle(bx + 10, by + 6, boxW - 20, 16), Color.FromArgb(148, 163, 184));
                TextRenderer.DrawText(g, line1, fReg, new Rectangle(bx + 10, by + 23, boxW - 20, 16), Color.White);
                TextRenderer.DrawText(g, line2, fReg, new Rectangle(bx + 10, by + 39, boxW - 20, 16), Color.FromArgb(110, 231, 183));
            }
        }

        private static void DrawHoverDot(Graphics g, PointF p, Color c)
        {
            g.FillEllipse(Brushes.White, p.X - 5, p.Y - 5, 10, 10);
            using var b = new SolidBrush(c);
            g.FillEllipse(b, p.X - 3.5f, p.Y - 3.5f, 7, 7);
        }

        private static string FormatCompactPeso(decimal v)
        {
            if (v >= 1_000_000m) return $"₱{v / 1_000_000m:0.#}M";
            if (v >= 1_000m) return $"₱{v / 1_000m:0.#}k";
            return $"₱{v:0}";
        }
    }

    internal class PortfolioDonutChart : Control
    {
        private List<AllocationSlice> _slices = new();
        private int _hoverIndex = -1;

        public PortfolioDonutChart()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetData(List<AllocationSlice> slices)
        {
            _slices = slices ?? new();
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            decimal total = _slices.Sum(s => s.Value);
            if (total <= 0) return;

            int size = Math.Min(Width - 20, Height - 12);
            if (size < 60) return;
            var cx = Width / 2f;
            var cy = Height / 2f;
            float dx = e.X - cx, dy = e.Y - cy;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            float outerR = size / 2f;
            float innerR = outerR * 0.72f;

            int hit = -1;
            if (dist >= innerR - 6 && dist <= outerR + 6)
            {
                float angle = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI) + 90f;
                if (angle < 0) angle += 360f;
                float start = 0f;
                for (int i = 0; i < _slices.Count; i++)
                {
                    float sweep = (float)(_slices[i].Value / total) * 360f;
                    if (angle >= start && angle <= start + sweep) { hit = i; break; }
                    start += sweep;
                }
            }
            if (hit != _hoverIndex) { _hoverIndex = hit; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hoverIndex = -1;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            int size = Math.Min(Width - 20, Height - 12);
            if (size < 60) return;

            float thickness = size * 0.14f;
            var ringRect = new RectangleF((Width - size) / 2f + thickness / 2f, (Height - size) / 2f + thickness / 2f,
                                          size - thickness, size - thickness);

            decimal total = _slices.Sum(s => s.Value);
            if (total <= 0)
            {
                using var bgPen = new Pen(UiTheme.RowDivider, thickness);
                g.DrawEllipse(bgPen, ringRect);
            }
            else
            {
                float start = -90f;
                for (int i = 0; i < _slices.Count; i++)
                {
                    float sweep = (float)(_slices[i].Value / total) * 360f;
                    if (sweep <= 0.5f) continue;

                    using var pen = new Pen(_slices[i].Color, i == _hoverIndex ? thickness + 3f : thickness)
                    {
                        StartCap = LineCap.Round,
                        EndCap = LineCap.Round
                    };
                    g.DrawArc(pen, ringRect, start + 2f, Math.Max(1f, sweep - 4f));
                    start += sweep;
                }
            }

            var centerRect = new Rectangle(0, Height / 2 - 22, Width, 16);
            var valRect = new Rectangle(0, Height / 2 - 4, Width, 24);
            using (var fLbl = UiTheme.GetFont(7.8f))
            using (var fVal = UiTheme.GetFont(11.5f, FontStyle.Bold))
            {
                TextRenderer.DrawText(g, "Total Funds", fLbl, centerRect, UiTheme.TextMuted, TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, $"₱{total:N0}", fVal, valRect, UiTheme.TextDark, TextFormatFlags.HorizontalCenter);
            }

            if (_hoverIndex >= 0 && _hoverIndex < _slices.Count && total > 0)
            {
                var s = _slices[_hoverIndex];
                decimal pct = (s.Value / total) * 100m;
                var tipRect = new Rectangle(Math.Max(6, (Width - 178) / 2), 4, 178, 28);
                using (var path = UiTheme.CreateRoundedPath(tipRect, 8))
                using (var bg = new SolidBrush(UiTheme.TextDark))
                    g.FillPath(bg, path);

                using var fTip = UiTheme.GetFont(7.8f, FontStyle.Bold);
                TextRenderer.DrawText(g, $"{s.Name}: ₱{s.Value:N2} ({pct:0.#}%)", fTip, tipRect, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }
}
