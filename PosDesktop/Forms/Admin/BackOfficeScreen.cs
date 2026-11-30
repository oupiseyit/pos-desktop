using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>Back-office shell (B2–B10): sidebar nav, top bar with breadcrumb, page area.</summary>
sealed class BackOfficeScreen : UserControl
{
    sealed record Page(string Section, string Label, Role MinRole, Func<Control> Create);

    readonly Panel _content = new() { Dock = DockStyle.Fill, Padding = new Padding(28, 24, 28, 24), BackColor = Theme.Bg };
    readonly Label _crumb = Theme.Text_("", Theme.Body, Theme.Text2);
    readonly Dictionary<Page, Button> _nav = [];

    public BackOfficeScreen(MainForm main)
    {
        BackColor = Theme.Bg;
        var user = main.CurrentUser!;
        CatalogService Catalog() => new(main.Db, user);
        StockService Stock() => new(main.Db, user);
        var low = Stock().LowStock().Count;

        // The dashboard's links open a given report: remember which, then show the Reports page
        string? reportStart = null;
        Page[] pages = [];
        void OpenReport(string name)
        {
            reportStart = name;
            Show(pages.Single(p => p.Label == "Reports"));
        }

        pages =
        [
            new("", "Dashboard", Role.Manager, () => new DashboardPage(new ReportService(main.Db), new SaleService(main.Db), user, OpenReport)),
            new("CATALOG", "Products", Role.Manager, () => new ProductsPage(Catalog())),
            new("CATALOG", "Categories", Role.Manager, () => new CategoriesPage(Catalog())),
            new("CATALOG", low > 0 ? $"Inventory  · {low} low" : "Inventory", Role.Manager, () => new InventoryPage(Catalog(), Stock())),
            new("SALES", "Sales", Role.Manager, () => new SalesPage(new SaleService(main.Db), user, () => main.Settings)),
            new("SALES", "Customers", Role.Manager, () => new CustomersPage(new CustomerService(main.Db), new SaleService(main.Db), user)),
            new("SALES", "Reports", Role.Manager, () =>
            {
                var page = new ReportsPage(new ReportService(main.Db), Catalog(), reportStart);
                reportStart = null;
                return page;
            }),
            new("ADMIN", "Staff", Role.Admin, () => new StaffPage(new StaffService(main.Db, user), user)),
            new("ADMIN", "Settings", Role.Admin, () => new SettingsPage(Catalog(), main)),
        ];

        // ---- sidebar ----
        var sidebar = new FlowLayoutPanel
        {
            Dock = DockStyle.Left, Width = 240, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            BackColor = Theme.Surface, Padding = new Padding(12, 20, 12, 12),
        };
        sidebar.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        var brand = Theme.Brand(main.Settings.ShopName);
        brand.Margin = new Padding(8, 0, 0, 20);
        sidebar.Controls.Add(brand);
        var section = "";
        foreach (var page in pages.Where(p => user.Role >= p.MinRole))
        {
            if (page.Section != section)
            {
                section = page.Section;
                var head = Theme.Text_(section, Theme.Small, Theme.Text3);
                head.Margin = new Padding(10, 14, 0, 4);
                sidebar.Controls.Add(head);
            }
            var b = NavButton(page.Label);
            b.Click += (_, _) => Show(page);
            _nav[page] = b;
            sidebar.Controls.Add(b);
        }
        var logout = NavButton("Log out");
        logout.Margin = new Padding(0, 30, 0, 0);
        logout.Click += (_, _) => main.SignOut();
        sidebar.Controls.Add(logout);

        // ---- top bar ----
        var top = new Panel { Dock = DockStyle.Top, Height = 60, BackColor = Theme.Surface, Padding = new Padding(28, 20, 28, 0) };
        top.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), 0, top.Height - 1, top.Width, top.Height - 1);
        var who = Theme.Text_($"{user.Name} · {user.Role}", Theme.Bold);
        who.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        top.Resize += (_, _) => who.Location = new Point(top.ClientSize.Width - who.Width - 28, 20);
        top.Controls.AddRange([_crumb, who]);

        Controls.Add(_content);
        Controls.Add(top);
        Controls.Add(sidebar);
        Show(pages[0]);
    }

    static Button NavButton(string text)
    {
        var b = new Button
        {
            Text = "   " + text, Width = 216, Height = 38, TextAlign = ContentAlignment.MiddleLeft, Font = Theme.Body,
            FlatStyle = FlatStyle.Flat, BackColor = Theme.Surface, ForeColor = Theme.Text2, Cursor = Cursors.Hand, Margin = new Padding(0, 1, 0, 1),
        };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Theme.Surface2;
        return b;
    }

    void Show(Page page)
    {
        foreach (var (p, b) in _nav)
        {
            var active = p == page;
            b.BackColor = active ? Theme.Primary50 : Theme.Surface;
            b.ForeColor = active ? Theme.Primary : Theme.Text2;
            b.Font = active ? Theme.Bold : Theme.Body;
        }
        _crumb.Text = (page.Section.Length > 0 ? ToTitle(page.Section) + " / " : "") + page.Label;

        var control = page.Create();
        control.Dock = DockStyle.Fill;
        foreach (Control old in _content.Controls.Cast<Control>().ToList()) old.Dispose();
        _content.Controls.Add(control);
    }

    static string ToTitle(string s) => s[..1] + s[1..].ToLowerInvariant();
}
