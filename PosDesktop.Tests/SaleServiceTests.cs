using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class SaleServiceTests : TestDb
{
    readonly SaleService _sales;
    readonly User _cashier;
    readonly Product _coffee, _water;

    public SaleServiceTests()
    {
        _sales = new SaleService(Db);
        _cashier = AddUser(Role.Cashier);
        Db.Settings.Add(new Setting { DeviceCode = "PC1" });
        Db.Products.AddRange(
            _coffee = new Product { Sku = "COF", Name = "Coffee beans 250g", Price = 6.50m, TaxRate = 10m, StockQty = 4 },
            _water = new Product { Sku = "WAT", Name = "Water 500ml", Price = 0.50m, TaxRate = 0m, StockQty = 1 });
        Db.SaveChanges();
    }

    Cart Cart()
    {
        var cart = new Cart();
        cart.Add(_coffee);
        cart.SetQty(_coffee.Id, 2);
        cart.SetDiscount(_coffee.Id, "1.00");
        cart.Add(_water);
        cart.SetQty(_water.Id, 6);
        return cart; // 13.00 - 1.00 + 1.20 tax + 3.00 = 16.20
    }

    static string Error(Action act) => Assert.Throws<ValidationException>(act).Message;

    [Fact]
    public void Complete_writes_sale_items_payments_stock_and_movements()
    {
        var cart = Cart();
        Assert.Equal(16.20m, cart.Totals.Total);
        var sale = _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Cash, 16.20m, 20m)]);

        using var fresh = Reopen();
        var saved = fresh.Sales.Single();
        Assert.Equal(("PC1-000001", 16.00m, 1.00m, 1.20m, 16.20m), (saved.ReceiptNo, saved.Subtotal, saved.Discount, saved.Tax, saved.Total));
        Assert.Equal(2, fresh.SaleItems.Count(i => i.SaleId == sale.Id));
        Assert.Equal(13.20m, fresh.SaleItems.Single(i => i.ProductId == _coffee.Id).LineTotal);
        Assert.Equal(20m, fresh.Payments.Single().Tendered);
        // stock may go negative: water had 1, sold 6
        Assert.Equal((2, -5), (fresh.Products.Find(_coffee.Id)!.StockQty, fresh.Products.Find(_water.Id)!.StockQty));
        Assert.Equal([-6, -2], fresh.StockMovements.Where(m => m.SaleId == sale.Id).Select(m => m.QtyChange).ToList().Order());
        Assert.All(fresh.StockMovements.ToList(), m => Assert.Equal(StockReason.Sale, m.Reason));
    }

    [Fact]
    public void Receipt_numbers_count_up_per_till()
    {
        Assert.Equal("PC1-000001", _sales.NextReceiptNo());
        var cart = new Cart();
        cart.Add(_water);
        _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Card, 0.50m)]);
        Assert.Equal("PC1-000002", _sales.NextReceiptNo());
        _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Card, 0.50m)]);
        Assert.Equal(["PC1-000001", "PC1-000002"], Db.Sales.OrderBy(s => s.ReceiptNo).Select(s => s.ReceiptNo));
    }

    [Fact]
    public void Split_payment_must_add_up_exactly()
    {
        var cart = Cart();
        Assert.Equal("Payments (16.00) must add up to the total (16.20)",
            Error(() => _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Cash, 10m, 10m), new(PaymentMethod.Card, 6m)])));
        _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Cash, 10m, 10m), new(PaymentMethod.Card, 6.20m, null, "1234")]);
        Assert.Equal(2, Db.Payments.Count());
    }

    [Fact]
    public void Rejects_bad_sales_and_writes_nothing()
    {
        Assert.Equal("The cart is empty", Error(() => _sales.Complete(_cashier, [], null, [new(PaymentMethod.Cash, 1m, 1m)])));
        var cart = Cart();
        Assert.Equal("Cash tendered is less than the amount",
            Error(() => _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Cash, 16.20m, 10m)])));
        Assert.Equal("Unknown customer", Error(() => _sales.Complete(_cashier, cart.Lines, Guid.NewGuid(), [new(PaymentMethod.Card, 16.20m)])));

        _water.Active = false;
        Db.SaveChanges();
        Assert.Equal("Water 500ml is no longer sold", Error(() => _sales.Complete(_cashier, cart.Lines, null, [new(PaymentMethod.Card, 16.20m)])));

        Assert.Empty(Db.Sales);
        Assert.Empty(Db.StockMovements);
        Assert.Equal(4, Db.Products.Find(_coffee.Id)!.StockQty);
    }

    [Fact]
    public void Customer_is_recorded_and_receipt_renders_within_80mm()
    {
        var customer = new CustomerService(Db).Create("Chan Dara", "012 345 678");
        var cart = Cart();
        var sale = _sales.Complete(_cashier, cart.Lines, customer.Id, [new(PaymentMethod.Cash, 16.20m, 20m)]);

        var lines = Receipt.Lines(_sales.Get(sale.Id), Db.Settings.Find(1)!);
        Assert.All(lines, l => Assert.True(l.Length <= Receipt.Width, $"too wide: '{l}'"));
        var text = string.Join('\n', lines);
        Assert.Contains("PC1-000001", text);
        Assert.Contains("Chan Dara", text);
        Assert.Contains("discount -1.00", text);
        Assert.Matches(@"TOTAL USD\s+16\.20", text);
        Assert.Matches(@"Change\s+3\.80", text);
        Assert.DoesNotContain("VOID", text);
    }
}

public sealed class CustomerServiceTests : TestDb
{
    [Fact]
    public void Create_needs_a_name_and_a_unique_phone_and_search_finds_it()
    {
        var customers = new CustomerService(Db);
        Assert.Equal("Name is required", Assert.Throws<ValidationException>(() => customers.Create(" ", null)).Message);
        customers.Create("Chan Dara", "012 345 678", "chan@mail.com");
        customers.Create("Srey Neang", null);
        customers.Create("Vuthy Kim", " "); // blank phone is null, no clash
        Assert.Equal("Phone already used by Chan Dara", Assert.Throws<ValidationException>(() => customers.Create("X", "012 345 678")).Message);

        Assert.Equal(["Chan Dara"], customers.Search("345").Select(c => c.Name));
        Assert.Equal(["Chan Dara"], customers.Search("CHAN@").Select(c => c.Name));
        Assert.Equal(3, customers.Search("").Count);
    }
}
