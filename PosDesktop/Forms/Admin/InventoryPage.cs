using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B5 · Inventory: Receive (INV-1), Count (INV-2), Movements (INV-3), Low stock (INV-4).</summary>
sealed class InventoryPage : UserControl
{
    readonly CatalogService _catalog;
    readonly StockService _stock;

    public InventoryPage(CatalogService catalog, StockService stock)
    {
        _catalog = catalog;
        _stock = stock;
        BackColor = Theme.Bg;

        var tabs = new TabControl { Dock = DockStyle.Fill, Font = Theme.Body, Padding = new Point(16, 6) };
        var movements = MovementsTab();
        var low = LowStockTab();
        tabs.TabPages.AddRange([Tab("Receive", ReceiveTab()), Tab("Count", CountTab()), Tab("Movements", movements.Page), Tab("Low stock", low.Page)]);
        // History and low stock change after a receive/count: reload when shown
        tabs.SelectedIndexChanged += (_, _) =>
        {
            if (tabs.SelectedIndex == 2) movements.Reload();
            if (tabs.SelectedIndex == 3) low.Reload();
        };

        var header = Theme.PageTitle("Inventory", Theme.Text_("Receive deliveries, count shelves and review every stock movement."));
        header.Dock = DockStyle.Top;
        Controls.Add(tabs);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
        Controls.Add(header);
    }

    static TabPage Tab(string title, Control content)
    {
        var page = new TabPage(title) { BackColor = Theme.Bg, Padding = new Padding(16) };
        content.Dock = DockStyle.Fill;
        page.Controls.Add(content);
        return page;
    }

    static Label Banner() => new()
    {
        AutoSize = false, Width = 760, Height = 40, Visible = false, Padding = new Padding(10, 0, 10, 0),
        TextAlign = ContentAlignment.MiddleLeft, BackColor = Theme.Primary50, ForeColor = Theme.Primary, Font = Theme.Body,
    };

    static void ShowBanner(Label banner, string text)
    {
        banner.Text = text;
        banner.Visible = true;
    }

    static string Describe(StockChange c) => $"{c.Sku} {c.Before} → {c.After}";

    // ---------- Receive ----------

