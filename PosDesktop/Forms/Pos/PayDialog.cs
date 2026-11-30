using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Pos;

/// <summary>A5 · Pay: cash (tendered + change, quick amounts), card/other (amount + reference), split payments.</summary>
sealed class PayDialog : Form
{
    readonly decimal _due;
    readonly List<PaymentInput> _payments = [];
    PaymentMethod _method = PaymentMethod.Cash;

    readonly Label _paid = Theme.Text_("", Theme.Body, Theme.Text2);
    readonly Dictionary<PaymentMethod, Button> _methods = [];
    readonly Label _inputLabel = Theme.Text_("", Theme.Bold, Theme.Text2);
    readonly TextBox _input = new() { Width = 540, Font = new Font("Consolas", 22f), TextAlign = HorizontalAlignment.Right, BorderStyle = BorderStyle.FixedSingle };
    readonly FlowLayoutPanel _quick = new() { AutoSize = true, WrapContents = false };
    readonly TextBox _reference = Theme.Input(540);
    readonly Label _change = Theme.Text_("", new Font("Consolas", 20f, FontStyle.Bold), Theme.Primary);
    readonly Label _error = Theme.ErrorBox(540);
    readonly Label _list = Theme.Text_("None yet. Enter a partial amount and press Add payment to split.", Theme.Small, Theme.Text3);
    readonly Button _add = Theme.SecondaryButton("+ Add payment", 140, 34);
    readonly Button _complete = Theme.PrimaryButton("Complete sale", 180, 48);

    /// <summary>All payments, including the final one, once the dialog returns OK.</summary>
    public IReadOnlyList<PaymentInput> Payments => _payments;

    public PayDialog(decimal due)
    {
        _due = due;
        Text = "Pay";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MinimizeBox = MaximizeBox = ShowInTaskbar = false;
        ClientSize = new Size(580, 640);
        BackColor = Theme.Surface;
        Font = Theme.Body;

        var amount = Theme.Text_(Theme.Money(due), new Font("Consolas", 34f, FontStyle.Bold));
        var methods = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        foreach (var (m, label) in new[] { (PaymentMethod.Cash, "Cash"), (PaymentMethod.Card, "Card"), (PaymentMethod.Other, "Other") })
        {
            var b = Theme.SecondaryButton(label, 174, 50);
            b.Font = Theme.Bold;
            b.Margin = new Padding(0, 0, 9, 0);
            b.Click += (_, _) => SetMethod(m);
            _methods[m] = b;
            methods.Controls.Add(b);
        }
        _reference.PlaceholderText = "Reference (optional), e.g. last 4 digits or approval code";
        _input.TextChanged += (_, _) => Update_();
        _add.Click += (_, _) => AddPartial();
        _complete.Click += (_, _) => Complete();
        var cancel = Theme.SecondaryButton("Cancel", 100, 48);
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;

        var listHead = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        var payLabel = Theme.Text_("Payments", Theme.Bold, Theme.Text2);
        payLabel.Margin = new Padding(0, 8, 300, 0);
        listHead.Controls.AddRange([payLabel, _add]);
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Anchor = AnchorStyles.Right };
        buttons.Controls.AddRange([cancel, _complete]);

        var col = Theme.Column(
            Theme.Text_("Amount due", Theme.Body, Theme.Text2), amount, _paid, methods, _inputLabel, _input, _quick, _reference, _change, _error,
            listHead, _list, buttons);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 8);
        methods.Margin = new Padding(0, 8, 0, 12);
        col.Location = new Point(20, 14);
        Controls.Add(col);

        SetMethod(PaymentMethod.Cash);
        Shown += (_, _) => _input.Focus();
    }

    decimal Remaining => _due - _payments.Sum(p => p.Amount);

    void SetMethod(PaymentMethod m)
    {
        _method = m;
        foreach (var (method, b) in _methods)
        {
            b.BackColor = method == m ? Theme.Primary50 : Theme.Surface;
            b.FlatAppearance.BorderColor = method == m ? Theme.Primary : Theme.Border;
        }
        var cash = m == PaymentMethod.Cash;
        _inputLabel.Text = cash ? "Cash tendered" : "Amount (run the card on the terminal first)";
        _input.Text = cash ? "" : Theme.Money(Remaining); // card/other default to the remaining total
        _reference.Visible = !cash;
        _quick.Visible = _change.Visible = cash;
        BuildQuick();
        Update_();
        _input.Focus();
        _input.SelectAll();
    }

    void BuildQuick()
    {
        _quick.Controls.Clear();
        foreach (var v in PayState.QuickCash(Remaining))
        {
            var b = Theme.SecondaryButton(v == Remaining ? "Exact" : Theme.Money(v), 100, 40);
            b.Font = Theme.Mono;
            b.Margin = new Padding(0, 0, 10, 0);
            b.Click += (_, _) => { _input.Text = Theme.Money(v); _input.Focus(); };
            _quick.Controls.Add(b);
        }
    }

    PayState State => PayState.Of(_due, _payments, _method, _input.Text);

    void Update_()
    {
        var s = State;
        _paid.Text = $"Paid {Theme.Money(s.Paid)} · Remaining {Theme.Money(s.Remaining)}";
        _change.Text = $"Change  {Theme.Money(s.Change)}";
        _error.Visible = false;
        if (s.Error is { } err) Theme.ShowError(_error, err);
        _add.Enabled = s.CanAdd;
        _complete.Enabled = s.CanComplete;
        _list.Text = _payments.Count == 0
            ? "None yet. Enter a partial amount and press Add payment to split."
            : string.Join("\n", _payments.Select(p => $"{p.Method,-6} {Theme.Money(p.Amount),10}{(p.Reference is null ? "" : "  " + p.Reference)}"));
    }

    void AddPartial()
    {
        var s = State;
        if (!s.CanAdd) return;
        var amount = decimal.Parse(_input.Text.Trim(), System.Globalization.CultureInfo.InvariantCulture);
        _payments.Add(_method == PaymentMethod.Cash
            ? new PaymentInput(_method, amount, amount)
            : new PaymentInput(_method, amount, null, Ref()));
        SetMethod(_method); // refresh defaults for the new remaining
    }

    string? Ref() => string.IsNullOrWhiteSpace(_reference.Text) ? null : _reference.Text.Trim();

    void Complete()
    {
        var s = State;
        if (!s.CanComplete) return;
        if (s.Final is { } final) _payments.Add(final with { Reference = final.Method == PaymentMethod.Cash ? null : Ref() });
        DialogResult = DialogResult.OK;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Enter && State.CanComplete)
        {
            Complete();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
