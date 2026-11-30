using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A4 · Attach customer: search name/phone/email, or quick-create (name required, phone optional).</summary>
sealed class CustomerDialog : Form
{
    readonly CustomerService _customers;
    readonly TextBox _search = Theme.Input(520);
    readonly DataGridView _grid = Theme.Grid();
    readonly Label _error = Theme.ErrorBox(520);
    readonly Button _attach = Theme.PrimaryButton("Attach", 200, 40);
    List<CustomerRow> _rows = [];

    /// <summary>The customer to attach; null means "no customer".</summary>
    public CustomerRow? Chosen { get; private set; }

    public CustomerDialog(CustomerService customers, Guid? current)
    {
        _customers = customers;
        Text = "Attach customer";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new Size(560, 560);
        BackColor = Theme.Surface;
        Font = Theme.Body;

        _search.PlaceholderText = "Search name, phone or email";
        _search.TextChanged += (_, _) => Reload();
        _search.KeyDown += (_, e) => { if (e.KeyCode == Keys.Down) { e.Handled = true; _grid.Focus(); } };
        _grid.Dock = DockStyle.None;
        _grid.Size = new Size(520, 260);
        _grid.Columns.AddRange([Theme.Col("Name", 160), Theme.Col("Phone", 110, mono: true), Theme.Col("Sales", 50, number: true)]);
        _grid.SelectionChanged += (_, _) => UpdateAttach();
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Attach(); };
        _attach.Click += (_, _) => Attach();

        var newName = Theme.Input(250);
        newName.PlaceholderText = "New customer name";
        var newPhone = Theme.Input(150);
        newPhone.PlaceholderText = "Phone (optional)";
        var create = Theme.SecondaryButton("+ Create", 100, 30);
        create.Click += (_, _) =>
        {
            try
            {
                var c = _customers.Create(newName.Text, newPhone.Text);
                Chosen = new CustomerRow(c.Id, c.Name, c.Phone, c.Email, 0);
                DialogResult = DialogResult.OK;
            }
            catch (ValidationException ex)
            {
                Theme.ShowError(_error, ex.Message);
            }
        };
        var newRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        newRow.Controls.AddRange([newName, newPhone, create]);

        var remove = Theme.SecondaryButton("Remove customer", 150, 40);
        remove.Visible = current is not null;
        remove.Click += (_, _) => { Chosen = null; DialogResult = DialogResult.OK; };
        var cancel = Theme.SecondaryButton("Cancel", 100, 40);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 12, 0, 0) };
        buttons.Controls.AddRange([_attach, cancel, remove]);

        var col = Theme.Column(_search, _grid, _error, Theme.Text_("Or add a new customer", Theme.Bold, Theme.Text2), newRow, buttons);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 8);
        col.Location = new Point(20, 16);
        Controls.Add(col);

        Reload();
        if (current is { } id && _rows.FindIndex(r => r.Id == id) is var i and >= 0) _grid.Rows[i].Selected = true;
        Shown += (_, _) => _search.Focus();
    }

    void Reload()
    {
        _rows = _customers.Search(_search.Text);
        _grid.Rows.Clear();
        foreach (var c in _rows) _grid.Rows.Add(c.Name, c.Phone ?? "", c.Sales);
        UpdateAttach();
    }

    CustomerRow? Selected => _grid.CurrentRow is { Index: var i } && i < _rows.Count && _grid.SelectedRows.Count > 0 ? _rows[i] : null;

    void UpdateAttach()
    {
        _attach.Enabled = Selected is not null;
        _attach.Text = Selected is { } c ? $"Attach {c.Name}" : "Attach";
    }

    void Attach()
    {
        if (Selected is not { } c) return;
        Chosen = c;
        DialogResult = DialogResult.OK;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Enter attaches from the search box or the list; on a button it presses that button
        if (keyData == Keys.Enter && Selected is not null && (ActiveControl == _search || ActiveControl == _grid))
        {
            Attach();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
