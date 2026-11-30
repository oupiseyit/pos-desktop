namespace PosDesktop.Forms;

// ponytail: placeholder landing page; replaced by Sell (a3, step 6) and the back-office shell (step 5)
sealed class SignedInScreen : UserControl
{
    public SignedInScreen(MainForm main, bool backOffice)
    {
        BackColor = Theme.Bg;
        var user = main.CurrentUser!;
        var signOut = Theme.SecondaryButton("Sign out", 110, 32);
        signOut.Click += (_, _) => main.SignOut();
        var col = Theme.Column(
            Theme.Text_($"Signed in as {user.Name} · {user.Role}", Theme.H2),
            Theme.Text_(backOffice ? "Back office screens come in step 5." : "The Sell screen comes in step 6.", Theme.Body, Theme.Text2));
        foreach (Control c in col.Controls) c.Anchor = AnchorStyles.None;
        Controls.Add(Theme.Center(col));
        var s = main.Settings;
        Controls.Add(Theme.Header(s.ShopName, s.DeviceCode, signOut));
    }
}
