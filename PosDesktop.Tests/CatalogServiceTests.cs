using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class CatalogServiceTests : TestDb
{
    readonly CatalogService _manager;

    public CatalogServiceTests() => _manager = new CatalogService(Db, AddUser(Role.Manager));

    static ProductInput Water(string sku = "WAT-500", string? barcode = "8850999220017") =>
        new(sku, barcode, "Water 500ml", null, 0.50m, 0.20m, 10.00m, 10, true);

    static string Error(Action act) => Assert.Throws<ValidationException>(act).Message;

    [Fact]
    public void Creates_and_updates_a_product_without_touching_stock()
    {
        var p = _manager.SaveProduct(null, Water());
        Db.Products.Find(p.Id)!.StockQty = 7; // stock is owned by inventory
        Db.SaveChanges();

        _manager.SaveProduct(p.Id, Water() with { Name = " Still water ", Price = 0.60m });
        using var fresh = Reopen();
        var saved = fresh.Products.Single();
        Assert.Equal(("Still water", 0.60m, 7), (saved.Name, saved.Price, saved.StockQty));
    }

    [Fact]
    public void Rejects_invalid_fields()
    {
        Assert.Equal("SKU is required", Error(() => _manager.SaveProduct(null, Water(sku: "  "))));
        Assert.Equal("Price: at most 2 decimals", Error(() => _manager.SaveProduct(null, Water() with { Price = 1.234m })));
        Assert.Equal("Tax rate: must be 0–100", Error(() => _manager.SaveProduct(null, Water() with { TaxRate = 100.01m })));
        Assert.Equal("Cost: must be 0–999999.99", Error(() => _manager.SaveProduct(null, Water() with { Cost = -1m })));
        Assert.Equal("Unknown category", Error(() => _manager.SaveProduct(null, Water() with { CategoryId = Guid.NewGuid() })));
    }

    [Fact]
    public void Duplicate_sku_or_barcode_names_the_other_product()
    {
        _manager.SaveProduct(null, Water());
        Assert.Equal("SKU already used by Water 500ml", Error(() => _manager.SaveProduct(null, Water(barcode: null))));
        Assert.Equal("Barcode already used by Water 500ml", Error(() => _manager.SaveProduct(null, Water(sku: "OTHER"))));
    }

    [Fact]
    public void Blank_barcodes_are_stored_as_null_and_never_collide()
    {
        _manager.SaveProduct(null, Water("A", "  "));
        _manager.SaveProduct(null, Water("B", ""));
        Assert.All(Db.Products.ToList(), p => Assert.Null(p.Barcode));
    }

    [Fact]
    public void Search_matches_name_sku_or_barcode_case_insensitively_and_filters_active()
    {
        _manager.SaveProduct(null, Water());
        _manager.SaveProduct(null, new ProductInput("CHP-001", null, "Potato chips", null, 1.20m, 0, 0, 0, Active: false));
        Assert.Single(_manager.Products("WATER"));
        Assert.Single(_manager.Products("wat-5"));
        Assert.Single(_manager.Products("99922"));
        Assert.Empty(_manager.Products("chips"));
        Assert.Single(_manager.Products("chips", active: ActiveFilter.Inactive));
        Assert.Equal(2, _manager.Products(active: ActiveFilter.All).Count);
    }

    [Fact]
    public void Categories_add_rename_and_delete_only_when_unused()
    {
        var drinks = _manager.AddCategory("Drinks");
        var spare = _manager.AddCategory("Seasonal");
        Assert.Equal("A category named drinks already exists", Error(() => _manager.AddCategory("drinks")));
        Assert.Equal("A category named Drinks already exists", Error(() => _manager.RenameCategory(spare.Id, "Drinks")));

        _manager.SaveProduct(null, Water() with { CategoryId = drinks.Id });
        Assert.Equal([("Drinks", 1), ("Seasonal", 0)], _manager.Categories().Select(c => (c.Name, c.ProductCount)));
        Assert.Equal("Category is used by products", Error(() => _manager.DeleteCategory(drinks.Id)));

        _manager.RenameCategory(spare.Id, "Holiday");
        _manager.DeleteCategory(spare.Id);
        Assert.Equal(["Drinks"], _manager.Categories().Select(c => c.Name));
    }

    [Fact]
    public void Settings_are_admin_only_and_validated()
    {
        var input = new Setting { ShopName = "Corner Shop", Currency = "khr", DeviceCode = "PC2" };
        Assert.Throws<UnauthorizedAccessException>(() => _manager.SaveSettings(input));

        var admin = new CatalogService(Db, AddUser(Role.Admin));
        Assert.Equal("Currency must be a 3-letter code", Error(() => admin.SaveSettings(new Setting { Currency = "RIEL" })));
        Assert.Equal("Shop name is required", Error(() => admin.SaveSettings(new Setting { ShopName = " " })));
        admin.SaveSettings(input);
        Assert.Equal(("Corner Shop", "KHR", "PC2"), (admin.Settings().ShopName, admin.Settings().Currency, admin.Settings().DeviceCode));
    }

    [Fact]
    public void Cashier_cannot_change_the_catalog()
    {
        var cashier = new CatalogService(Db, AddUser(Role.Cashier));
        Assert.Throws<UnauthorizedAccessException>(() => cashier.SaveProduct(null, Water()));
        Assert.Throws<UnauthorizedAccessException>(() => cashier.AddCategory("X"));
        Assert.NotNull(cashier.Products()); // reading is fine (the POS needs it)
    }

    [Fact]
    public void Parses_money_and_qty_typed_in_the_ui()
    {
        Assert.Equal(6.5m, Input.ParseMoney("Price", " 6.5 "));
        Assert.Equal("Price: enter an amount like 6.50", Error(() => Input.ParseMoney("Price", "6,50")));
        Assert.Equal("Price: enter an amount like 6.50", Error(() => Input.ParseMoney("Price", "-1")));
        Assert.Equal(10, Input.ParseQty("Reorder level", "10"));
        Assert.Equal("Reorder level: enter a whole number", Error(() => Input.ParseQty("Reorder level", "1.5")));
    }
}
