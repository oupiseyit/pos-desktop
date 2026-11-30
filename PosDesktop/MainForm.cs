namespace PosDesktop;

// ponytail: placeholder shell; replaced by PIN login (a2) in step 4
public sealed class MainForm : Form
{
    public MainForm()
    {
        Text = "POS";
        ClientSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(new Label { Text = "POS desktop", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter });
    }
}
