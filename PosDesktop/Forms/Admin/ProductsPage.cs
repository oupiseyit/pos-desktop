using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B3 · Products: filterable table on the left, add/edit panel on the right.</summary>
sealed class ProductsPage : UserControl
{
    const int FieldW = 320;
    readonly CatalogService _catalog;
    readonly Label _summary = Theme.Text_("");
    readonly TextBox _search = Theme.Input(260);
    readonly ComboBox _category = new() { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox _status = new() { Width = 110, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly DataGridView _grid = Theme.Grid();
    readonly TableLayoutPanel _split = new() { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };

    // edit panel
    readonly Panel _editor = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(20), Visible = false, AutoScroll = true };
    readonly Label _editTitle = Theme.Text_("", Theme.H2);
    readonly Label _error = Theme.ErrorBox(FieldW);
    readonly TextBox _sku = Theme.Input(FieldW), _barcode = Theme.Input(FieldW), _name = Theme.Input(FieldW);
    readonly ComboBox _editCategory = new() { Width = FieldW, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox _price = Theme.Input(150), _cost = Theme.Input(150), _tax = Theme.Input(150), _reorder = Theme.Input(150);
    readonly CheckBox _active = new() { Text = "Active (sold in the POS)", AutoSize = true };
    readonly Label _stock = Theme.Text_("", Theme.Body, Theme.Warn);
    Guid? _editing;
    List<Product> _rows = [];

    public ProductsPage(CatalogService catalog)
    {
        _catalog = catalog;
        BackColor = Theme.Bg;

        _status.Items.AddRange([new Choice<ActiveFilter>("Active", ActiveFilter.Active), new Choice<ActiveFilter>("Inactive", ActiveFilter.Inactive), new Choice<ActiveFilter>("All", ActiveFilter.All)]);
        _status.SelectedIndex = 0;
        _search.PlaceholderText = "Search name, SKU or barcode";
        LoadCategories();
        _search.TextChanged += (_, _) => Reload();
        _category.SelectedIndexChanged += (_, _) => Reload();
        _status.SelectedIndexChanged += (_, _) => Reload();

        _grid.Columns.AddRange([Theme.Col("SKU", 70, mono: true), Theme.Col("Name", 150), Theme.Col("Category", 90),
            Theme.Col("Price", 60, number: true), Theme.Col("Stock", 55, number: true), Theme.Col("Active", 50)]);
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(_rows[e.RowIndex]); };
        _grid.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && _grid.CurrentRow is { } r) { e.Handled = true; Edit(_rows[r.Index]); } };

