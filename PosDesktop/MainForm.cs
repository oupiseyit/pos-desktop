using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;
using PosDesktop.Forms;
using PosDesktop.Forms.Admin;
using PosDesktop.Forms.Pos;

namespace PosDesktop;

/// <summary>The only window. Screens are UserControls swapped in and out, like pages.</summary>
public sealed class MainForm : Form
{
    public PosDb Db { get; }
    public AuthService Auth { get; }
    public User? CurrentUser { get; private set; }

    public MainForm(PosDb db)
    {
        Db = db;
        Auth = new AuthService(db);
        Text = "POS";
        BackColor = Theme.Bg;
        Font = Theme.Body;
        MinimumSize = new Size(1024, 700);
        StartPosition = FormStartPosition.CenterScreen;
        WindowState = FormWindowState.Maximized;
        ShowStart();
    }

    public Setting Settings => Db.Settings.Find(1) ?? new Setting();

    public void ShowScreen(Control screen)
    {
        var old = Controls.Cast<Control>().ToList();
        screen.Dock = DockStyle.Fill;
        Controls.Add(screen);
        foreach (var c in old)
        {
            Controls.Remove(c);
            c.Dispose();
        }
        screen.SelectNextControl(screen, true, true, true, true);
    }

    public void ShowStart() =>
        ShowScreen(Auth.NeedsFirstRun() ? new FirstRunScreen(this) : new PinLoginScreen(this));

    public void ShowBackOfficeLogin() => ShowScreen(new LoginScreen(this));

    public void SignIn(User user, bool backOffice)
    {
        CurrentUser = user;
        ShowScreen(backOffice ? new BackOfficeScreen(this) : new SignedInScreen(this));
    }

    public void SignOut()
    {
        CurrentUser = null;
        ShowStart();
    }
}
