using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B6 · Sales: filter by date range, cashier, status, customer, receipt; detail with reprint and void.</summary>
sealed class SalesPage : UserControl
{
    readonly SaleService _sales;
    readonly User _viewer;
    readonly Label _summary = Theme.Text_("");
    readonly DateTimePicker _from = new() { Width = 130, Format = DateTimePickerFormat.Short };
    readonly DateTimePicker _to = new() { Width = 130, Format = DateTimePickerFormat.Short };
    readonly ComboBox _cashier = new() { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly ComboBox _status = new() { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    readonly TextBox _customer = Theme.Input(140);
    readonly TextBox _receipt = Theme.Input(130);
    readonly DataGridView _grid = Theme.Grid();
    readonly SaleDetailPanel _detail;
    List<SaleRow> _rows = [];

    public SalesPage(SaleService sales, User viewer, Func<Setting> settings)
    {
        _sales = sales;
        _viewer = viewer;
        BackColor = Theme.Bg;

        _cashier.Items.Add(new Choice<Guid?>("All cashiers", null));
        foreach (var (id, name) in sales.Staff()) _cashier.Items.Add(new Choice<Guid?>(name, id));
        _cashier.SelectedIndex = 0;
        _status.Items.AddRange([new Choice<SaleStatus?>("Any status", null), new Choice<SaleStatus?>("Completed", SaleStatus.Completed), new Choice<SaleStatus?>("Voided", SaleStatus.Voided)]);
        _status.SelectedIndex = 0;
        _customer.PlaceholderText = "Customer";
        _receipt.PlaceholderText = "Receipt no";
        foreach (var c in new Control[] { _from, _to, _cashier, _status, _customer, _receipt })
        {
            c.Margin = new Padding(0, 0, 8, 0);
            switch (c)
            {
                case DateTimePicker d: d.ValueChanged += (_, _) => Reload(); break;
                case ComboBox b: b.SelectedIndexChanged += (_, _) => Reload(); break;
                case TextBox t: t.TextChanged += (_, _) => Reload(); break;
            }
        }
        var filters = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, WrapContents = false };
        filters.Controls.AddRange([_from, Theme.Text_("→", Theme.Body, Theme.Text3), _to, _cashier, _status, _customer, _receipt]);

        _grid.Columns.AddRange([Theme.Col("Receipt", 100, mono: true), Theme.Col("Date", 100, mono: true), Theme.Col("Cashier", 80),
            Theme.Col("Customer", 100), Theme.Col("Payment", 60), Theme.Col("Total", 60, number: true), Theme.Col("Status", 80)]);
        _grid.SelectionChanged += (_, _) => _detail?.Show(_grid.CurrentRow is { Index: var i } && i < _rows.Count ? _rows[i].Id : null);

        _detail = new SaleDetailPanel(sales, viewer, settings) { Dock = DockStyle.Right, Width = 420 };
        _detail.Changed += Reload;

        var header = Theme.PageTitle("Sales", _summary);
        header.Dock = DockStyle.Top;
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 16, 0) };
        left.Controls.Add(_grid);
        left.Controls.Add(filters);

        Controls.Add(left);
        Controls.Add(_detail);
        Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
        Controls.Add(header);
        Reload();
    }

    void Reload()
    {
        var (count, net) = _sales.DaySummary(LocalDays.Today);
        _summary.Text = $"{count} sales today · {Theme.Money(net)} net";
        var filter = new SaleFilter(
            DateOnly.FromDateTime(_from.Value), DateOnly.FromDateTime(_to.Value), (_cashier.SelectedItem as Choice<Guid?>)?.Value, null,
            (_status.SelectedItem as Choice<SaleStatus?>)?.Value, _customer.Text, _receipt.Text);
        _rows = _sales.List(_viewer, filter);
        _grid.Rows.Clear();
        foreach (var s in _rows)
        {
            var r = _grid.Rows.Add(s.ReceiptNo, s.CreatedAt.ToLocalTime().ToString("dd/MM HH:mm"), s.Cashier, s.Customer ?? "—", s.Payment,
                Theme.Money(s.Total), s.Status == SaleStatus.Voided ? "● Voided" : "● Completed");
            _grid.Rows[r].Cells[6].Style.ForeColor = s.Status == SaleStatus.Voided ? Theme.Danger : Theme.Primary;
        }
        _detail.Show(_rows.Count > 0 ? _rows[0].Id : null);
    }
}
