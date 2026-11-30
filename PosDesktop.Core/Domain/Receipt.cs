using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>Plain-text 80 mm receipt (42 monospace columns), used for printing and on-screen preview.</summary>
public static class Receipt
{
    public const int Width = 42;

    static string M(decimal v) => v.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
    static string Center(string s) => s.Length >= Width ? s[..Width] : new string(' ', (Width - s.Length) / 2) + s;
    static string Rule => new('-', Width);

    /// <summary>Left text and right text on one line; the left side is cut to make room.</summary>
    static string Row(string left, string right)
    {
        var room = Width - right.Length - 1;
        if (left.Length > room) left = left[..Math.Max(0, room)];
        return left + new string(' ', Width - left.Length - right.Length) + right;
    }

    /// <param name="sale">Needs Items, Payments, Cashier and Customer loaded (see SaleService.Get).</param>
    public static List<string> Lines(Sale sale, Setting shop)
    {
        var out_ = new List<string> { Center(shop.ShopName) };
        if (shop.Address.Length > 0) out_.Add(Center(shop.Address));
        var contact = string.Join(" · ", new[] { shop.Phone.Length > 0 ? "Tel " + shop.Phone : "", shop.TaxId.Length > 0 ? "VAT " + shop.TaxId : "" }.Where(s => s.Length > 0));
        if (contact.Length > 0) out_.Add(Center(contact));
        if (sale.Status == SaleStatus.Voided) out_.AddRange(["", Center("*** VOID ***")]);
        out_.Add(Rule);

        out_.Add(Row(sale.ReceiptNo, sale.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm")));
        out_.Add(Row("Cashier", sale.Cashier?.Name ?? ""));
        if (sale.Customer is { } c) out_.Add(Row("Customer", c.Name));
        out_.Add(Rule);

        foreach (var i in sale.Items)
        {
            out_.Add(Row($"{i.Qty} x {i.NameSnapshot}", M(i.UnitPrice * i.Qty)));
            out_.Add(Row($"   {M(i.UnitPrice)} each", i.Discount > 0 ? $"discount -{M(i.Discount)}" : ""));
        }
        out_.Add(Rule);

        out_.Add(Row("Subtotal", M(sale.Subtotal)));
        if (sale.Discount > 0) out_.Add(Row("Discount", "-" + M(sale.Discount)));
        out_.Add(Row("Tax", M(sale.Tax)));
        out_.Add(Row("TOTAL " + shop.Currency, M(sale.Total)));
        out_.Add("");
        foreach (var p in sale.Payments)
        {
            var label = p.Method switch { PaymentMethod.Cash => "Cash", PaymentMethod.Card => "Card", _ => "Other" };
            out_.Add(Row(p.Reference is null ? label : $"{label} ({p.Reference})", M(p.Tendered ?? p.Amount)));
            if (p.Tendered is { } t && t > p.Amount) out_.Add(Row("Change", M(t - p.Amount)));
        }
        if (sale.Status == SaleStatus.Voided && sale.VoidReason is { } reason)
        {
            out_.Add(Rule);
            out_.Add(Row("Voided: " + reason, ""));
        }
        out_.Add(Rule);
        if (shop.ReceiptFooter.Length > 0) out_.AddRange(shop.ReceiptFooter.Split('\n').Select(l => Center(l.TrimEnd('\r'))));
        return out_;
    }

    /// <summary>A made-up sale for the settings page preview.</summary>
    public static Sale Sample() => new()
    {
        ReceiptNo = "PC1-000124", DeviceCode = "PC1", CreatedAt = DateTime.UtcNow, Cashier = new User { Name = "Sokha", Email = "", PasswordHash = "" },
        Items =
        [
            new SaleItem { NameSnapshot = "Coffee beans 250g", UnitPrice = 6.50m, Qty = 2, Discount = 1.00m },
            new SaleItem { NameSnapshot = "Water 500ml", UnitPrice = 0.50m, Qty = 6 },
        ],
        Subtotal = 16.00m, Discount = 1.00m, Tax = 1.50m, Total = 16.50m,
        Payments = [new Payment { Method = PaymentMethod.Cash, Amount = 16.50m, Tendered = 20.00m }],
    };
}
