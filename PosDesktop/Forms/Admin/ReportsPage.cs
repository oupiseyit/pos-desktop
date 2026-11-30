using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B8 · Reports: Daily, Products, Cashiers, Payments (cash-up), Low stock, Inventory value; date presets; CSV export.</summary>
sealed class ReportsPage : UserControl
{
    sealed record Report(string Name, string Subtitle, bool UsesDates, Func<DateOnly, DateOnly, Guid?, ReportTable> Build);

    readonly ReportService _reports;
    readonly Report[] _all;
    readonly ListBox _list = new() { Dock = DockStyle.Left, Width = 200, Font = Theme.Body, BorderStyle = BorderStyle.None, ItemHeight = 34, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false };
    readonly Label _title = Theme.Text_("", Theme.H1);
    readonly Label _sub = Theme.Text_("", Theme.Body, Theme.Text2);
    readonly DateTimePicker _from = new() { Width = 130, Format = DateTimePickerFormat.Short };
    readonly DateTimePicker _to = new() { Width = 130, Format = DateTimePickerFormat.Short };
    readonly FlowLayoutPanel _dates = new() { AutoSize = true, WrapContents = false };
    readonly ComboBox _category = new() { Width = 170, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DataGridView _grid = Theme.Grid();
    readonly Label _error = Theme.ErrorBox(600);
    readonly Panel _cashCard = new() { Dock = DockStyle.Right, Width = 280, BackColor = Theme.Primary, Padding = new Padding(20), Visible = false };
    readonly Label _cash = Theme.Text_("", new Font("Consolas", 26f, FontStyle.Bold), Color.White);
    ReportTable? _table;
    bool _loading;

    public ReportsPage(ReportService reports, CatalogService catalog, string? start = null)
    {
        _reports = reports;
        BackColor = Theme.Bg;
        _all =
        [
            new("Daily", "Completed sales per day: count, subtotal, discount, tax, total.", true, (f, t, _) => ReportTable.From(reports.Daily(f, t), true)),
            new("Products", "Quantity, revenue and margin per product. Margin uses the current cost.", true, (f, t, c) => ReportTable.From(reports.Products(f, t, c), true)),
            new("Cashiers", "Completed sales and voids per cashier.", true, (f, t, _) => ReportTable.From(reports.Cashiers(f, t), true)),
            new("Payments", "Totals by payment method, with expected cash for cash-up.", true, (f, t, _) => ReportTable.From(reports.Payments(f, t), true)),
            new("Low stock", "Active products at or below their reorder level, negative first.", false, (_, _, _) => ReportTable.From(reports.LowStock(), false)),
            new("Inventory value", "Stock on hand at cost. Negative stock counts as 0.", false, (_, _, _) => ReportTable.From(reports.InventoryValue(), true)),
        ];

        // ---- left list ----
        foreach (var r in _all) _list.Items.Add(r.Name);
        _list.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            var selected = (e.State & DrawItemState.Selected) != 0;
            using var bg = new SolidBrush(selected ? Theme.Primary50 : Theme.Surface);
            e.Graphics.FillRectangle(bg, e.Bounds);
            TextRenderer.DrawText(e.Graphics, _all[e.Index].Name, selected ? Theme.Bold : Theme.Body, new Rectangle(e.Bounds.X + 14, e.Bounds.Y, e.Bounds.Width, e.Bounds.Height),
                selected ? Theme.Primary : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.Left);
        };
        _list.SelectedIndexChanged += (_, _) => Run();

        // ---- date presets ----
        var today = LocalDays.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        void Preset(string text, DateOnly f, DateOnly t)
        {
            var b = Theme.SecondaryButton(text, 92, 32);
            b.Margin = new Padding(0, 0, 4, 0);
            b.Click += (_, _) => SetRange(f, t);
            _dates.Controls.Add(b);
        }
        Preset("Today", today, today);
        Preset("Yesterday", today.AddDays(-1), today.AddDays(-1));
        Preset("This week", monday, today);
        Preset("This month", new DateOnly(today.Year, today.Month, 1), today);
        _from.Margin = new Padding(12, 4, 4, 0);
        _to.Margin = new Padding(4, 4, 0, 0);
        _dates.Controls.AddRange([_from, Theme.Text_("→", Theme.Body, Theme.Text3), _to]);
        _from.ValueChanged += (_, _) => Run();
        _to.ValueChanged += (_, _) => Run();

        _category.Items.Add(new Choice<Guid?>("All categories", null));
        foreach (var c in catalog.Categories()) _category.Items.Add(new Choice<Guid?>(c.Name, c.Id));
        _category.SelectedIndex = 0;
        _category.Margin = new Padding(12, 4, 0, 0);
        _category.SelectedIndexChanged += (_, _) => Run();
        _dates.Controls.Add(_category);

        var export = Theme.SecondaryButton("Export CSV", 130, 40);
        export.Click += (_, _) => Export();

        // ---- layout ----
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 80, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Theme.Column(_title, _sub), 0, 0);
        export.Anchor = AnchorStyles.Right;
        header.Controls.Add(export, 1, 0);

