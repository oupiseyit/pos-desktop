using System.Drawing.Drawing2D;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A2 · PIN login: pick a user tile, enter the PIN on the keypad or keyboard.</summary>
sealed class PinLoginScreen : UserControl
{
    const int MaxPin = 6;
    readonly MainForm _main;
    readonly Label _prompt = Theme.Text_("", Theme.Body, Theme.Text2);
    readonly PinDots _dots = new();
    readonly Label _error = Theme.ErrorBox(280);
    readonly List<UserTile> _tiles = [];
    UserTile? _selected;
    string _pin = "";

    public PinLoginScreen(MainForm main)
    {
        _main = main;
        BackColor = Theme.Bg;
        var settings = main.Settings;

        var users = main.Auth.PinUsers();
        var tiles = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Color.Transparent, Margin = new Padding(0, 0, 0, 24) };
        for (var i = 0; i < users.Count; i++)
        {
            var tile = new UserTile(users[i], i);
            tile.Click += (_, _) => Select(tile);
            _tiles.Add(tile);
            tiles.Controls.Add(tile);
        }
        _error.TextAlign = ContentAlignment.MiddleCenter;

        var keypad = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, BackColor = Color.Transparent, Margin = new Padding(0, 12, 0, 0) };
        foreach (var k in new[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "⌫", "0", "→" })
        {
            var b = k == "→" ? Theme.PrimaryButton(k, 88, 66) : Theme.SecondaryButton(k, 88, 66);
            b.Font = Theme.MonoLarge;
            b.Margin = new Padding(5);
            b.TabStop = false;
            b.Click += (_, _) => Press(k);
            keypad.Controls.Add(b);
        }

        var backOffice = Theme.Link("Back office sign-in", main.ShowBackOfficeLogin);
        backOffice.Margin = new Padding(0, 20, 0, 0);

        Control content = users.Count == 0
            ? Theme.Column(Theme.Text_("No staff with a PIN yet. Sign in to the back office to add staff.", Theme.Body, Theme.Text2), backOffice)
            : Theme.Column(tiles, _prompt, _dots, _error, keypad, backOffice);
        foreach (Control c in content.Controls) c.Anchor = AnchorStyles.None;

        Controls.Add(Theme.Center(content));
        Controls.Add(Theme.Header(settings.ShopName, settings.DeviceCode));
        if (_tiles.Count > 0) Select(_tiles[0]);
    }

    void Select(UserTile tile)
    {
        _selected = tile;
        foreach (var t in _tiles) t.SetSelected(t == tile);
        _prompt.Text = $"Enter PIN for {tile.User.Name}";
        _error.Visible = false;
        SetPin("");
    }

    void SetPin(string pin, bool error = false)
    {
        _pin = pin;
        _dots.Set(pin.Length, error);
    }

    void Press(string key)
    {
        if (_selected is null) return;
        if (key == "⌫") SetPin(_pin.Length > 0 ? _pin[..^1] : "");
        else if (key == "→") Submit();
        else if (_pin.Length < MaxPin) SetPin(_pin + key);
    }

    void Submit()
    {
        if (_selected is null || _pin.Length == 0) return;
        try
        {
            var user = _main.Auth.LoginPin(_selected.User.Id, _pin);
            _main.SignIn(user, backOffice: false);
        }
        catch (AuthException ex)
        {
            Theme.ShowError(_error, ex.LockedUntil is { } until ? $"Locked until {until.ToLocalTime():HH:mm}" : ex.Message);
            SetPin(new string('•', _pin.Length), error: true);
            _pin = "";
        }
    }

    // Physical keyboard and keypad: digits, Backspace, Enter
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData is >= Keys.D0 and <= Keys.D9) Press(((char)('0' + (keyData - Keys.D0))).ToString());
        else if (keyData is >= Keys.NumPad0 and <= Keys.NumPad9) Press(((char)('0' + (keyData - Keys.NumPad0))).ToString());
        else if (keyData == Keys.Back) Press("⌫");
        else if (keyData == Keys.Enter) Press("→");
        else return base.ProcessCmdKey(ref msg, keyData);
        return true;
    }

    /// <summary>Avatar circle with initials + name; green border when selected.</summary>
    sealed class UserTile : Control
    {
        static readonly Color[] Colors = [Theme.Primary, Theme.Info, Theme.Warn, Theme.Danger];
        readonly Color _color;
        bool _selected;

        public User User { get; }

        public void SetSelected(bool selected)
        {
            _selected = selected;
            Invalidate();
        }

        public UserTile(User user, int index)
        {
            User = user;
            _color = Colors[index % Colors.Length];
            Size = new Size(112, 100);
            Margin = new Padding(6);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            using (var path = Theme.Rounded(new Rectangle(1, 1, Width - 3, Height - 3), 10))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var pen = new Pen(_selected ? Theme.Primary : Theme.Border, _selected ? 2 : 1))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            var circle = new Rectangle(Width / 2 - 22, 14, 44, 44);
            using (var brush = new SolidBrush(_color)) g.FillEllipse(brush, circle);
            var initials = User.Name.Length >= 2 ? User.Name[..2].ToUpperInvariant() : User.Name.ToUpperInvariant();
            TextRenderer.DrawText(g, initials, Theme.Bold, circle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g, User.Name, Theme.Bold, new Rectangle(4, 64, Width - 8, 24), Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// <summary>4–6 PIN dots: filled for entered digits, red after a wrong PIN.</summary>
    sealed class PinDots : Control
    {
        int _filled;
        bool _error;

        public PinDots()
        {
            Size = new Size(6 * 28, 28);
            Margin = new Padding(0, 10, 0, 10);
            DoubleBuffered = true;
        }

        public void Set(int filled, bool error)
        {
            _filled = filled;
            _error = error;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Theme.Bg);
            var count = Math.Max(4, _filled);
            var x0 = (Width - count * 28) / 2 + 7;
            for (var i = 0; i < count; i++)
            {
                var r = new Rectangle(x0 + i * 28, 7, 13, 13);
                if (i < _filled)
                {
                    using var b = new SolidBrush(_error ? Theme.Danger : Theme.Text);
                    g.FillEllipse(b, r);
                }
                else
                {
                    using var p = new Pen(Theme.BorderStrong, 1.5f);
                    g.DrawEllipse(p, r);
                }
            }
        }
    }
}
