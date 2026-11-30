using System.Globalization;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

public sealed class CartLine(Guid productId, string name, decimal unitPrice, decimal taxRate)
{
    public Guid ProductId { get; } = productId;
    public string Name { get; } = name;
    public decimal UnitPrice { get; } = unitPrice;
    public decimal TaxRate { get; } = taxRate;
    public int Qty { get; internal set; } = 1;
    public decimal Discount { get; internal set; }
    public decimal Gross => UnitPrice * Qty;
    public LineInput ToInput() => new(UnitPrice, Qty, Discount, TaxRate);
}

/// <summary>The sale being rung up (A3). Port of pos-system apps/pos/src/cart.ts.</summary>
public sealed class Cart
{
    readonly List<CartLine> _lines = [];
    public IReadOnlyList<CartLine> Lines => _lines;
    public Guid? CustomerId { get; set; }
    public string? CustomerName { get; set; }

    public bool IsEmpty => _lines.Count == 0;
    public TotalsResult Totals => Domain.Totals.Compute(_lines.Select(l => l.ToInput())).Totals;

    /// <summary>Adds one of a product: increments an existing line, else appends.</summary>
    public CartLine Add(Product p)
    {
        var line = _lines.FirstOrDefault(l => l.ProductId == p.Id);
        if (line is null) _lines.Add(line = new CartLine(p.Id, p.Name, p.Price, p.TaxRate));
        else SetQty(p.Id, line.Qty + 1);
        return line;
    }

    /// <summary>qty &lt; 1 removes the line; a discount bigger than the new line amount is cut down to it.</summary>
    public void SetQty(Guid productId, int qty)
    {
        var line = _lines.FirstOrDefault(l => l.ProductId == productId);
        if (line is null) return;
        if (qty < 1)
        {
            _lines.Remove(line);
            return;
        }
        line.Qty = Math.Min(qty, Input.MaxQty);
        line.Discount = Math.Min(line.Discount, line.Gross);
    }

    /// <summary>Discount typed as an amount ("1.00") or percent of the line ("10%"). Returns an error message or null.</summary>
    public string? SetDiscount(Guid productId, string input)
    {
        var line = _lines.FirstOrDefault(l => l.ProductId == productId);
        if (line is null) return "Pick a line first";
        var amount = ParseDiscount(line.Gross, input);
        if (amount is null) return $"Enter an amount up to {line.Gross:0.00}, or a percent like 10%";
        line.Discount = amount.Value;
        return null;
    }

    /// <summary>Amount in money, or null when invalid or more than the line.</summary>
    public static decimal? ParseDiscount(decimal lineGross, string input)
    {
        var s = input.Trim();
        var pct = s.EndsWith('%');
        if (pct) s = s[..^1].Trim();
        if (s.Length == 0) s = "0";
        if (!decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var v) || v != Math.Round(v, 2))
            return null;
        var amount = pct ? Math.Round(lineGross * v / 100m, 2, MidpointRounding.AwayFromZero) : v;
        return amount <= lineGross ? amount : null;
    }

    public void Clear()
    {
        _lines.Clear();
        CustomerId = null;
        CustomerName = null;
    }
}

public sealed record PaymentInput(PaymentMethod Method, decimal Amount, decimal? Tendered = null, string? Reference = null)
{
    public decimal? Change => Tendered - Amount;
}

/// <summary>
/// State of the pay dialog (A5). <paramref name="input"/> is the cash tendered (Cash) or the amount (Card/Other).
/// <see cref="Final"/> is the payment that Complete would add; completing is possible only when it closes the bill.
/// </summary>
public sealed record PayState(decimal Paid, decimal Remaining, decimal Change, PaymentInput? Final, bool CanComplete, bool CanAdd, string? Error)
{
    public static PayState Of(decimal due, IReadOnlyList<PaymentInput> payments, PaymentMethod method, string input)
    {
        var paid = payments.Sum(p => p.Amount);
        var remaining = due - paid;
        var state = new PayState(paid, remaining, 0, null, remaining == 0 && payments.Count > 0, false, null);
        if (remaining <= 0) return state;

        var s = input.Trim();
        decimal amt = 0;
        if (s.Length > 0 && (!decimal.TryParse(s, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out amt) || amt != Math.Round(amt, 2)))
            return state with { Error = "Enter an amount like 12.50" };
        // Also catches a barcode scanned into the tender box by mistake
        if (amt > Input.MaxMoney) return state with { Error = "That amount is too large. Check the cash tendered." };

        state = state with { CanAdd = amt > 0 && amt < remaining };
        if (method == PaymentMethod.Cash)
        {
            if (amt >= remaining) state = state with { Final = new PaymentInput(method, remaining, amt), Change = amt - remaining };
            else if (amt > 0) state = state with { Error = $"Less than the {remaining:0.00} remaining. Add it as a part payment, or enter more." };
        }
        else if (amt == remaining) state = state with { Final = new PaymentInput(method, amt) };
        else if (amt > remaining) state = state with { Error = $"Can't be more than the {remaining:0.00} remaining" };
        return state with { CanComplete = state.Final is not null };
    }

    /// <summary>Quick cash buttons: exact, the next whole unit, then common notes above the amount.</summary>
    public static List<decimal> QuickCash(decimal remaining) =>
        new[] { remaining, Math.Ceiling(remaining) }
            .Concat(new[] { 5m, 10m, 20m, 50m, 100m }.Where(n => n > remaining))
            .Distinct().Take(5).ToList();
}
