using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Tests;

public sealed class DbTests : IDisposable
{
    readonly string _path = Path.Combine(Path.GetTempPath(), $"pos-test-{Guid.NewGuid()}.db");
    readonly PosDb _db;

    public DbTests() => _db = PosDb.Open(_path);

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    User SeedAll()
    {
        var owner = Seed.EnsureOwner(_db, " Owner@Shop.com ", "change-me");
        Seed.AddDevData(_db, owner, "change-me");
        return owner;
    }

    [Fact]
    public void Seed_creates_expected_data_and_is_idempotent()
    {
        SeedAll();
        SeedAll(); // second run adds nothing
        Assert.Equal(3, _db.Users.Count());
        Assert.Equal(2, _db.Categories.Count());
        Assert.Equal(10, _db.Products.Count());
        Assert.Equal(3, _db.Customers.Count());
        Assert.Single(_db.Settings);
        Assert.Equal("owner@shop.com", _db.Users.Single(u => u.Role == Role.Admin).Email);
    }

    [Fact]
    public void Every_product_stock_equals_sum_of_its_movements()
    {
        SeedAll();
        var sums = _db.StockMovements.GroupBy(m => m.ProductId).ToDictionary(g => g.Key, g => g.Sum(m => m.QtyChange));
        Assert.All(_db.Products.ToList(), p => Assert.Equal(p.StockQty, sums[p.Id]));
    }

    [Fact]
    public void Passwords_and_pins_are_hashed()
    {
        SeedAll();
        var cashier = _db.Users.Single(u => u.Role == Role.Cashier);
        Assert.NotEqual("change-me", cashier.PasswordHash);
        Assert.True(BCrypt.Net.BCrypt.Verify("change-me", cashier.PasswordHash));
        Assert.True(BCrypt.Net.BCrypt.Verify(Seed.DevPin, cashier.PinHash));
    }

    [Fact]
    public void Money_round_trips_exactly_and_sums_and_sorts_in_sql()
    {
        SeedAll();
        using var fresh = PosDb.Open(_path); // new context: values come from disk, not the change tracker
        Assert.Equal(0.90m, fresh.Products.Single(p => p.Sku == "DRK-002").Price);
        // Reports (step 9) need SUM and ORDER BY on decimal columns stored as TEXT
        Assert.Equal(10.50m, fresh.Products.Sum(p => p.Price));
        Assert.Equal("SNK-004", fresh.Products.OrderByDescending(p => p.Price).First().Sku);
        Assert.Equal(4, fresh.Products.Count(p => p.Price >= 1.20m));
    }

    [Fact]
    public void Timestamps_are_set_on_insert_and_update()
    {
        var owner = Seed.EnsureOwner(_db, "owner@shop.com", "change-me");
        Assert.NotEqual(default, owner.CreatedAt);
        var created = owner.UpdatedAt;
        owner.Name = "Boss";
        _db.SaveChanges();
        Assert.True(owner.UpdatedAt > created);
    }

    [Fact]
    public void Duplicate_sku_is_rejected_by_the_database()
    {
        _db.Products.Add(new Product { Sku = "X-1", Name = "A" });
        _db.SaveChanges();
        _db.Products.Add(new Product { Sku = "X-1", Name = "B" });
        Assert.Throws<DbUpdateException>(() => _db.SaveChanges());
    }
}
