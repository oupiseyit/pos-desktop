using System.Drawing.Drawing2D;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B2 · Dashboard: today's net sales, count, low stock; net sales trend (7/30 days); payment mix; top products.</summary>
sealed class DashboardPage : UserControl
{
    readonly ReportService _reports;
    readonly TrendChart _chart = new() { Dock = DockStyle.Fill };

    public DashboardPage(ReportService reports, SaleService sales, User user, Action<string> openReport)
    {
        _reports = reports;
        BackColor = Theme.Bg;
        AutoScroll = true;
        var today = LocalDays.Today;
        var (count, net) = sales.DaySummary(today);
        var (lastCount, lastNet) = sales.DaySummary(today.AddDays(-7));
        var low = reports.LowStock().Count;

        var hour = DateTime.Now.Hour;
        var greeting = hour < 12 ? "Good morning" : hour < 18 ? "Good afternoon" : "Good evening";
        var openReports = Theme.SecondaryButton("Open reports", 140, 40);
        openReports.Click += (_, _) => openReport("Daily");
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 80, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Theme.PageTitle($"{greeting}, {user.Name}", Theme.Text_("Here's how the shop is doing today.")), 0, 0);
        openReports.Anchor = AnchorStyles.Right;
        header.Controls.Add(openReports, 1, 0);

