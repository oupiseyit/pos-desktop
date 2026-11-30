namespace PosDesktop.Forms;

/// <summary>A one-field modal ("Discount for Coffee beans: 1.00 or 10%"). Returns null on cancel.</summary>
static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string label, string initial = "")
    {
        using var form = new Form
        {
            Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MinimizeBox = false, MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(380, 150), BackColor = Theme.Surface, Font = Theme.Body,
        };
        var box = Theme.Input(340);
        box.Text = initial;
        box.Font = Theme.MonoLarge;
        var ok = Theme.PrimaryButton("OK", 100, 36);
        ok.DialogResult = DialogResult.OK;
        var cancel = Theme.SecondaryButton("Cancel", 100, 36);
        cancel.DialogResult = DialogResult.Cancel;
        var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([ok, cancel]);
        var col = Theme.Column(Theme.Text_(label, Theme.Bold, Theme.Text2), box, buttons);
        col.Padding = new Padding(20, 16, 20, 0);
        col.Dock = DockStyle.Fill;
        form.Controls.Add(col);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.Shown += (_, _) => { box.Focus(); box.SelectAll(); };
        return form.ShowDialog(owner) == DialogResult.OK ? box.Text : null;
    }
}
