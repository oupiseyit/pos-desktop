using System.ComponentModel.DataAnnotations;
using System.Drawing.Drawing2D;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A3 · Sell: search/scan + category chips + product tiles on the left, the current sale on the right.</summary>
sealed class SellScreen : UserControl
{
    readonly MainForm _main;
    readonly User _cashier;
    readonly CatalogService _catalog;
    readonly SaleService _sales;
    readonly Cart _cart = new();

    readonly TextBox _search = new() { Font = new Font("Segoe UI", 13f), BorderStyle = BorderStyle.FixedSingle, PlaceholderText = "Search products or scan a barcode", Dock = DockStyle.Fill };
    readonly Label _status = Theme.Text_("", Theme.Body, Theme.Danger);
    readonly FlowLayoutPanel _chips = new() { Dock = DockStyle.Top, Height = 48, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 6, 0, 0) };
    readonly FlowLayoutPanel _tiles = new() { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(0, 8, 0, 0) };
    readonly FlowLayoutPanel _lines = new() { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, BackColor = Theme.Surface };
    readonly Label _receiptNo = Theme.Text_("", Theme.Mono, Theme.Text2);
    readonly Label _customer = Theme.Text_("", Theme.Small, Theme.Primary);
    readonly Label _subtotal = Num(), _discount = Num(), _tax = Num(), _total = Theme.Text_("", new Font("Consolas", 22f, FontStyle.Bold));
    readonly Button _pay = Theme.PrimaryButton("Pay", 230, 60);
    Guid? _categoryId;
    Guid? _selectedLine;

    static Label Num() => Theme.Text_("", Theme.Mono, Theme.Text2);

    public SellScreen(MainForm main)
    {
        _main = main;
        _cashier = main.CurrentUser!;
        _catalog = new CatalogService(main.Db, _cashier);
        _sales = new SaleService(main.Db);
        BackColor = Theme.Bg;
        var settings = main.Settings;

        // ---- header: cashier, clock, menu ----
        var clock = Theme.Text_(DateTime.Now.ToString("HH:mm"), Theme.Mono, Theme.Text2);
        var timer = new System.Windows.Forms.Timer { Interval = 10_000, Enabled = true };
        timer.Tick += (_, _) => clock.Text = DateTime.Now.ToString("HH:mm");
        Disposed += (_, _) => timer.Dispose();
        var menu = Theme.SecondaryButton("Menu ▾", 100, 32);
        var strip = new ContextMenuStrip();
        strip.Items.Add("Recent sales (step 8)").Enabled = false;
        strip.Items.Add("Back office", null, (_, _) => LeaveSale(main.ShowBackOfficeLogin));
        strip.Items.Add("Sign out", null, (_, _) => LeaveSale(main.SignOut));
        menu.Click += (_, _) => strip.Show(menu, new Point(0, menu.Height));
        var who = Theme.Text_(_cashier.Name, Theme.Bold);
        foreach (var c in new Control[] { who, clock }) c.Margin = new Padding(0, 6, 16, 0);
        var right = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Surface };
        right.Controls.AddRange([who, clock, menu]);

        // ---- left: search, chips, tiles ----
        var searchRow = new TableLayoutPanel { Dock = DockStyle.Top, Height = 44, ColumnCount = 2 };
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.Controls.Add(_search, 0, 0);
        _status.Anchor = AnchorStyles.Left;
        searchRow.Controls.Add(_status, 1, 0);
        _search.TextChanged += (_, _) => { _status.Text = ""; LoadTiles(); };
        _search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Scan(); } };
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 16, 20, 0) };
        left.Controls.Add(_tiles);
        left.Controls.Add(_chips);
        left.Controls.Add(searchRow);

        // ---- right: current sale ----
        var saleHead = new TableLayoutPanel { Dock = DockStyle.Top, Height = 64, ColumnCount = 2, Padding = new Padding(18, 14, 18, 0), BackColor = Theme.Surface };
        saleHead.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        saleHead.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        saleHead.Controls.Add(Theme.Column(Theme.Text_("Current sale", Theme.H2), _customer), 0, 0);
        saleHead.Controls.Add(_receiptNo, 1, 0);

        var discount = Theme.SecondaryButton("%  Discount", 172, 42);
        discount.Click += (_, _) => AskDiscount();
        var customerBtn = Theme.SecondaryButton("Customer  F4", 172, 42);
        customerBtn.Click += (_, _) => ChooseCustomer();
        var actions = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, Padding = new Padding(16, 8, 16, 0), BackColor = Theme.Surface };
        actions.Controls.AddRange([discount, customerBtn]);

        var totals = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 150, ColumnCount = 2, Padding = new Padding(18, 10, 18, 0), BackColor = Theme.Bg };
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        totals.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        void TotalRow(string label, Label value, Font? font = null)
        {
            totals.Controls.Add(Theme.Text_(label, font ?? Theme.Body, font is null ? Theme.Text2 : Theme.Text));
            value.Anchor = AnchorStyles.Right;
            totals.Controls.Add(value);
        }
        TotalRow("Subtotal", _subtotal);
        TotalRow("Discount", _discount);
        TotalRow("Tax", _tax);
        TotalRow("Total", _total, Theme.H2);

        var clear = Theme.SecondaryButton("Clear", 110, 60);
        clear.Font = Theme.H2;
        clear.Click += (_, _) => { if (!_cart.IsEmpty && Confirm("Clear the current sale?")) { _cart.Clear(); RenderCart(); } };
        _pay.Font = Theme.H2;
        _pay.Click += (_, _) => Pay();
        var payRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 80, Padding = new Padding(16, 8, 16, 0), BackColor = Theme.Bg };
        payRow.Controls.AddRange([clear, _pay]);

        var saleBody = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
        saleBody.Controls.Add(_lines);
        var sale = new Panel { Dock = DockStyle.Right, Width = 400, BackColor = Theme.Surface };
        sale.Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), 0, 0, 0, sale.Height);
        sale.Controls.Add(saleBody);
        sale.Controls.Add(actions);
        sale.Controls.Add(totals);
        sale.Controls.Add(payRow);
        sale.Controls.Add(saleHead);

        Controls.Add(left);
        Controls.Add(sale);
        Controls.Add(Theme.Header(settings.ShopName, settings.DeviceCode, right));

        LoadChips();
        LoadTiles();
        RenderCart();
        Load += (_, _) => _search.Focus();
    }

    // ---------- catalog ----------

    void LoadChips()
    {
        _chips.Controls.Clear();
        var cats = _catalog.Categories();
        Chip("All", null);
        foreach (var c in cats.Where(c => c.ProductCount > 0)) Chip(c.Name, c.Id);

        void Chip(string text, Guid? id)
        {
            var active = id == _categoryId;
            var b = new Button
            {
                Text = text, AutoSize = true, Height = 36, Font = Theme.Body, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                BackColor = active ? Theme.Text : Theme.Surface, ForeColor = active ? Color.White : Theme.Text, Margin = new Padding(0, 0, 8, 0), Padding = new Padding(8, 0, 8, 0),
            };
            b.FlatAppearance.BorderColor = Theme.Border;
            b.Click += (_, _) => { _categoryId = id; LoadChips(); LoadTiles(); _search.Focus(); };
            _chips.Controls.Add(b);
        }
    }

    void LoadTiles()
    {
        _tiles.SuspendLayout();
        foreach (Control c in _tiles.Controls.Cast<Control>().ToList()) c.Dispose();
        foreach (var p in _catalog.Products(_search.Text, _categoryId).Take(200))
        {
            var tile = new ProductTile(p);
            tile.Click += (_, _) => AddToCart(p);
            _tiles.Controls.Add(tile);
        }
        _tiles.ResumeLayout();
    }

    /// <summary>Enter in the search box: a scanner sends the barcode + Enter. Exact barcode/SKU wins, else a single match.</summary>
    void Scan()
    {
        var text = _search.Text.Trim();
        if (text.Length == 0) return;
        var matches = _catalog.Products(text);
        var hit = matches.FirstOrDefault(p => p.Barcode == text || string.Equals(p.Sku, text, StringComparison.OrdinalIgnoreCase))
                  ?? (matches.Count == 1 ? matches[0] : null);
        if (hit is null)
        {
            _status.Text = matches.Count == 0 ? $"  Not found: {text}" : "  Pick one below";
            _search.SelectAll();
            return;
        }
        AddToCart(hit);
        _search.Clear();
    }

    void AddToCart(Product p)
    {
        _selectedLine = _cart.Add(p).ProductId;
        RenderCart();
        _search.Focus();
    }

    // ---------- cart ----------

    void RenderCart()
    {
        _lines.SuspendLayout();
        foreach (Control c in _lines.Controls.Cast<Control>().ToList()) c.Dispose();
        if (_selectedLine is { } sel && _cart.Lines.All(l => l.ProductId != sel)) _selectedLine = _cart.Lines.LastOrDefault()?.ProductId;
        foreach (var line in _cart.Lines)
        {
            var row = new LineRow(line, line.ProductId == _selectedLine, _lines.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
            row.Selected += () => { _selectedLine = line.ProductId; RenderCart(); };
            row.QtyChanged += qty => { _cart.SetQty(line.ProductId, qty); RenderCart(); };
            _lines.Controls.Add(row);
        }
        if (_cart.IsEmpty)
        {
            var empty = Theme.Text_("Scan or tap a product to start a sale.", Theme.Body, Theme.Text3);
            empty.Margin = new Padding(18);
            _lines.Controls.Add(empty);
        }
        _lines.ResumeLayout();

        var t = _cart.Totals;
        _subtotal.Text = Theme.Money(t.Subtotal);
        _discount.Text = t.Discount > 0 ? "-" + Theme.Money(t.Discount) : "0.00";
        _tax.Text = Theme.Money(t.Tax);
        _total.Text = Theme.Money(t.Total);
        _pay.Text = $"Pay {Theme.Money(t.Total)}   F9";
        _pay.Enabled = !_cart.IsEmpty;
        _receiptNo.Text = _sales.NextReceiptNo();
        _customer.Text = _cart.CustomerName is { } name ? "Customer: " + name : "";
    }

    void AskDiscount()
    {
        var line = _cart.Lines.FirstOrDefault(l => l.ProductId == _selectedLine);
        if (line is null) return;
        var input = Prompt.Ask(this, "Discount", $"Discount for {line.Name} (line {Theme.Money(line.Gross)}): amount like 1.00, or percent like 10%",
            line.Discount > 0 ? Theme.Money(line.Discount) : "");
        if (input is null) return;
        if (_cart.SetDiscount(line.ProductId, input) is { } error) MessageBox.Show(this, error, "Discount", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        RenderCart();
    }

    void ChooseCustomer()
    {
        using var dlg = new CustomerDialog(new CustomerService(_main.Db), _cart.CustomerId);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        _cart.CustomerId = dlg.Chosen?.Id;
        _cart.CustomerName = dlg.Chosen?.Name;
        RenderCart();
    }

    void Pay()
    {
        if (_cart.IsEmpty) return;
        using var dlg = new PayDialog(_cart.Totals.Total);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var sale = _sales.Complete(_cashier, _cart.Lines, _cart.CustomerId, dlg.Payments);
            _main.ShowScreen(new ReceiptScreen(_main, _sales.Get(sale.Id)));
        }
        catch (ValidationException ex)
        {
            MessageBox.Show(this, ex.Message, "Can't complete the sale", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    void LeaveSale(Action go)
    {
        if (_cart.IsEmpty || Confirm("Leave and discard the current sale?")) go();
    }

    bool Confirm(string text) => MessageBox.Show(this, text, "POS", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.F4: ChooseCustomer(); return true;
            case Keys.F9: Pay(); return true;
            case Keys.Escape: _search.Clear(); _search.Focus(); return true;
            default: return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    /// <summary>Product card: name, price, stock badge ("12 left" / "4 left" warn / "Out").</summary>
    sealed class ProductTile : Control
    {
        readonly Product _p;

        public ProductTile(Product p)
        {
            _p = p;
            Size = new Size(158, 104);
            Margin = new Padding(0, 0, 12, 12);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            using (var path = Theme.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 10))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var pen = new Pen(Theme.Border))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            var (badge, color) = _p.StockQty <= 0 ? ("Out", Theme.Danger) : _p.StockQty <= _p.ReorderLevel ? ($"{_p.StockQty} left", Theme.Warn) : ($"{_p.StockQty} left", Theme.Text3);
            TextRenderer.DrawText(g, badge, Theme.Small, new Rectangle(8, 8, Width - 16, 20), color, TextFormatFlags.Right);
            TextRenderer.DrawText(g, _p.Name, Theme.Bold, new Rectangle(12, 34, Width - 24, 40), Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(g, Theme.Money(_p.Price), Theme.Mono, new Rectangle(12, 76, Width - 24, 20), Theme.Primary, TextFormatFlags.Left);
        }
    }

    /// <summary>One cart line: name, price each (+ discount), − qty +, line total. Click selects it (for Discount).</summary>
    sealed class LineRow : TableLayoutPanel
    {
        public event Action? Selected;
        public event Action<int>? QtyChanged;

        public LineRow(CartLine line, bool selected, int width)
        {
            Width = Math.Max(300, width);
            Height = 64;
            Margin = Padding.Empty;
            Padding = new Padding(14, 8, 14, 8);
            ColumnCount = 3;
            BackColor = selected ? Theme.Primary50 : Theme.Surface;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 80));

            var name = Theme.Text_(line.Name, Theme.Bold);
            name.AutoEllipsis = true;
            name.AutoSize = false;
            name.Width = 150;
            var each = Theme.Text_($"{Theme.Money(line.UnitPrice)} each", Theme.Small, Theme.Text3);
            var info = Theme.Column(name, each);

            var minus = Theme.SecondaryButton("−", 30, 30);
            var plus = Theme.SecondaryButton("+", 30, 30);
            var qty = Theme.Text_(line.Qty.ToString(), Theme.Bold);
            qty.AutoSize = false;
            qty.Size = new Size(34, 30);
            qty.TextAlign = ContentAlignment.MiddleCenter;
            minus.Click += (_, _) => QtyChanged?.Invoke(line.Qty - 1);
            plus.Click += (_, _) => QtyChanged?.Invoke(line.Qty + 1);
            var stepper = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Anchor = AnchorStyles.None };
            stepper.Controls.AddRange([minus, qty, plus]);

            var total = Theme.Text_(Theme.Money(line.Gross - line.Discount), Theme.Mono);
            var disc = Theme.Text_(line.Discount > 0 ? "-" + Theme.Money(line.Discount) : "", Theme.Small, Theme.Primary);
            var amounts = Theme.Column(total, disc);
            amounts.Anchor = AnchorStyles.Right;
            foreach (Control c in amounts.Controls) c.Anchor = AnchorStyles.Right;

            Controls.Add(info, 0, 0);
            Controls.Add(stepper, 1, 0);
            Controls.Add(amounts, 2, 0);
            foreach (var c in new Control[] { this, info, name, each, amounts, total, disc }) c.Click += (_, _) => Selected?.Invoke();
            Paint += (_, e) => e.Graphics.DrawLine(new Pen(Theme.Border), 0, Height - 1, Width, Height - 1);
        }
    }
}
