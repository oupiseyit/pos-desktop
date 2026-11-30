using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B4 · Categories: rename in place (saves on Enter / leaving the cell), delete when unused, add at the bottom.</summary>
sealed class CategoriesPage : UserControl
{
    readonly CatalogService _catalog;
    readonly DataGridView _grid = Theme.Grid();
    readonly Label _error = Theme.ErrorBox(700);
    List<CategoryRow> _rows = [];

    public CategoriesPage(CatalogService catalog)
    {
        _catalog = catalog;
        BackColor = Theme.Bg;

        _grid.ReadOnly = false;
        _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        var name = Theme.Col("Name", 300);
        var count = Theme.Col("Products", 60, number: true);
        count.ReadOnly = true;
        var delete = new DataGridViewButtonColumn { HeaderText = "", Text = "Delete", UseColumnTextForButtonValue = true, FillWeight = 50, FlatStyle = FlatStyle.Flat };
        delete.DefaultCellStyle.ForeColor = Theme.Danger;
        _grid.Columns.AddRange([name, count, delete]);
        _grid.CellEndEdit += (_, e) => Rename(e.RowIndex);
        _grid.CellContentClick += (_, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 2) Delete(e.RowIndex); };

        var newName = Theme.Input(300);
        newName.PlaceholderText = "New category name";
        var add = Theme.PrimaryButton("+  Add", 90, 30);
        void Add()
        {
            Try(() => _catalog.AddCategory(newName.Text));
            if (!_error.Visible) newName.Clear();
        }
        add.Click += (_, _) => Add();
        newName.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Add(); } };
        var addRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 50, Padding = new Padding(0, 10, 0, 0) };
        addRow.Controls.AddRange([newName, add]);

        var sub = Theme.Text_("Click a name to rename it. Saves on Enter or when you leave the cell.");
        var header = Theme.PageTitle("Categories", sub);
        header.Dock = DockStyle.Top;
        var errorRow = new Panel { Dock = DockStyle.Top, Height = 46, Padding = new Padding(0, 4, 0, 6) };
        errorRow.Controls.Add(_error);

        var body = new Panel { Dock = DockStyle.Left, Width = 760 };
        body.Controls.Add(_grid);
        body.Controls.Add(addRow);
        Controls.Add(body);
        Controls.Add(errorRow);
        Controls.Add(header);
        Reload();
    }

    void Reload()
    {
        _rows = _catalog.Categories();
        _grid.Rows.Clear();
        foreach (var c in _rows) _grid.Rows.Add(c.Name, c.ProductCount);
    }

    void Rename(int row)
    {
        if (row < 0 || row >= _rows.Count) return;
        var text = _grid.Rows[row].Cells[0].Value?.ToString() ?? "";
        if (text.Trim() == _rows[row].Name) return;
        // Reload after the grid finishes its edit; reloading inside CellEndEdit would re-enter the grid
        BeginInvoke(() => Try(() => _catalog.RenameCategory(_rows[row].Id, text)));
    }

    void Delete(int row)
    {
        var c = _rows[row];
        if (c.ProductCount > 0)
        {
            Theme.ShowError(_error, $"{c.Name} is used by {c.ProductCount} product(s). Move them to another category first.");
            return;
        }
        if (MessageBox.Show($"Delete category {c.Name}?", "Delete", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            Try(() => _catalog.DeleteCategory(c.Id));
    }

    /// <summary>Runs a change, shows any validation error, and always reloads so the grid matches the database.</summary>
    void Try(Action change)
    {
        _error.Visible = false;
        try { change(); }
        catch (ValidationException ex) { Theme.ShowError(_error, ex.Message); }
        Reload();
    }
}
