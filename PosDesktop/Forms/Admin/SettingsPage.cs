using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms.Admin;

/// <summary>B10 · Shop settings (admin only), with a live receipt preview. These details print on every receipt.</summary>
sealed class SettingsPage : UserControl
{
    const int W = 560;

    public SettingsPage(CatalogService catalog, MainForm main)
    {
        BackColor = Theme.Bg;
        AutoScroll = true;
        var s = catalog.Settings();

        var error = Theme.ErrorBox(W);
        var saved = Theme.Text_("", Theme.Bold, Theme.Primary);
        TextBox Box(string value, int width = W) { var t = Theme.Input(width); t.Text = value; return t; }
        var shopName = Box(s.ShopName);
        var address = Box(s.Address);
        var phone = Box(s.Phone, 270);
        var taxId = Box(s.TaxId, 270);
        var currency = Box(s.Currency, 120);
        currency.CharacterCasing = CharacterCasing.Upper;
        currency.MaxLength = 3;
        var deviceCode = Box(s.DeviceCode, 120);
        var footer = Box(s.ReceiptFooter);
        footer.Multiline = true;
        footer.Height = 70;

        var save = Theme.PrimaryButton("Save settings", 160, 40);
        save.Click += (_, _) =>
        {
            error.Visible = false;
            saved.Text = "";
            try
            {
                catalog.SaveSettings(new Setting
                {
                    ShopName = shopName.Text, Address = address.Text, Phone = phone.Text, TaxId = taxId.Text,
                    Currency = currency.Text, DeviceCode = deviceCode.Text, ReceiptFooter = footer.Text,
                });
                saved.Text = "Saved. The shop name updates in the header after you sign in again.";
            }
            catch (ValidationException ex)
            {
                Theme.ShowError(error, ex.Message);
            }
        };

        static Label L(string t) => Theme.Text_(t, Theme.Bold, Theme.Text2);
        static TableLayoutPanel Field(string label, Control input) => Theme.Column(L(label), input);
        static FlowLayoutPanel Pair(Control a, Control b)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            a.Margin = new Padding(0, 0, 20, 0);
            row.Controls.AddRange([a, b]);
            return row;
        }

        var col = Theme.Column(
            Theme.PageTitle("Shop settings", Theme.Text_("These details print on every receipt.")),
            error,
            Theme.Text_("Shop details", Theme.H2),
            Field("Shop name *", shopName), Field("Address", address), Pair(Field("Phone", phone), Field("Tax id", taxId)),
            Theme.Text_("Region & till", Theme.H2),
            Pair(Field("Currency", currency), Field("Till code (on receipt numbers)", deviceCode)),
            Theme.Text_("Receipt", Theme.H2),
            Field("Footer", footer),
            save, saved);
        foreach (Control c in col.Controls) c.Margin = new Padding(0, 0, 0, 12);

        // Live preview: the sample sale rendered with the (unsaved) values as you type
        var preview = new ReceiptView();
        void Refresh_() => preview.SetLines(Receipt.Lines(Receipt.Sample(), new Setting
        {
            ShopName = shopName.Text, Address = address.Text.Trim(), Phone = phone.Text.Trim(), TaxId = taxId.Text.Trim(),
            Currency = currency.Text, ReceiptFooter = footer.Text.Trim(),
        }));
        foreach (var box in new[] { shopName, address, phone, taxId, currency, footer }) box.TextChanged += (_, _) => Refresh_();
        Refresh_();
        var previewCol = Theme.Column(Theme.Text_("Live preview · 80 mm", Theme.Bold, Theme.Text2), preview);
        previewCol.Margin = new Padding(40, 70, 0, 0);

        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        row.Controls.AddRange([col, previewCol]);
        Controls.Add(row);
    }
}
