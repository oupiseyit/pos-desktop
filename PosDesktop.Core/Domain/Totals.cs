namespace PosDesktop.Core.Domain;

/// <param name="TaxRate">Percent: 10.00m = 10 %.</param>
public sealed record LineInput(decimal UnitPrice, int Qty, decimal Discount, decimal TaxRate);

public sealed record LineResult(decimal Tax, decimal LineTotal);

public sealed record TotalsResult(decimal Subtotal, decimal Discount, decimal Tax, decimal Total);

/// <summary>
/// The only place sale money is computed. Port of pos-system apps/api/src/totals.ts.
/// <c>decimal</c> is exact base-10, so no cents conversion is needed. Input checks
/// (qty &gt; 0, discount ≤ line, ≤ 2 decimals) belong to the caller (SaleService).
/// </summary>
public static class Totals
{
    public static (IReadOnlyList<LineResult> Lines, TotalsResult Totals) Compute(IEnumerable<LineInput> items)
    {
        decimal subtotal = 0, discount = 0, tax = 0;
        var lines = new List<LineResult>();
        foreach (var it in items)
        {
            var gross = it.UnitPrice * it.Qty;
            var net = gross - it.Discount;
            // half-up per line (AwayFromZero == half-up because net ≥ 0), matching the TS
            var lineTax = Math.Round(net * it.TaxRate / 100m, 2, MidpointRounding.AwayFromZero);
            subtotal += gross;
            discount += it.Discount;
            tax += lineTax;
            lines.Add(new LineResult(lineTax, net + lineTax));
        }
        return (lines, new TotalsResult(subtotal, discount, tax, subtotal - discount + tax));
    }
}