        // ---- tiles ----
        var vsLast = lastNet == 0 ? "no sales same day last week" : $"{(net - lastNet) / lastNet:+0.0%;-0.0%} vs last {today.AddDays(-7):ddd}";
        var lowLink = Theme.Link("View low-stock report →", () => openReport("Low stock"));
        var tiles = new TableLayoutPanel { Dock = DockStyle.Top, Height = 130, ColumnCount = 3 };
        for (var i = 0; i < 3; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.3f));
        tiles.Controls.Add(Card("Net sales today", Theme.Money(net), Theme.Text_(vsLast, Theme.Small, net >= lastNet ? Theme.Primary : Theme.Danger)), 0, 0);
        tiles.Controls.Add(Card("Number of sales", count.ToString(), Theme.Text_(count == 0 ? "" : $"avg basket {Theme.Money(net / count)} · {count - lastCount:+0;-0;0} vs last week", Theme.Small, Theme.Text2)), 1, 0);
        tiles.Controls.Add(Card("Low stock", low.ToString(), lowLink, low > 0 ? Theme.Warn : Theme.Text), 2, 0);

        // ---- trend + payments ----
        var range7 = Theme.SecondaryButton("7d", 50, 30);
        var range30 = Theme.SecondaryButton("30d", 50, 30);
        var chartTitle = Theme.Text_("", Theme.H2);
        void ShowTrend(int days)
        {
            chartTitle.Text = $"Net sales · last {days} days";
            var from = today.AddDays(1 - days);
            var byDay = reports.Daily(from, today).ToDictionary(d => d.Date, d => d.Total);
            _chart.SetData(Enumerable.Range(0, days).Select(i => from.AddDays(i)).Select(d => (d, byDay.GetValueOrDefault(d))).ToList());
            range7.BackColor = days == 7 ? Theme.Primary50 : Theme.Surface;
            range30.BackColor = days == 30 ? Theme.Primary50 : Theme.Surface;
        }
        range7.Click += (_, _) => ShowTrend(7);
        range30.Click += (_, _) => ShowTrend(30);
        var chartHead = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        chartTitle.Margin = new Padding(0, 4, 20, 0);
        chartHead.Controls.AddRange([chartTitle, range7, range30]);
        var chartBox = Box();
        chartBox.Controls.Add(_chart);
        chartBox.Controls.Add(chartHead);

        var payments = reports.Payments(today, today);
        var payBox = Box();
        var payTotal = payments.Sum(p => p.Amount);
        var payCol = Theme.Column(Theme.Text_("Payment methods today", Theme.H2));
        foreach (var m in Enum.GetValues<PaymentMethod>())
        {
            var amount = payments.FirstOrDefault(p => p.Method == m)?.Amount ?? 0;
            payCol.Controls.Add(new PayBar(m.ToString(), amount, payTotal, m switch { PaymentMethod.Cash => Theme.Primary, PaymentMethod.Card => Theme.Info, _ => Theme.Text3 }));
        }
        payCol.Controls.Add(new PayBar("Total", payTotal, 0, Theme.Text));
        payBox.Controls.Add(payCol);

        var middle = new TableLayoutPanel { Dock = DockStyle.Top, Height = 300, ColumnCount = 2 };
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
        middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
        middle.Controls.Add(chartBox, 0, 0);
        middle.Controls.Add(payBox, 1, 0);

        // ---- top products ----
        var top = Theme.Grid();
        top.Columns.AddRange([Theme.Col("#", 20, number: true), Theme.Col("Product", 200), Theme.Col("Qty", 60, number: true), Theme.Col("Net sales", 80, number: true)]);
        var rank = 1;
        foreach (var p in reports.Products(today, today).Take(5)) top.Rows.Add(rank++, p.Name, p.Qty, Theme.Money(p.Net));
        if (rank == 1) top.Rows.Add("", "No sales yet today", "", "");
        var seeAll = Theme.Link("See all", () => openReport("Products"));
        var topHead = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        var topTitle = Theme.Text_("Top products today", Theme.H2);
        topTitle.Margin = new Padding(0, 4, 20, 0);
        seeAll.Margin = new Padding(0, 8, 0, 0);
        topHead.Controls.AddRange([topTitle, seeAll]);
        var topBox = Box();
        topBox.Dock = DockStyle.Top;
        topBox.Height = 300;
        topBox.Controls.Add(top);
        topBox.Controls.Add(topHead);

        // Dock order: last added sits on top
        Controls.Add(topBox);
        Controls.Add(Gap());
        Controls.Add(middle);
        Controls.Add(Gap());
        Controls.Add(tiles);
        Controls.Add(header);
        ShowTrend(7);
    }

    static Panel Gap() => new() { Dock = DockStyle.Top, Height = 14 };

    static Panel Box() => new() { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(18), Margin = new Padding(0, 0, 14, 0) };

    static Panel Card(string label, string value, Control foot, Color? valueColor = null)
    {
        var card = Box();
        var big = Theme.Text_(value, new Font("Consolas", 24f, FontStyle.Bold), valueColor ?? Theme.Text);
        card.Controls.Add(Theme.Column(Theme.Text_(label, Theme.Body, Theme.Text2), big, foot));
        return card;
    }

    /// <summary>"Cash ▬▬▬▬░░░ 719.50". A total of 0 draws just the label and amount (for the Total line).</summary>
    sealed class PayBar : Control
    {
        readonly string _label;
        readonly decimal _amount, _of;
        readonly Color _color;
        static readonly Font MonoBold = new(Theme.Mono, FontStyle.Bold);

        public PayBar(string label, decimal amount, decimal of, Color color)
        {
            (_label, _amount, _of, _color) = (label, amount, of, color);
            Size = new Size(380, 36);
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Theme.Surface);
            var bold = _of == 0;
            TextRenderer.DrawText(g, _label, bold ? Theme.Bold : Theme.Body, new Rectangle(0, 0, 80, Height), Theme.Text, TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, Theme.Money(_amount), bold ? MonoBold : Theme.Mono, new Rectangle(0, 0, Width, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
            if (bold) return;
            var track = new Rectangle(84, Height / 2 - 4, Width - 84 - 100, 8);
            using var bg = new SolidBrush(Theme.Surface2);
            using var fg = new SolidBrush(_color);
            g.FillRectangle(bg, track);
            if (_of > 0) g.FillRectangle(fg, track with { Width = (int)(track.Width * (double)(_amount / _of)) });
        }
    }

    /// <summary>Area line chart of daily net sales, labelled with weekdays (7 days) or dates (30 days).</summary>
    sealed class TrendChart : Control
    {
        List<(DateOnly Day, decimal Net)> _data = [];

        public TrendChart() => DoubleBuffered = true;

        public void SetData(List<(DateOnly, decimal)> data)
        {
            _data = data;
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Surface);
            if (_data.Count < 2) return;
            var plot = new Rectangle(10, 24, Width - 20, Height - 54);
            var max = Math.Max(1m, _data.Max(d => d.Net));
            PointF At(int i) => new(plot.X + plot.Width * i / (float)(_data.Count - 1), plot.Bottom - (float)(_data[i].Net / max) * plot.Height);

            using var grid = new Pen(Theme.Border) { DashStyle = DashStyle.Dash };
            for (var k = 0; k <= 2; k++) g.DrawLine(grid, plot.X, plot.Y + plot.Height * k / 2, plot.Right, plot.Y + plot.Height * k / 2);

            var points = Enumerable.Range(0, _data.Count).Select(At).ToArray();
            using var area = new GraphicsPath();
            area.AddLines(points);
            area.AddLine(points[^1], new PointF(points[^1].X, plot.Bottom));
            area.AddLine(new PointF(points[^1].X, plot.Bottom), new PointF(points[0].X, plot.Bottom));
            using var fill = new SolidBrush(Color.FromArgb(40, Theme.Primary));
            g.FillPath(fill, area);
            using var line = new Pen(Theme.Primary, 2.5f);
            g.DrawLines(line, points);
            g.FillEllipse(Brushes.White, points[^1].X - 5, points[^1].Y - 5, 10, 10);
            g.DrawEllipse(line, points[^1].X - 5, points[^1].Y - 5, 10, 10);
            TextRenderer.DrawText(g, Theme.Money(_data[^1].Net), Theme.Small, new Point((int)points[^1].X - 60, (int)points[^1].Y - 22), Theme.Text2);

            var step = _data.Count <= 7 ? 1 : 5;
            for (var i = 0; i < _data.Count; i += step)
            {
                var label = i == _data.Count - 1 ? "Today" : _data.Count <= 7 ? _data[i].Day.ToString("ddd") : _data[i].Day.ToString("dd/MM");
                TextRenderer.DrawText(g, label, Theme.Small, new Rectangle((int)points[i].X - 30, plot.Bottom + 8, 60, 20), Theme.Text3, TextFormatFlags.HorizontalCenter);
            }
        }
    }
}
