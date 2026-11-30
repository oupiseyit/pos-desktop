using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

// Mirrors pos-system apps/pos/src/cart.test.ts behaviour.
public class CartTests
{
    static Product P(decimal price, decimal tax = 0m, string name = "Item") =>
        new() { Id = Guid.NewGuid(), Sku = name, Name = name, Price = price, TaxRate = tax };

    [Fact]
    public void Adding_the_same_product_increments_its_line()
    {
        var cart = new Cart();
        var water = P(0.50m);
        cart.Add(water);
        cart.Add(water);
        cart.Add(P(1.00m));
        Assert.Equal([2, 1], cart.Lines.Select(l => l.Qty));
        Assert.Equal(2.00m, cart.Totals.Total);
    }

    [Fact]
    public void Qty_below_one_removes_and_lower_qty_clamps_the_discount()
    {
        var cart = new Cart();
        var p = P(4.00m);
        cart.Add(p);
        cart.SetQty(p.Id, 3);
        Assert.Null(cart.SetDiscount(p.Id, "10.00"));
        cart.SetQty(p.Id, 2); // line is now 8.00
        Assert.Equal(8.00m, cart.Lines[0].Discount);
        cart.SetQty(p.Id, 0);
        Assert.True(cart.IsEmpty);
    }

    [Theory]
    [InlineData("1.00", 1.00)]
    [InlineData("10%", 1.30)]   // 13.00 × 10 %
    [InlineData("12.5%", 1.63)] // 1.625 → half-up
    [InlineData(" 0 ", 0)]
    [InlineData("", 0)]
    [InlineData("100%", 13.00)]
    public void Parses_amount_or_percent_discounts(string input, double expected) =>
        Assert.Equal((decimal)expected, Cart.ParseDiscount(13.00m, input));

    [Theory]
    [InlineData("13.01")] // more than the line
    [InlineData("101%")]
    [InlineData("-1")]
    [InlineData("1.234")]
    [InlineData("abc")]
    public void Rejects_bad_discounts(string input) => Assert.Null(Cart.ParseDiscount(13.00m, input));

    [Fact]
    public void Cart_totals_go_through_Totals()
    {
        var cart = new Cart();
        var coffee = P(6.50m, 10m);
        cart.Add(coffee);
        cart.SetQty(coffee.Id, 2);
        cart.SetDiscount(coffee.Id, "1.00");
        Assert.Equal(new TotalsResult(13.00m, 1.00m, 1.20m, 13.20m), cart.Totals);
    }

    [Fact]
    public void Clear_empties_lines_and_customer()
    {
        var cart = new Cart { CustomerId = Guid.NewGuid(), CustomerName = "Dara" };
        cart.Add(P(1m));
        cart.Clear();
        Assert.True(cart.IsEmpty);
        Assert.Null(cart.CustomerId);
    }
}

public class PayStateTests
{
    static readonly List<PaymentInput> None = [];

    [Fact]
    public void Cash_at_or_above_due_gives_change_and_can_complete()
    {
        var s = PayState.Of(16.50m, None, PaymentMethod.Cash, "20");
        Assert.True(s.CanComplete);
        Assert.Equal(3.50m, s.Change);
        Assert.Equal(new PaymentInput(PaymentMethod.Cash, 16.50m, 20m), s.Final);
    }

    [Fact]
    public void Cash_below_due_cannot_complete_but_can_be_added_as_part_payment()
    {
        var s = PayState.Of(16.50m, None, PaymentMethod.Cash, "10");
        Assert.False(s.CanComplete);
        Assert.True(s.CanAdd);
        Assert.StartsWith("Less than the 16.50 remaining", s.Error);
    }

    [Fact]
    public void Card_must_match_the_remaining_exactly()
    {
        Assert.True(PayState.Of(16.50m, None, PaymentMethod.Card, "16.50").CanComplete);
        Assert.Equal("Can't be more than the 16.50 remaining", PayState.Of(16.50m, None, PaymentMethod.Card, "17").Error);
    }

    [Fact]
    public void Split_payment_counts_what_was_already_paid()
    {
        List<PaymentInput> paid = [new(PaymentMethod.Cash, 10m, 10m)];
        var s = PayState.Of(16.50m, paid, PaymentMethod.Card, "6.50");
        Assert.Equal((10m, 6.50m), (s.Paid, s.Remaining));
        Assert.True(s.CanComplete);
    }

    [Fact]
    public void Rejects_garbage_and_huge_amounts()
    {
        Assert.Equal("Enter an amount like 12.50", PayState.Of(5m, None, PaymentMethod.Cash, "12,50").Error);
        Assert.StartsWith("That amount is too large", PayState.Of(5m, None, PaymentMethod.Cash, "8850999220017").Error);
    }

    [Fact]
    public void Quick_cash_offers_exact_next_unit_and_notes()
    {
        Assert.Equal([16.50m, 17m, 20m, 50m, 100m], PayState.QuickCash(16.50m));
        Assert.Equal([5m, 10m, 20m, 50m, 100m], PayState.QuickCash(5m));
    }
}
