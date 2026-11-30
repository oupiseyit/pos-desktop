using System.Drawing.Drawing2D;

namespace PosDesktop;

/// <summary>Design tokens from docs/mockups/styles.css, plus small layout/control helpers.</summary>
static class Theme
{
    static Color Hex(string h) => ColorTranslator.FromHtml(h);

    public static readonly Color Bg = Hex("#f5f6f8");
    public static readonly Color Surface = Hex("#ffffff");
    public static readonly Color Surface2 = Hex("#f0f2f5");
    public static readonly Color Border = Hex("#e2e5ea");
    public static readonly Color BorderStrong = Hex("#cdd2da");
    public static readonly Color Text = Hex("#0d1421");
    public static readonly Color Text2 = Hex("#475163");
    public static readonly Color Text3 = Hex("#8790a0");
    public static readonly Color Primary = Hex("#0e6b4e");
    public static readonly Color PrimaryHover = Hex("#0a5940");
    public static readonly Color Primary50 = Hex("#e8f4ef");
    public static readonly Color Warn = Hex("#a8670a");
    public static readonly Color Danger = Hex("#c22f2f");
    public static readonly Color Danger50 = Hex("#fcebeb");
    public static readonly Color Info = Hex("#2459b3");

    // ponytail: mockup fonts (Onest, Schibsted Grotesk, Geist Mono) aren't bundled; Windows stand-ins
    public static readonly Font Body = new("Segoe UI", 10.5f);
    public static readonly Font Small = new("Segoe UI", 9.5f);
    public static readonly Font Bold = new("Segoe UI Semibold", 10.5f);
    public static readonly Font H1 = new("Segoe UI", 18f, FontStyle.Bold);
    public static readonly Font H2 = new("Segoe UI Semibold", 13f);
    public static readonly Font MonoLarge = new("Consolas", 16f);

    public static Label Text_(string text, Font? font = null, Color? color = null) => new()
    {
        Text = text, AutoSize = true, Font = font ?? Body, ForeColor = color ?? Text, BackColor = Color.Transparent,
    };

    /// <summary>Hidden until <see cref="ShowError"/> is called.</summary>
    public static Label ErrorBox(int width) => new()
    {
        AutoSize = false, Width = width, Height = 36, Visible = false, Padding = new Padding(10, 0, 10, 0),
        TextAlign = ContentAlignment.MiddleLeft, BackColor = Danger50, ForeColor = Danger, Font = Body,
    };

    public static void ShowError(Label box, string message)
    {
        box.Text = "⚠  " + message;
        box.Visible = true;
    }

    public static Button PrimaryButton(string text, int width, int height = 44)
    {
        var b = new Button { Text = text, Width = width, Height = height, Font = Bold, ForeColor = Color.White, BackColor = Primary, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = PrimaryHover;
        return b;
    }

    public static Button SecondaryButton(string text, int width, int height = 44)
    {
        var b = new Button { Text = text, Width = width, Height = height, Font = Body, ForeColor = Text, BackColor = Surface, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Border;
        b.FlatAppearance.MouseOverBackColor = Surface2;
        return b;
    }

    public static TextBox Input(int width, bool password = false) => new()
    {
        Width = width, Font = Body, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = password,
    };

    public static LinkLabel Link(string text, Action onClick)
    {
        var l = new LinkLabel { Text = text, AutoSize = true, Font = Body, LinkColor = Primary, ActiveLinkColor = PrimaryHover, LinkBehavior = LinkBehavior.HoverUnderline };
        l.LinkClicked += (_, _) => onClick();
        return l;
    }

    /// <summary>Single-column auto-sized layout. Children keep their Anchor: None = centered, Left = left-aligned.</summary>
    public static TableLayoutPanel Column(params Control[] items)
    {
        var t = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1, BackColor = Color.Transparent };
        foreach (var item in items)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(item);
        }
        return t;
    }

    /// <summary>Fills its parent and keeps <paramref name="content"/> centered.</summary>
    public static TableLayoutPanel Center(Control content)
    {
        var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 1 };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        t.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        content.Anchor = AnchorStyles.None;
        t.Controls.Add(content, 0, 0);
        return t;
    }

    /// <summary>The square "M" logo + shop name, as in the mockups.</summary>
    public static FlowLayoutPanel Brand(string shopName)
    {
        var logo = new Label
        {
            Text = shopName.Length > 0 ? shopName[..1].ToUpperInvariant() : "M", Size = new Size(30, 30), Font = Bold,
            TextAlign = ContentAlignment.MiddleCenter, ForeColor = Color.White, BackColor = Primary, Margin = new Padding(0, 0, 10, 0),
        };
        var name = Text_(shopName, H2);
        name.Margin = new Padding(0, 3, 10, 0);
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent };
        row.Controls.AddRange([logo, name]);
        return row;
    }

    /// <summary>White top bar: logo, shop name, device code chip, and optional right-hand control.</summary>
    public static Panel Header(string shopName, string deviceCode, Control? right = null)
    {
        var bar = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Surface, Padding = new Padding(20, 15, 20, 0) };
        bar.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Border), 0, bar.Height - 1, bar.Width, bar.Height - 1);
        var brand = Brand(shopName);
        var chip = Text_(deviceCode, Small, Text2);
        chip.BackColor = Surface2;
        chip.Padding = new Padding(4, 2, 4, 2);
        chip.Margin = new Padding(0, 5, 0, 0);
        brand.Controls.Add(chip);
        bar.Controls.Add(brand);
        if (right is not null)
        {
            right.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bar.Resize += (_, _) => right.Location = new Point(bar.ClientSize.Width - right.Width - 20, 15);
            bar.Controls.Add(right);
        }
        return bar;
    }

    public static readonly Font Mono = new("Consolas", 10.5f);

    /// <summary>Page heading + grey subtitle, as at the top of every back-office page.</summary>
    public static TableLayoutPanel PageTitle(string title, Label subtitle)
    {
        subtitle.ForeColor = Text2;
        var t = Text_(title, H1);
        t.Margin = new Padding(0, 0, 0, 4);
        return Column(t, subtitle);
    }

    /// <summary>Read-only, full-row-select table styled like the mockup tables.</summary>
    public static DataGridView Grid()
    {
        var g = new DataGridView
        {
            Dock = DockStyle.Fill, ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false, RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, BackgroundColor = Surface,
            BorderStyle = BorderStyle.FixedSingle, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, GridColor = Border,
            EnableHeadersVisualStyles = false, ColumnHeadersHeight = 40,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            RowTemplate = { Height = 44 },
        };
        g.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Surface2, ForeColor = Text3, Font = Small, SelectionBackColor = Surface2, SelectionForeColor = Text3,
            Padding = new Padding(8, 0, 8, 0),
        };
        g.DefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Surface, ForeColor = Text, Font = Body, SelectionBackColor = Primary50, SelectionForeColor = Text,
            Padding = new Padding(8, 0, 8, 0),
        };
        return g;
    }

    public static DataGridViewTextBoxColumn Col(string header, float weight = 100, bool number = false, bool mono = false)
    {
        var c = new DataGridViewTextBoxColumn { HeaderText = header, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable };
        if (number) c.DefaultCellStyle.Alignment = c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        if (number || mono) c.DefaultCellStyle.Font = Mono;
        return c;
    }

    public static string Money(decimal value) => value.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

    public static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
