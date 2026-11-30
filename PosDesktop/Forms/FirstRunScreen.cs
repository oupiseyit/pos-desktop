using System.ComponentModel.DataAnnotations;

namespace PosDesktop.Forms;

/// <summary>Shown once, on an empty database: create the owner (replaces the web seed's .env admin).</summary>
sealed class FirstRunScreen : UserControl
{
    const int W = 380;

    public FirstRunScreen(MainForm main)
    {
        BackColor = Theme.Bg;
        var title = Theme.Text_("Set up your shop", Theme.H1);
        var sub = Theme.Text_("Create the owner account. You'll use it to sign in to the back office.", Theme.Body, Theme.Text2);
        sub.MaximumSize = new Size(W, 0);
        var error = Theme.ErrorBox(W);
        var email = Theme.Input(W);
        var password = Theme.Input(W, password: true);
        var confirm = Theme.Input(W, password: true);
        var demo = new CheckBox
        {
            Text = "Add demo data (manager + cashier with PIN 1234, sample products and customers)",
            AutoSize = true, MaximumSize = new Size(W, 0), Font = Theme.Small, ForeColor = Theme.Text2,
        };
        var create = Theme.PrimaryButton("Create owner", W);

        void Submit()
        {
            if (password.Text != confirm.Text)
            {
                Theme.ShowError(error, "Passwords don't match");
                return;
            }
            try
            {
                main.Auth.CreateOwner(email.Text, password.Text, demo.Checked);
                if (demo.Checked) main.ShowStart();
                else main.ShowBackOfficeLogin(); // the owner has no PIN, so the PIN screen would be empty
            }
            catch (ValidationException ex)
            {
                Theme.ShowError(error, ex.Message);
            }
        }
        create.Click += (_, _) => Submit();
        confirm.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Submit(); } };

        var col = Theme.Column(
            Theme.Brand(main.Settings.ShopName), title, sub, error,
            Theme.Text_("Owner email", Theme.Bold, Theme.Text2), email,
            Theme.Text_("Password (8+ characters)", Theme.Bold, Theme.Text2), password,
            Theme.Text_("Confirm password", Theme.Bold, Theme.Text2), confirm,
            demo, create);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 10);
        title.Margin = new Padding(0, 24, 0, 4);
        sub.Margin = new Padding(0, 0, 0, 16);
        Controls.Add(Theme.Center(col));
    }
}
