using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B9 · Staff (admin): add, change role, deactivate, reset password/PIN, unlock.</summary>
sealed class StaffPage : UserControl
{
    const int FieldW = 340;
    readonly StaffService _staff;
    readonly User _me;
    readonly Label _summary = Theme.Text_("");
    readonly DataGridView _grid = Theme.Grid();
    readonly TableLayoutPanel _split = new() { Dock = DockStyle.Fill, ColumnCount = 2 };

    readonly Panel _editor = new() { Dock = DockStyle.Fill, BackColor = Theme.Surface, Padding = new Padding(20), Visible = false, AutoScroll = true };
    readonly Label _editTitle = Theme.Text_("", Theme.H2);
    readonly Label _locked = Theme.ErrorBox(FieldW);
    readonly Button _unlock = Theme.SecondaryButton("Unlock", 90, 32);
    readonly Label _error = Theme.ErrorBox(FieldW);
    readonly TextBox _name = Theme.Input(FieldW), _email = Theme.Input(FieldW);
    readonly ComboBox _role = new() { Width = FieldW, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly CheckBox _active = new() { Text = "Active (can sign in)", AutoSize = true };
    readonly TextBox _password = Theme.Input(FieldW, password: true), _pin = Theme.Input(150, password: true);
    readonly Panel _newOnly = new() { AutoSize = true };
    readonly FlowLayoutPanel _resets = new() { AutoSize = true, WrapContents = false };
    readonly Label _selfNote = Theme.Text_("On your own account, Role and Active are locked: you can't demote or deactivate yourself.", Theme.Small, Theme.Text3);
    List<User> _rows = [];
    Guid? _editing;

    public StaffPage(StaffService staff, User me)
    {
        _staff = staff;
        _me = me;
        BackColor = Theme.Bg;
        foreach (var r in Enum.GetValues<Role>()) _role.Items.Add(r);

        _grid.Columns.AddRange([Theme.Col("Name", 110), Theme.Col("Email", 150), Theme.Col("Role", 60), Theme.Col("Active", 55),
            Theme.Col("PIN set", 45), Theme.Col("Locked until", 70, mono: true)]);
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Edit(_rows[e.RowIndex]); };
        _grid.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter && _grid.CurrentRow is { } r) { e.Handled = true; Edit(_rows[r.Index]); } };

        var add = Theme.PrimaryButton("+  Add staff", 140, 40);
        add.Click += (_, _) => Edit(null);
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 80, ColumnCount = 2 };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(Theme.PageTitle("Staff", _summary), 0, 0);
        add.Anchor = AnchorStyles.Right;
        header.Controls.Add(add, 1, 0);

        BuildEditor();
        _split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 0));
        _split.Controls.Add(_grid, 0, 0);
        _split.Controls.Add(_editor, 1, 0);
        Controls.Add(_split);
        Controls.Add(header);
        Reload();
    }

    static bool IsLocked(User u) => u.LockedUntil > DateTime.UtcNow;

    void Reload()
    {
        _rows = _staff.List();
        _summary.Text = $"{_rows.Count} people · {_rows.Count(IsLocked)} locked · double-click to edit";
        _grid.Rows.Clear();
        foreach (var u in _rows)
        {
            var i = _grid.Rows.Add(u.Name + (u.Id == _me.Id ? " (you)" : ""), u.Email, u.Role, u.Active ? "Active" : "Inactive",
                u.PinHash is null ? "—" : "✓", IsLocked(u) ? u.LockedUntil!.Value.ToLocalTime().ToString("HH:mm") : "—");
            if (!u.Active) _grid.Rows[i].DefaultCellStyle.ForeColor = Theme.Text3;
            if (IsLocked(u)) _grid.Rows[i].Cells[5].Style.ForeColor = Theme.Danger;
        }
    }

    void BuildEditor()
    {
        _unlock.Click += (_, _) => Run(() => _staff.Unlock(_editing!.Value), reopen: true);
        var lockRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _locked.Width = FieldW - 100;
        lockRow.Controls.AddRange([_locked, _unlock]);

        var setPassword = Theme.SecondaryButton("Set new password", 165, 38);
        setPassword.Click += (_, _) =>
        {
            if (Prompt.Ask(this, "New password", $"New password for {_name.Text} (8+ characters)") is { } p)
                Run(() => _staff.SetPassword(_editing!.Value, p), reopen: true);
        };
        var setPin = Theme.SecondaryButton("Set new PIN", 165, 38);
        setPin.Click += (_, _) =>
        {
            if (Prompt.Ask(this, "New PIN", $"New PIN for {_name.Text} (4–6 digits). This also unlocks the account.") is { } p)
                Run(() => _staff.SetPin(_editing!.Value, p), reopen: true);
        };
        _resets.Controls.AddRange([setPassword, setPin]);

        static TableLayoutPanel Field(string label, Control input) => Theme.Column(Theme.Text_(label, Theme.Bold, Theme.Text2), input);
        var newCol = Theme.Column(Field("Password * (8+ characters)", _password), Field("PIN (4–6 digits, optional: needed for the POS)", _pin));
        _newOnly.Controls.Add(newCol);

        var save = Theme.PrimaryButton("Save changes", 150, 40);
        save.Click += (_, _) => Save();
        var cancel = Theme.SecondaryButton("Cancel", 90, 40);
        cancel.Click += (_, _) => CloseEditor();
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        buttons.Controls.AddRange([save, cancel]);
        _selfNote.MaximumSize = new Size(FieldW, 0);

        var col = Theme.Column(_editTitle, lockRow, _error, Field("Name *", _name), Field("Email *", _email), Field("Role", _role),
            _newOnly, _resets, _active, _selfNote, buttons);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 10);
        _editor.Controls.Add(col);
    }

    void Edit(User? u)
    {
        _editing = u?.Id;
        _error.Visible = false;
        _editTitle.Text = u is null ? "New staff member" : u.Name;
        _name.Text = u?.Name ?? "";
        _email.Text = u?.Email ?? "";
        _role.SelectedItem = u?.Role ?? Role.Cashier;
        _active.Checked = u?.Active ?? true;
        _password.Clear();
        _pin.Clear();
        _newOnly.Visible = u is null;
        _resets.Visible = u is not null;
        var self = u?.Id == _me.Id;
        _role.Enabled = _active.Enabled = !self;
        _selfNote.Visible = self;
        var locked = u is not null && IsLocked(u);
        _locked.Parent!.Visible = locked;
        if (locked) Theme.ShowError(_locked, $"Locked after 5 wrong PINs, until {u!.LockedUntil!.Value.ToLocalTime():HH:mm}");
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
        var role = (Role)(_role.SelectedItem ?? Role.Cashier);
        if (_editing is { } id) Run(() => _staff.Update(id, _name.Text, _email.Text, role, _active.Checked), reopen: false);
        else Run(() => _staff.Create(_name.Text, _email.Text, role, _password.Text, _pin.Text), reopen: false);
    }

    /// <summary>Runs a change; on success reloads and either closes or re-opens the editor on the same person.</summary>
    void Run(Action change, bool reopen)
    {
        try
        {
            change();
            Reload();
            if (reopen && _editing is { } id && _rows.FirstOrDefault(r => r.Id == id) is { } u) Edit(u);
            else CloseEditor();
        }
        catch (ValidationException ex)
        {
            Theme.ShowError(_error, ex.Message);
        }
    }
}
