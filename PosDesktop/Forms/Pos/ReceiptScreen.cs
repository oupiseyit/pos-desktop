using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A6 · Receipt: change due, prints automatically, New sale (Enter) / Print again.</summary>
sealed class ReceiptScreen : UserControl
{
    readonly MainForm _main;

    public ReceiptScreen(MainForm main, Sale sale)
    {
        _main = main;
        BackColor = Theme.Bg;
        var settings = main.Settings;
        var lines = Receipt.Lines(sale, settings);

        var change = sale.Payments.Sum(p => p.Tendered is { } t ? t - p.Amount : 0);
        var cash = sale.Payments.FirstOrDefault(p => p.Method == PaymentMethod.Cash);
        var done = Theme.Text_("●  Sale complete", Theme.Bold, Theme.Primary);
        var big = Theme.Text_(Theme.Money(change), new Font("Consolas", 48f, FontStyle.Bold), Theme.Primary);
        var detail = Theme.Text_(sale.ReceiptNo + (cash?.Tendered is { } t ? $" · Cash {Theme.Money(t)}" : ""), Theme.Mono, Theme.Text3);
        var printStatus = Theme.Text_("", Theme.Small, Theme.Text3);

        var newSale = Theme.PrimaryButton("New sale   Enter", 260, 56);
        newSale.Font = Theme.H2;
        newSale.Click += (_, _) => NewSale();
        var again = Theme.SecondaryButton("Print again", 260, 46);
        void Print()
        {
            printStatus.Text = ReceiptPrinter.Print(lines) is { } err ? "Couldn't print: " + err : "Sent to the printer.";
            printStatus.ForeColor = printStatus.Text.StartsWith("Couldn't") ? Theme.Danger : Theme.Text3;
        }
        again.Click += (_, _) => Print();

        var left = Theme.Column(done, Theme.Text_("Change due", Theme.Body, Theme.Text2), big, detail, newSale, again, printStatus);
        foreach (Control c in left.Controls) { c.Anchor = AnchorStyles.None; c.Margin = new Padding(0, 0, 0, 10); }
        var preview = new ReceiptView();
        preview.SetLines(lines);

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        left.Anchor = AnchorStyles.None;
        preview.Anchor = AnchorStyles.Top;
        preview.Margin = new Padding(0, 24, 0, 0);
        split.Controls.Add(left, 0, 0);
        split.Controls.Add(preview, 1, 0);

        Controls.Add(split);
        Controls.Add(Theme.Header(settings.ShopName, settings.DeviceCode));
        // SALE-8: print automatically once the screen is up
        Load += (_, _) => BeginInvoke(Print);
    }

    void NewSale() => _main.ShowScreen(new SellScreen(_main));

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter)
        {
            NewSale();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