    Control ReceiveTab()
    {
        var lines = new List<Product>();
        var note = Theme.Input(760);
        note.PlaceholderText = "e.g. Delivery from Lucky Wholesale, invoice 8812";
        var picker = new ProductPicker(_catalog, 420);
        var grid = Theme.Grid();
        grid.Dock = DockStyle.None;
        grid.Size = new Size(760, 260);
        grid.ReadOnly = false;
        grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        var product = Theme.Col("Product", 300);
        product.ReadOnly = true;
        var remove = new DataGridViewButtonColumn { HeaderText = "", Text = "✕", UseColumnTextForButtonValue = true, FillWeight = 30, FlatStyle = FlatStyle.Flat };
        grid.Columns.AddRange([product, Theme.Col("Qty", 70, number: true), Theme.Col("New cost (optional)", 110, number: true), remove]);
        grid.CellContentClick += (_, e) =>
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 3) return;
            lines.RemoveAt(e.RowIndex);
            grid.Rows.RemoveAt(e.RowIndex);
        };
        picker.Picked += p =>
        {
            var i = lines.FindIndex(x => x.Id == p.Id);
            if (i >= 0)
            {
                // scanning the same product again adds one more
                var cell = grid.Rows[i].Cells[1];
                cell.Value = int.TryParse(cell.Value?.ToString(), out var q) ? q + 1 : 1;
                return;
            }
            lines.Add(p);
            grid.Rows.Add($"{p.Name} · {p.Sku}", 1, "");
        };

        var error = Theme.ErrorBox(760);
        var banner = Banner();
        var save = Theme.PrimaryButton("Save receipt", 160, 40);
        save.Click += (_, _) =>
        {
            error.Visible = false;
            banner.Visible = false;
            if (grid.IsCurrentCellInEditMode) grid.EndEdit();
            try
            {
                var input = lines.Select((p, i) =>
                {
                    var qty = Input.ParseQty($"{p.Sku} qty", grid.Rows[i].Cells[1].Value?.ToString() ?? "");
                    var costText = grid.Rows[i].Cells[2].Value?.ToString()?.Trim() ?? "";
                    return new ReceiveLine(p.Id, qty, costText.Length == 0 ? null : Input.ParseMoney($"{p.Sku} cost", costText));
                }).ToList();
                var changes = _stock.Receive(note.Text, input);
                ShowBanner(banner, "Saved. New stock: " + string.Join(" · ", changes.Select(Describe)));
                lines.Clear();
                grid.Rows.Clear();
                note.Clear();
            }
            catch (ValidationException ex)
            {
                Theme.ShowError(error, ex.Message);
            }
        };

        var col = Theme.Column(Theme.Text_("Note", Theme.Bold, Theme.Text2), note, picker, grid, error, save, banner);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 10);
        return new Panel { AutoScroll = true, Controls = { col } };
    }

    // ---------- Count ----------

    Control CountTab()
    {
        Product? selected = null;
        var picker = new ProductPicker(_catalog, 420);
        var info = Theme.Text_("Pick a product to count.", Theme.Body, Theme.Text2);
        var counted = Theme.Input(140);
        counted.Font = Theme.Mono;
        var note = Theme.Input(560);
        note.PlaceholderText = "Required, e.g. Monthly shelf count";
        var error = Theme.ErrorBox(560);
        var banner = Banner();
        var save = Theme.PrimaryButton("Save count", 160, 40);
        save.Enabled = false;

        picker.Picked += p =>
        {
            selected = p;
            info.Text = $"{p.Name} · {p.Sku} · system stock: {p.StockQty}";
            info.ForeColor = Theme.Text;
            counted.Text = "";
            save.Enabled = true;
            counted.Focus();
        };
        save.Click += (_, _) =>
        {
            if (selected is null) return;
            error.Visible = false;
            banner.Visible = false;
            try
            {
                var change = _stock.Count(selected.Id, Input.ParseQty("Counted qty", counted.Text), note.Text);
                ShowBanner(banner, change is null
                    ? $"No change: {selected.Sku} already shows {selected.StockQty}."
                    : $"Saved. {Describe(change)} ({change.After - change.Before:+0;-0})");
                selected = null;
                save.Enabled = false;
                info.Text = "Pick the next product to count.";
                info.ForeColor = Theme.Text2;
                counted.Clear();
                note.Clear();
                picker.FocusBox();
            }
            catch (ValidationException ex)
            {
                Theme.ShowError(error, ex.Message);
            }
        };

        var col = Theme.Column(picker, info,
            Theme.Text_("Counted qty", Theme.Bold, Theme.Text2), counted,
            Theme.Text_("Note", Theme.Bold, Theme.Text2), note, error, save, banner);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 10);
        return new Panel { AutoScroll = true, Controls = { col } };
    }

    // ---------- Movements ----------

    (Control Page, Action Reload) MovementsTab()
    {
        var product = Theme.Input(220);
        product.PlaceholderText = "Product name or SKU";
        var reason = new ComboBox { Width = 130, DropDownStyle = ComboBoxStyle.DropDownList };
        reason.Items.Add(new Choice<StockReason?>("All reasons", null));
        foreach (var r in Enum.GetValues<StockReason>()) reason.Items.Add(new Choice<StockReason?>(r.ToString(), r));
        reason.SelectedIndex = 0;
        var from = new DateTimePicker { Width = 150, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };
        var to = new DateTimePicker { Width = 150, Format = DateTimePickerFormat.Short, ShowCheckBox = true, Checked = false };
        var grid = Theme.Grid();
        grid.Columns.AddRange([Theme.Col("When", 110), Theme.Col("Product", 170), Theme.Col("Reason", 70), Theme.Col("Change", 60, number: true),
            Theme.Col("By", 90), Theme.Col("Receipt", 90, mono: true), Theme.Col("Note", 160)]);

        void Reload()
        {
            var rows = _stock.Movements(product.Text, (reason.SelectedItem as Choice<StockReason?>)?.Value,
                from.Checked ? DateOnly.FromDateTime(from.Value) : null, to.Checked ? DateOnly.FromDateTime(to.Value) : null);
            grid.Rows.Clear();
            foreach (var m in rows)
            {
                var i = grid.Rows.Add(m.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"), m.Product, m.Reason, m.QtyChange.ToString("+0;-0;0"),
                    m.User, m.ReceiptNo ?? "", m.Note ?? "");
                grid.Rows[i].Cells[3].Style.ForeColor = m.QtyChange < 0 ? Theme.Danger : Theme.Primary;
            }
        }
        product.TextChanged += (_, _) => Reload();
        reason.SelectedIndexChanged += (_, _) => Reload();
        from.ValueChanged += (_, _) => Reload();
        to.ValueChanged += (_, _) => Reload();

        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, WrapContents = false };
        filters.Controls.AddRange([product, reason, Theme.Text_("From"), from, Theme.Text_("To"), to]);
        foreach (Control c in filters.Controls) c.Margin = new Padding(0, 4, 10, 0);
        var page = new Panel();
        page.Controls.Add(grid);
        page.Controls.Add(filters);
        Reload();
        return (page, Reload);
    }

    // ---------- Low stock ----------

    (Control Page, Action Reload) LowStockTab()
    {
        var grid = Theme.Grid();
        grid.Columns.AddRange([Theme.Col("SKU", 80, mono: true), Theme.Col("Name", 200), Theme.Col("Stock", 60, number: true), Theme.Col("Reorder level", 80, number: true)]);
        var note = Theme.Text_("Active products at or below their reorder level. Negative stock first.", Theme.Body, Theme.Text2);
        note.Dock = DockStyle.Top;

        void Reload()
        {
            grid.Rows.Clear();
            foreach (var p in _stock.LowStock())
            {
                var i = grid.Rows.Add(p.Sku, p.Name, p.StockQty, p.ReorderLevel);
                grid.Rows[i].Cells[2].Style.ForeColor = p.StockQty < 0 ? Theme.Danger : Theme.Warn;
            }
        }
        var page = new Panel();
        page.Controls.Add(grid);
        page.Controls.Add(note);
        Reload();
        return (page, Reload);
    }
}
