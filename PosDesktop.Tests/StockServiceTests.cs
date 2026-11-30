using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class StockServiceTests : TestDb
{
    readonly User _manager;
    readonly StockService _stock;
    readonly Product _coffee, _chips;

    public StockServiceTests()
    {
        _manager = AddUser(Role.Manager);
        _stock = new StockService(Db, _manager);
        Db.Products.AddRange(
            _coffee = new Product { Sku = "COF-250", Barcode = "885001", Name = "Coffee beans 250g", Price = 6.50m, Cost = 4.10m, StockQty = 4, ReorderLevel = 5 },
            _chips = new Product { Sku = "CHP-001", Barcode = "885002", Name = "Potato chips", Price = 1.20m, Cost = 0.55m, StockQty = -3, ReorderLevel = 10 });
        Db.SaveChanges();
    }

    static string Error(Action act) => Assert.Throws<ValidationException>(act).Message;

    [Fact]
    public void Receive_adds_stock_records_movements_and_updates_cost()
    {
        var changes = _stock.Receive(" Delivery, invoice 8812 ", [new(_coffee.Id, 24, 4.05m), new(_chips.Id, 48)]);
        Assert.Equal([new StockChange("COF-250", "Coffee beans 250g", 4, 28), new StockChange("CHP-001", "Potato chips", -3, 45)], changes);

        using var fresh = Reopen();
        Assert.Equal((28, 4.05m), (fresh.Products.Find(_coffee.Id)!.StockQty, fresh.Products.Find(_coffee.Id)!.Cost));
        Assert.Equal(0.55m, fresh.Products.Find(_chips.Id)!.Cost); // no new cost given: unchanged
        var moves = fresh.StockMovements.OrderBy(m => m.QtyChange).ToList();
        Assert.Equal([24, 48], moves.Select(m => m.QtyChange));
        Assert.All(moves, m => Assert.Equal((StockReason.Receive, _manager.Id, "Delivery, invoice 8812"), (m.Reason, m.UserId, m.Note)));
    }

    [Fact]
    public void Receive_rejects_bad_input_and_writes_nothing()
    {
        Assert.Equal("Add at least one product", Error(() => _stock.Receive(null, [])));
        Assert.Equal("Qty must be at least 1", Error(() => _stock.Receive(null, [new(_coffee.Id, 0)])));
        Assert.Equal("New cost: at most 2 decimals", Error(() => _stock.Receive(null, [new(_coffee.Id, 1, 1.005m)])));
        Assert.Equal("A product no longer exists", Error(() => _stock.Receive(null, [new(_coffee.Id, 1), new(Guid.NewGuid(), 1)])));
        Assert.Empty(Db.StockMovements);
        Assert.Equal(4, Db.Products.Find(_coffee.Id)!.StockQty);
    }

    [Fact]
    public void Count_records_the_difference_as_an_adjustment_with_a_note()
    {
        Assert.Equal("Note is required", Error(() => _stock.Count(_coffee.Id, 2, " ")));
        var change = _stock.Count(_coffee.Id, 2, "Shelf count");
        Assert.Equal(new StockChange("COF-250", "Coffee beans 250g", 4, 2), change);
        var m = Db.StockMovements.Single();
        Assert.Equal((-2, StockReason.Adjust, "Shelf count"), (m.QtyChange, m.Reason, m.Note));

        Assert.Null(_stock.Count(_coffee.Id, 2, "Same again")); // no change, no movement
        Assert.Single(Db.StockMovements);
    }

    [Fact]
    public void Stock_always_equals_the_sum_of_movements_after_mixed_operations()
    {
        // start from movement-backed stock
        Db.Products.Find(_coffee.Id)!.StockQty = 0;
        Db.Products.Find(_chips.Id)!.StockQty = 0;
        Db.SaveChanges();
        _stock.Receive(null, [new(_coffee.Id, 10), new(_chips.Id, 5)]);
        _stock.Count(_coffee.Id, 7, "count");
        var cart = new Cart();
        cart.Add(Db.Products.Find(_chips.Id)!);
        new SaleService(Db).Complete(_manager, cart.Lines, null, [new(PaymentMethod.Card, 1.20m)]);

        foreach (var p in Db.Products.ToList())
            Assert.Equal(p.StockQty, Db.StockMovements.Where(m => m.ProductId == p.Id).Sum(m => m.QtyChange));
    }

    [Fact]
    public void Movements_filter_by_product_reason_and_local_day()
    {
        _stock.Receive("in", [new(_coffee.Id, 5)]);
        _stock.Count(_chips.Id, 0, "count");
        var old = Db.StockMovements.Single(m => m.Reason == StockReason.Adjust);
        old.CreatedAt = DateTime.UtcNow.AddDays(-3);
        Db.SaveChanges();

        Assert.Equal(2, _stock.Movements().Count);
        Assert.Equal(["Coffee beans 250g"], _stock.Movements("cof").Select(m => m.Product));
        Assert.Equal([StockReason.Adjust], _stock.Movements(reason: StockReason.Adjust).Select(m => m.Reason));
        var today = LocalDays.Today;
        Assert.Equal([StockReason.Receive], _stock.Movements(from: today, to: today).Select(m => m.Reason));
        Assert.Equal(_manager.Name, _stock.Movements()[0].User);
    }

    [Fact]
    public void Low_stock_lists_active_products_at_or_below_reorder_negative_first()
    {
        Db.Products.Add(new Product { Sku = "OLD", Name = "Discontinued", StockQty = -9, ReorderLevel = 1, Active = false });
        Db.Products.Add(new Product { Sku = "OK", Name = "Plenty", StockQty = 50, ReorderLevel = 10 });
        Db.SaveChanges();
        Assert.Equal(["CHP-001", "COF-250"], _stock.LowStock().Select(p => p.Sku));
    }

    [Fact]
    public void Cashier_cannot_change_stock()
    {
        var cashier = new StockService(Db, AddUser(Role.Cashier));
        Assert.Throws<UnauthorizedAccessException>(() => cashier.Receive(null, [new(_coffee.Id, 1)]));
        Assert.Throws<UnauthorizedAccessException>(() => cashier.Count(_coffee.Id, 1, "x"));
    }

    [Fact]
    public void Find_for_scan_prefers_exact_barcode_or_sku_then_a_single_match()
    {
        var catalog = new CatalogService(Db, _manager);
        Db.Products.Add(new Product { Sku = "COF-500", Name = "Coffee beans 500g", Price = 12m });
        Db.SaveChanges();
        Assert.Equal("COF-250", catalog.FindForScan("885001").Hit?.Sku);
        Assert.Equal("COF-250", catalog.FindForScan("cof-250").Hit?.Sku); // exact SKU though "cof" matches two
        Assert.Equal("CHP-001", catalog.FindForScan("chips").Hit?.Sku);    // only match
        Assert.Equal((null, 2), catalog.FindForScan("coffee"));            // ambiguous
        Assert.Equal((null, 0), catalog.FindForScan("nope"));
    }
}
