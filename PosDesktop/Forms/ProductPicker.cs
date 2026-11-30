using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Forms;

/// <summary>"Search or scan a product" box: Enter picks the exact barcode/SKU or only match; several matches pop a short list.</summary>
sealed class ProductPicker : FlowLayoutPanel
{
    readonly CatalogService _catalog;
    readonly TextBox _box;
    readonly Label _status = Theme.Text_("", Theme.Body, Theme.Danger);

    public event Action<Product>? Picked;

    public ProductPicker(CatalogService catalog, int width)
    {
        _catalog = catalog;
        AutoSize = true;
        WrapContents = false;
        _box = Theme.Input(width);
        _box.PlaceholderText = "Search or scan a product, then Enter";
        _status.Margin = new Padding(8, 4, 0, 0);
        _box.TextChanged += (_, _) => _status.Text = "";
        _box.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            Find();
        };
        Controls.AddRange([_box, _status]);
    }

    public void FocusBox() => _box.Focus();

    void Find()
    {
        var text = _box.Text.Trim();
        var (hit, matches) = _catalog.FindForScan(text);
        if (hit is not null)
        {
            Pick(hit);
            return;
        }
        if (matches == 0)
        {
            _status.Text = text.Length > 0 ? $"Not found: {text}" : "";
            _box.SelectAll();
            return;
        }
        var menu = new ContextMenuStrip();
        foreach (var p in _catalog.Products(text).Take(12))
            menu.Items.Add($"{p.Name} · {p.Sku}", null, (_, _) => Pick(p));
        if (matches > 12) menu.Items.Add($"…and {matches - 12} more, type more of the name").Enabled = false;
        menu.Show(_box, new Point(0, _box.Height));
    }

    void Pick(Product p)
    {
        _box.Clear();
        Picked?.Invoke(p);
        _box.Focus();
    }
}
