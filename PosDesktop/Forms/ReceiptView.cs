using System.Drawing.Printing;

namespace PosDesktop.Forms;

/// <summary>On-screen 80 mm receipt: the same text lines that get printed.</summary>
sealed class ReceiptView : Panel
{
    readonly Label _text = new() { AutoSize = true, Font = new Font("Consolas", 9.5f), ForeColor = Color.Black, BackColor = Color.White };

    public ReceiptView()
    {
        BackColor = Color.White;
        AutoSize = true;
        Padding = new Padding(18);
        BorderStyle = BorderStyle.FixedSingle;
        Controls.Add(_text);
    }

    public void SetLines(IEnumerable<string> lines) => _text.Text = string.Join(Environment.NewLine, lines);
}

static class ReceiptPrinter
{
    static readonly Font PrintFont = new("Consolas", 8f);

    // ponytail: one page, sized for continuous 80 mm thermal paper; paginate if A4 printers ever matter
    /// <summary>Prints to the default printer without a dialog. Returns an error message, or null on success.</summary>
    public static string? Print(IReadOnlyList<string> lines)
    {
        try
        {
            using var doc = new PrintDocument { DocumentName = "Receipt", PrintController = new StandardPrintController() };
            if (!doc.PrinterSettings.IsValid) return "No default printer is set up";
            doc.PrintPage += (_, e) =>
            {
                var g = e.Graphics!;
                float y = 0;
                foreach (var line in lines)
                {
                    g.DrawString(line, PrintFont, Brushes.Black, 0, y);
                    y += PrintFont.GetHeight(g);
                }
                e.HasMorePages = false;
            };
            doc.Print();
            return null;
        }
        catch (Exception ex)
        {
            return ex.Message;
        }
    }
}
