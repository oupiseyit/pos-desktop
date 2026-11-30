using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B1 · Back office login: form on the left, green brand panel on the right.</summary>
sealed class LoginScreen : UserControl
{
    const int W = 380;

    public LoginScreen(MainForm main)
    {
        BackColor = Theme.Surface;
        var title = Theme.Text_("Sign in to back office", Theme.H1);
        var sub = Theme.Text_("For managers and admins.", Theme.Body, Theme.Text2);
        var error = Theme.ErrorBox(W);
        var email = Theme.Input(W);
        var password = Theme.Input(W, password: true);
        var signIn = Theme.PrimaryButton("Sign in", W, 50);
        var back = Theme.Link("← Back to POS", main.ShowStart);

        void Submit()
        {
            try
            {
                main.SignIn(main.Auth.LoginBackOffice(email.Text, password.Text), backOffice: true);
            }
            catch (AuthException ex)
            {
                Theme.ShowError(error, ex.Message);
                password.Clear();
                password.Focus();
            }
        }
        signIn.Click += (_, _) => Submit();
        email.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; password.Focus(); } };
        password.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); } };

        var form = Theme.Column(
            Theme.Brand(main.Settings.ShopName), title, sub, error,
            Theme.Text_("Email", Theme.Bold, Theme.Text2), email,
            Theme.Text_("Password", Theme.Bold, Theme.Text2), password,
            signIn, back);
        foreach (Control c in form.Controls) c.Margin = new Padding(0, 0, 0, 8);
        title.Margin = new Padding(0, 40, 0, 4);
        sub.Margin = new Padding(0, 0, 0, 20);
        signIn.Margin = new Padding(0, 12, 0, 20);

        var brandPanel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Primary, Margin = Padding.Empty };
        var tagline = Theme.Text_("Today’s takings,\nstock and staff in\none place.", new Font("Segoe UI", 26f, FontStyle.Bold), Color.White);
        brandPanel.Controls.Add(Theme.Center(tagline));
        brandPanel.Controls[0].BackColor = Theme.Primary;

        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        split.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var left = Theme.Center(form);
        left.Margin = Padding.Empty;
        split.Controls.Add(left, 0, 0);
        split.Controls.Add(brandPanel, 1, 0);
        Controls.Add(split);
        Load += (_, _) => email.Focus();
    }
}
