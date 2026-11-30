using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B7 · Customers: search, stats, edit, delete (only without sales), recent purchase history.</summary>
sealed class CustomersPage : UserControl
{
    const int FieldW = 340;
    readonly CustomerService _customers;
    readonly SaleService _sales;
    readonly User _viewer;
    readonly Label _summary = Theme.Text_("");
    readonly TextBox _search = Theme.Input(420);
    readonly DataGridView _grid = Theme.Grid();
    readonly TableLayoutPanel _split = new() { Dock = DockStyle.Fill, ColumnCount = 2 };

    readonly Panel _editor = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(20), Visible = false, AutoScroll = true };
    readonly Label _editTitle = Theme.Text_("", Theme.H2);
    readonly Label _since = Theme.Text_("", Theme.Small, Theme.Text3);
    readonly Label _stats = Theme.Text_("", new Font("Consolas", 13f, FontStyle.Bold));
    readonly Label _error = Theme.ErrorBox(FieldW);
    readonly TextBox _name = Theme.Input(FieldW), _phone = Theme.Input(FieldW), _email = Theme.Input(FieldW), _notes = Theme.Input(FieldW);
    readonly DataGridView _history = Theme.Grid();
    readonly Button _delete = Theme.SecondaryButton("Delete", 100, 40);
    List<CustomerRow> _rows = [];
    Guid? _editing;

    public CustomersPage(CustomerService customers, SaleService sales, User viewer)
    {
        _customers = customers;
        _sales = sales;
        _viewer = viewer;
        BackColor = Theme.Bg;

        _search.PlaceholderText = "Search name, phone or email";
        _search.TextChanged += (_, _) => Reload();
        _grid.Columns.AddRange([Theme.Col("Name", 140), Theme.Col("Phone", 100, mono: true), Theme.Col("Email", 150),
            Theme.Col("Sales", 50, number: true), Theme.Col("Total spent", 80, number: true)]);
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(_rows[e.RowIndex].Id); };
        _grid.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && _grid.CurrentRow is { } r) { e.Handled = true; Edit(_rows[r.Index].Id); } };

        var add = Theme.PrimaryButton("+  Add customer", 160, 40);
        add.Click += (_, _) => Edit(null);
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 80, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Theme.PageTitle("Customers", _summary), 0, 0);
        add.Anchor = AnchorStyles.Right;
        header.Controls.Add(add, 1, 0);

        var toolbar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        toolbar.Controls.AddRange([_search, Theme.Text_("Double-click a row to open", Theme.Small, Theme.Text3)]);
        var left = new Panel { Dock = DockStyle.Fill };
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

    void Reload()
    {
        _rows = _customers.Search(_search.Text);
        _summary.Text = $"{_customers.Search(null).Count} customers";
        _grid.Rows.Clear();
        foreach (var c in _rows) _grid.Rows.Add(c.Name, c.Phone ?? "—", c.Email ?? "—", c.Sales, Theme.Money(c.TotalSpent));
    }

    void BuildEditor()
    {
        _history.Dock = DockStyle.None;
        _history.Size = new Size(FieldW, 160);
        _history.Columns.AddRange([Theme.Col("Receipt", 110, mono: true), Theme.Col("Date", 70, mono: true), Theme.Col("Total", 60, number: true)]);
        _notes.Multiline = true;
        _notes.Height = 50;
        var save = Theme.PrimaryButton("Save changes", 150, 40);
        save.Click += (_, _) => Save();
        var close = Theme.SecondaryButton("Close", 80, 40);
        close.Click += (_, _) => CloseEditor();
        _delete.ForeColor = Theme.Danger;
        _delete.Click += (_, _) => Delete();
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        buttons.Controls.AddRange([save, close, _delete]);

        static TableLayoutPanel Field(string label, Control input) => Theme.Column(Theme.Text_(label, Theme.Bold, Theme.Text2), input);
        var col = Theme.Column(Theme.Column(_editTitle, _since), _stats, _error,
            Field("Name *", _name), Field("Phone", _phone), Field("Email", _email), Field("Notes", _notes),
            Theme.Text_("Recent sales", Theme.Small, Theme.Text3), _history, buttons);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 10);
        _editor.Controls.Add(col);
    }

    void Edit(Guid? id)
    {
        _editing = id;
        _error.Visible = false;
        var c = id is { } x ? _customers.Get(x) : null;
        var row = id is { } y ? _rows.FirstOrDefault(r => r.Id == y) : null;
        _editTitle.Text = c?.Name ?? "New customer";
        _since.Text = c is null ? "" : $"Customer since {c.CreatedAt.ToLocalTime():dd/MM/yyyy}";
        _stats.Text = row is null ? "" : $"Sales {row.Sales}    Total spent {Theme.Money(row.TotalSpent)}";
        _name.Text = c?.Name ?? "";
        _phone.Text = c?.Phone ?? "";
        _email.Text = c?.Email ?? "";
        _notes.Text = c?.Notes ?? "";
        _history.Rows.Clear();
        if (c is not null)
            foreach (var s in _sales.List(_viewer, new SaleFilter(CustomerId: c.Id), take: 10))
                _history.Rows.Add(s.ReceiptNo, s.CreatedAt.ToLocalTime().ToString("dd/MM"), (s.Status == SaleStatus.Voided ? "void " : "") + Theme.Money(s.Total));
        _history.Visible = c is not null;
        _delete.Visible = c is not null;
        // any sale (voided too) keeps the customer, like the web API
        _delete.Enabled = c is not null && !_sales.List(_viewer, new SaleFilter(CustomerId: c.Id), take: 1).Any();
        _split.ColumnStyles[1].Width = 400;
        _editor.Visible = true;
        _name.Focus();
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
            if (_editing is { } id) _customers.Update(_viewer, id, _name.Text, _phone.Text, _email.Text, _notes.Text);
            else _customers.Create(_name.Text, _phone.Text, _email.Text, _notes.Text);
            CloseEditor();
            Reload();
        }
        catch (ValidationException ex)
        {
            Theme.ShowError(_error, ex.Message);
        }
    }

    void Delete()
    {
        if (_editing is not { } id) return;
        if (MessageBox.Show(this, $"Delete {_name.Text}?", "Delete customer", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        try
        {
            _customers.Delete(_viewer, id);
            CloseEditor();
            Reload();
        }
        catch (ValidationException ex)
        {
            Theme.ShowError(_error, ex.Message);
        }
    }
}
