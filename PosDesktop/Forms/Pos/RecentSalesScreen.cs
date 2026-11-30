using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A7 · Recent sales: find by receipt number, reprint; managers can void. Cashiers see their own sales from today.</summary>
sealed class RecentSalesScreen : UserControl
{
    readonly SaleService _sales;
    readonly User _viewer;
    readonly TextBox _search = Theme.Input(420);
    readonly DataGridView _grid = Theme.Grid();
    readonly SaleDetailPanel _detail;
    List<SaleRow> _rows = [];
    static readonly Font Struck = new(Theme.Mono, FontStyle.Strikeout);

    public RecentSalesScreen(MainForm main)
    {
        _viewer = main.CurrentUser!;
        _sales = new SaleService(main.Db);
        BackColor = Theme.Bg;

        var back = Theme.SecondaryButton("←  Sell", 90, 36);
        back.Click += (_, _) => main.ShowScreen(new SellScreen(main));
        var title = Theme.Text_("Recent sales", Theme.H2);
        var scope = Theme.Text_(_viewer.Role == Role.Cashier ? $"{main.Settings.DeviceCode} · your sales today" : $"Manager view · {_viewer.Name}", Theme.Small, Theme.Text2);
        title.Margin = new Padding(12, 6, 12, 0);
        scope.Margin = new Padding(0, 9, 0, 0);
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 60, BackColor = Theme.Surface, Padding = new Padding(20, 12, 20, 0), WrapContents = false };
        top.Controls.AddRange([back, title, scope]);

        _search.PlaceholderText = "Receipt number, e.g. PC1-000124";
        _search.TextChanged += (_, _) => Reload();
        _grid.Columns.AddRange([Theme.Col("Receipt", 110, mono: true), Theme.Col("Time", 70, mono: true), Theme.Col("Cashier", 100),
            Theme.Col("Total", 70, number: true), Theme.Col("Status", 80)]);
        _grid.SelectionChanged += (_, _) => _detail?.Show(_grid.CurrentRow is { Index: var i } && i < _rows.Count ? _rows[i].Id : null);

        _detail = new SaleDetailPanel(_sales, _viewer, () => main.Settings) { Dock = DockStyle.Right, Width = 440 };
        _detail.Changed += Reload;

        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 16, 20, 20) };
        left.Controls.Add(_grid);
        left.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12 });
        var searchRow = new Panel { Dock = DockStyle.Top, Height = 30 };
        searchRow.Controls.Add(_search);
        left.Controls.Add(searchRow);

        Controls.Add(left);
        Controls.Add(_detail);
        Controls.Add(top);
        Reload();
        Load += (_, _) => _search.Focus();
    }

    void Reload()
    {
        var keep = _grid.CurrentRow is { Index: var i } && i < _rows.Count ? _rows[i].Id : (Guid?)null;
        var filter = new SaleFilter(From: LocalDays.Today, To: LocalDays.Today, ReceiptNo: _search.Text);
        _rows = _sales.List(_viewer, filter, take: 200);
        _grid.Rows.Clear();
        foreach (var s in _rows)
        {
            var r = _grid.Rows.Add(s.ReceiptNo, s.CreatedAt.ToLocalTime().ToString("HH:mm"), s.Cashier, Theme.Money(s.Total), s.Status == SaleStatus.Voided ? "● Voided" : "● Completed");
            _grid.Rows[r].Cells[4].Style.ForeColor = s.Status == SaleStatus.Voided ? Theme.Danger : Theme.Primary;
            if (s.Status == SaleStatus.Voided) _grid.Rows[r].Cells[3].Style.Font = Struck;
        }
        var idx = keep is { } id ? _rows.FindIndex(r => r.Id == id) : -1;
        if (_rows.Count > 0) _grid.CurrentCell = _grid.Rows[Math.Max(0, idx)].Cells[0];
        _detail.Show(_rows.Count > 0 ? _rows[Math.Max(0, idx)].Id : null);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            _search.Clear();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