        _cashCard.Controls.Add(Theme.Column(
            Theme.Text_("Expected cash in drawer", Theme.Body, Color.White), _cash,
            WithMax(Theme.Text_("Cash taken minus change given, completed sales only, for the dates shown.", Theme.Small, Color.White), 240)));
        _grid.Dock = DockStyle.Fill;
        var tableArea = new Panel { Dock = DockStyle.Fill };
        tableArea.Controls.Add(_grid);
        tableArea.Controls.Add(new Panel { Dock = DockStyle.Right, Width = 16 });
        tableArea.Controls.Add(_cashCard);
        _cashCard.SendToBack();

        var right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 0, 0, 0) };
        right.Controls.Add(tableArea);
        var errorRow = new Panel { Dock = DockStyle.Top, Height = 0 };
        errorRow.Controls.Add(_error);
        right.Controls.Add(errorRow);
        var datesRow = new Panel { Dock = DockStyle.Top, Height = 48 };
        datesRow.Controls.Add(_dates);
        right.Controls.Add(datesRow);
        _error.VisibleChanged += (_, _) => errorRow.Height = _error.Visible ? 44 : 0;

        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(right);
        body.Controls.Add(_list);
        Controls.Add(body);
        Controls.Add(header);

        _loading = true;
        SetRange(today, today);
        _loading = false;
        _list.SelectedIndex = Math.Max(0, Array.FindIndex(_all, r => r.Name == start));
    }

    static Label WithMax(Label l, int width)
    {
        l.MaximumSize = new Size(width, 0);
        return l;
    }

    void SetRange(DateOnly from, DateOnly to)
    {
        var was = _loading;
        _loading = true;
        _from.Value = from.ToDateTime(TimeOnly.MinValue);
        _to.Value = to.ToDateTime(TimeOnly.MinValue);
        _loading = was;
        Run();
    }

    Report? Current => _list.SelectedIndex >= 0 ? _all[_list.SelectedIndex] : null;

    void Run()
    {
        if (_loading || Current is not { } r) return;
        _title.Text = r.Name;
        _sub.Text = r.Subtitle;
        _dates.Enabled = r.UsesDates;
        _category.Visible = r.Name == "Products";
        _error.Visible = false;
        var from = DateOnly.FromDateTime(_from.Value);
        var to = DateOnly.FromDateTime(_to.Value);
        try
        {
            _table = r.Build(from, to, (_category.SelectedItem as Choice<Guid?>)?.Value);
        }
        catch (ValidationException ex)
        {
            Theme.ShowError(_error, ex.Message);
            _table = null;
        }
        Render();
        _cashCard.Visible = r.Name == "Payments" && _table is not null;
        if (_cashCard.Visible) _cash.Text = Theme.Money(_reports.ExpectedCash(from, to));
    }

    void Render()
    {
        _grid.Columns.Clear();
        if (_table is not { } t) return;
        var numeric = new bool[t.Columns.Length];
        for (var c = 0; c < t.Columns.Length; c++)
        {
            numeric[c] = t.Rows.Any(row => row[c] is decimal or int) || t.Totals?[c] is decimal or int;
            _grid.Columns.Add(Theme.Col(t.Columns[c], c == 1 && !numeric[c] ? 180 : 100, number: numeric[c]));
        }
        foreach (var row in t.Rows) _grid.Rows.Add(row.Select(ReportTable.Format).ToArray<object>());
        if (t.Rows.Count == 0)
        {
            var i = _grid.Rows.Add();
            _grid.Rows[i].Cells[0].Value = "No data for these dates";
            _grid.Rows[i].DefaultCellStyle.ForeColor = Theme.Text3;
        }
        else if (t.Totals is { } totals)
        {
            var i = _grid.Rows.Add(totals.Select(ReportTable.Format).ToArray<object>());
            _grid.Rows[i].DefaultCellStyle.Font = Theme.Bold;
            _grid.Rows[i].DefaultCellStyle.BackColor = Theme.Surface2;
        }
        // Low stock: negative stock in red
        if (Current?.Name == "Low stock")
            foreach (DataGridViewRow row in _grid.Rows)
                if (int.TryParse(row.Cells[2].Value?.ToString(), out var s) && s < 0) row.Cells[2].Style.ForeColor = Theme.Danger;
    }

    void Export()
    {
        if (_table is null || Current is not { } r) return;
        var range = r.UsesDates ? $"-{DateOnly.FromDateTime(_from.Value):yyyy-MM-dd}-{DateOnly.FromDateTime(_to.Value):yyyy-MM-dd}" : "";
        using var dlg = new SaveFileDialog { Filter = "CSV files|*.csv", FileName = $"{r.Name.ToLowerInvariant().Replace(' ', '-')}{range}.csv" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            // UTF-8 with BOM so Excel shows names with accents correctly
            File.WriteAllText(dlg.FileName, _table.ToCsv(), new System.Text.UTF8Encoding(true));
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, ex.Message, "Export CSV", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