        var add = Theme.PrimaryButton("+  Add product", 150, 40);
        add.Click += (_, _) => Edit(null);
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 80, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Theme.PageTitle("Products", _summary), 0, 0);
        add.Anchor = AnchorStyles.Right;
        header.Controls.Add(add, 1, 0);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, WrapContents = false };
        toolbar.Controls.AddRange([_search, _category, _status]);
        var hint = Theme.Text_("Double-click a row to edit", Theme.Small, Theme.Text3);
        hint.Margin = new Padding(8, 6, 0, 0);
        toolbar.Controls.Add(hint);

        var left = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        left.Controls.Add(_grid);
        left.Controls.Add(toolbar);

        BuildEditor();
        _split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        _split.Controls.Add(left, 0, 0);
        _split.Controls.Add(_editor, 1, 0);

        Controls.Add(_split);
        Controls.Add(header);
        Reload();
    }

    void LoadCategories()
    {
        var cats = _catalog.Categories();
        _category.Items.Clear();
        _category.Items.Add(new Choice<Guid?>("All categories", null));
        _editCategory.Items.Clear();
        _editCategory.Items.Add(new Choice<Guid?>("(none)", null));
        foreach (var c in cats)
        {
            _category.Items.Add(new Choice<Guid?>(c.Name, c.Id));
            _editCategory.Items.Add(new Choice<Guid?>(c.Name, c.Id));
        }
        _category.SelectedIndex = 0;
    }

    void Reload()
    {
        var categoryId = (_category.SelectedItem as Choice<Guid?>)?.Value;
        var status = (_status.SelectedItem as Choice<ActiveFilter>)?.Value ?? ActiveFilter.Active;
        _rows = _catalog.Products(_search.Text, categoryId, status);
        _grid.Rows.Clear();
        foreach (var p in _rows)
        {
            var i = _grid.Rows.Add(p.Sku, p.Name, p.Category?.Name ?? "—", Theme.Money(p.Price), p.StockQty, p.Active ? "Yes" : "No");
            var stockCell = _grid.Rows[i].Cells[4];
            if (p.StockQty < 0) stockCell.Style.ForeColor = Theme.Danger;
            else if (p.StockQty <= p.ReorderLevel) stockCell.Style.ForeColor = Theme.Warn;
        }
        var all = _catalog.Products(active: ActiveFilter.Active);
        _summary.Text = $"{all.Count} active products · {all.Count(p => p.StockQty <= p.ReorderLevel)} at or below reorder level";
    }

    void BuildEditor()
    {
        var close = Theme.SecondaryButton("✕", 36, 32);
        close.Click += (_, _) => CloseEditor();
        var save = Theme.PrimaryButton("Save", 150, 40);
        save.Click += (_, _) => Save();
        var cancel = Theme.SecondaryButton("Cancel", 150, 40);
        cancel.Click += (_, _) => CloseEditor();
        _price.Font = _cost.Font = _tax.Font = _reorder.Font = _sku.Font = Theme.Mono;

        static Label L(string t) => Theme.Text_(t, Theme.Bold, Theme.Text2);
        static FlowLayoutPanel Pair(Control a, Control b)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            a.Margin = new Padding(0, 0, 20, 0);
            row.Controls.AddRange([a, b]);
            return row;
        }
        static TableLayoutPanel Field(string label, Control input) => Theme.Column(L(label), input);

        var buttons = Pair(save, cancel);
        var col = Theme.Column(
            Pair(_editTitle, close), _error,
            Field("SKU *", _sku), Field("Barcode", _barcode), Field("Name *", _name), Field("Category", _editCategory),
            Pair(Field("Price *", _price), Field("Cost", _cost)),
            Pair(Field("Tax rate %", _tax), Field("Reorder level", _reorder)),
            _active, _stock, buttons);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 12);
        _editor.Controls.Add(col);
    }

    void Edit(Product? p)
    {
        _editing = p?.Id;
        _editTitle.Text = p is null ? "New product" : p.Name;
        _error.Visible = false;
        _sku.Text = p?.Sku ?? "";
        _barcode.Text = p?.Barcode ?? "";
        _name.Text = p?.Name ?? "";
        _editCategory.SelectedIndex = Math.Max(0, _editCategory.Items.Cast<Choice<Guid?>>().ToList().FindIndex(c => c.Value == p?.CategoryId));
        _price.Text = p is null ? "" : Theme.Money(p.Price);
        _cost.Text = Theme.Money(p?.Cost ?? 0);
        _tax.Text = Theme.Money(p?.TaxRate ?? 0);
        _reorder.Text = (p?.ReorderLevel ?? 0).ToString();
        _active.Checked = p?.Active ?? true;
        _stock.Text = p is null ? "New products start at 0 stock. Receive stock in Inventory." : $"Stock on hand: {p.StockQty}  (change it in Inventory)";
        _split.ColumnStyles[1].Width = 380;
        _editor.Visible = true;
        _sku.Focus();
    }

    void CloseEditor()
    {
        _editor.Visible = false;
        _split.ColumnStyles[1].Width = 0;
        _editing = null;
    }

    void Save()
    {
        try
        {
            var input = new ProductInput(
                _sku.Text, _barcode.Text, _name.Text, (_editCategory.SelectedItem as Choice<Guid?>)?.Value,
                Input.ParseMoney("Price", _price.Text), Input.ParseMoney("Cost", _cost.Text),
                Input.ParseMoney("Tax rate", _tax.Text), Input.ParseQty("Reorder level", _reorder.Text), _active.Checked);
            _catalog.SaveProduct(_editing, input);
            CloseEditor();
            Reload();
        }
        catch (ValidationException ex)
        {
            Theme.ShowError(_error, ex.Message);
        }
    }
}
