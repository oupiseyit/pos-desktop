using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

// Same cases as pos-system apps/api/src/totals.test.ts, so both apps agree to the cent.
public class TotalsTests
{
    static LineInput Line(decimal price, int qty, decimal discount = 0m, decimal taxRate = 0m) =>
        new(price, qty, discount, taxRate);

    [Fact]
    public void One_item_no_tax_no_discount()
    {
        var (_, t) = Totals.Compute([Line(2.25m, 3)]);
        Assert.Equal(new TotalsResult(6.75m, 0m, 0m, 6.75m), t);
    }

    [Fact]
    public void Tax_10pct_on_6_50_x2_minus_1()
    {
        var (lines, t) = Totals.Compute([Line(6.50m, 2, 1.00m, 10.00m)]);
        Assert.Equal(new TotalsResult(13.00m, 1.00m, 1.20m, 13.20m), t);
        Assert.Equal(new LineResult(1.20m, 13.20m), lines[0]);
    }

    [Fact]
    public void Rounds_tax_half_up_per_line_and_lines_sum_to_total()
    {
        // 0.99 × 7 % = 0.0693 → 0.07
        var (lines, t) = Totals.Compute([Line(0.33m, 3, 0m, 7.00m), Line(0.33m, 3, 0m, 7.00m)]);
        Assert.Equal(new LineResult(0.07m, 1.06m), lines[0]);
        Assert.Equal(2.12m, t.Total);
        Assert.Equal(t.Total, lines.Sum(l => l.LineTotal));
        // exact half: 0.50 × 1 % = 0.005 → 0.01 (banker's rounding would give 0.00)
        Assert.Equal(0.01m, Totals.Compute([Line(0.50m, 1, 0m, 1.00m)]).Totals.Tax);
    }

    [Fact]
    public void Multiple_lines_different_rates_tax_is_sum_of_line_taxes()
    {
        var (lines, t) = Totals.Compute([Line(10.00m, 1, 0m, 10.00m), Line(5.00m, 2), Line(3.33m, 1, 0m, 7.00m)]);
        Assert.Equal([1.00m, 0.00m, 0.23m], lines.Select(l => l.Tax));
        Assert.Equal(new TotalsResult(23.33m, 0m, 1.23m, 24.56m), t);
    }

    [Fact]
    public void Discount_equal_to_line_amount_gives_zero()
    {
        var (_, t) = Totals.Compute([Line(4.00m, 2, 8.00m, 10.00m)]);
        Assert.Equal(new TotalsResult(8.00m, 8.00m, 0m, 0m), t);
    }

    [Fact]
    public void Empty_cart_is_all_zero()
    {
        Assert.Equal(new TotalsResult(0m, 0m, 0m, 0m), Totals.Compute([]).Totals);
    }
}
