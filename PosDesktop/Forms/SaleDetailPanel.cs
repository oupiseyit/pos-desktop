using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms;

/// <summary>Selected sale: header, receipt preview, Reprint, and Void (managers, completed sales only). Used by A7 and B6.</summary>
sealed class SaleDetailPanel : Panel
{
    readonly SaleService _sales;
    readonly User _viewer;
    readonly Func<Setting> _settings;
    readonly Label _title = Theme.Text_("", Theme.H2);
    readonly Label _sub = Theme.Text_("", Theme.Small, Theme.Text3);
    readonly Label _status = Theme.Text_("", Theme.Bold);
    readonly ReceiptView _receipt = new();
    readonly Label _printStatus = Theme.Text_("", Theme.Small, Theme.Text3);
    readonly Button _reprint = Theme.SecondaryButton("Reprint", 150, 44);
    readonly Button _void = Theme.SecondaryButton("Void sale…", 150, 44);
    Sale? _sale;

    /// <summary>Raised after a void, so the list can refresh.</summary>
    public event Action? Changed;

    public SaleDetailPanel(SaleService sales, User viewer, Func<Setting> settings)
    {
        _sales = sales;
        _viewer = viewer;
        _settings = settings;
        BackColor = Theme.Surface;
        Padding = new Padding(18);
        _void.ForeColor = Theme.Danger;
        _reprint.Click += (_, _) =>
        {
            if (_sale is null) return;
            var err = ReceiptPrinter.Print(Receipt.Lines(_sale, _settings()));
            _printStatus.Text = err is null ? "Sent to the printer." : "Couldn't print: " + err;
        };
        _void.Click += (_, _) => Void();

        var head = Theme.Column(_title, _sub, _status);
        head.Dock = DockStyle.Top;
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg, Padding = new Padding(16) };
        scroll.Controls.Add(_receipt);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 80, Padding = new Padding(0, 10, 0, 0) };
        buttons.Controls.AddRange([_reprint, _void, _printStatus]);
        _printStatus.Margin = new Padding(8, 14, 0, 0);
        Controls.Add(scroll);
        Controls.Add(buttons);
        Controls.Add(head);
        Show(null);
    }

    public void Show(Guid? saleId)
    {
        _sale = saleId is { } id ? _sales.Get(id) : null;
        _printStatus.Text = "";
        _receipt.Visible = _reprint.Enabled = _sale is not null;
        if (_sale is not { } s)
        {
            _title.Text = "No sale selected";
            _sub.Text = _status.Text = "";
            _void.Visible = false;
            return;
        }
        _title.Text = s.ReceiptNo;
        _sub.Text = $"{s.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm} · {s.Cashier?.Name}" + (s.Customer is { } c ? $" · {c.Name}" : "");
        var voided = s.Status == SaleStatus.Voided;
        _status.Text = voided ? $"● Voided by {s.VoidedBy?.Name} · {s.VoidReason}" : "● Completed";
        _status.ForeColor = voided ? Theme.Danger : Theme.Primary;
        _void.Visible = _viewer.Role >= Role.Manager && !voided;
        _receipt.SetLines(Receipt.Lines(s, _settings()));
    }

    void Void()
    {
        if (_sale is null) return;
        var reason = Prompt.Ask(this, "Void sale", $"Void {_sale.ReceiptNo} ({Theme.Money(_sale.Total)})? Stock goes back on the shelf. Reason:");
        if (reason is null) return;
        try
        {
            _sales.Void(_viewer, _sale.Id, reason);
            Show(_sale.Id);
            Changed?.Invoke();
        }
        catch (ValidationException ex)
        {
            MessageBox.Show(this, ex.Message, "Void sale", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
