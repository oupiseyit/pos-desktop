namespace PosDesktop.Core.Data;

/// <summary>Port of pos-system apps/api/src/seed.ts. Idempotent: safe to run again.</summary>
public static class Seed
{
    public const string DevPin = "1234";

    static string Hash(string s) => BCrypt.Net.BCrypt.HashPassword(s, 12);

    /// <summary>Always: the Setting row and the owner (Admin). The first-run screen supplies the credentials.</summary>
    public static User EnsureOwner(PosDb db, string email, string password)
    {
        email = email.Trim().ToLowerInvariant();
        if (db.Settings.Find(1) is null) db.Settings.Add(new Setting());
        var owner = db.Users.SingleOrDefault(u => u.Email == email);
        if (owner is null)
        {
            owner = new User { Name = "Owner", Email = email, PasswordHash = Hash(password), Role = Role.Admin };
            db.Users.Add(owner);
        }
        db.SaveChanges();
        return owner;
    }

    /// <summary>Dev/demo only: manager + cashier (PIN 1234, owner's password), 2 categories, 10 products, 3 customers.</summary>
    public static void AddDevData(PosDb db, User owner, string password)
    {
        // ponytail: dev staff share the owner's password, same as the web seed
        var pinHash = Hash(DevPin);
        foreach (var (name, role) in new[] { ("Manager", Role.Manager), ("Cashier", Role.Cashier) })
        {
            var email = $"{role.ToString().ToLowerInvariant()}@shop.local";
            if (!db.Users.Any(u => u.Email == email))
                db.Users.Add(new User { Name = name, Email = email, PasswordHash = Hash(password), PinHash = pinHash, Role = role });
        }

        Category Cat(string name) =>
            db.Categories.Local.SingleOrDefault(c => c.Name == name) ?? db.Categories.SingleOrDefault(c => c.Name == name)
            ?? db.Categories.Add(new Category { Name = name }).Entity;
        var drinks = Cat("Drinks");
        var snacks = Cat("Snacks");

        (string Sku, string Barcode, string Name, Category Cat, decimal Price, decimal Cost, decimal Tax, int Stock)[] products =
        [
            ("DRK-001", "8850999320014", "Water 500ml", drinks, 0.50m, 0.20m, 10.00m, 120),
            ("DRK-002", "8851959132012", "Cola 330ml", drinks, 0.90m, 0.45m, 10.00m, 96),
            ("DRK-003", "8850250011106", "Iced Coffee 250ml", drinks, 1.25m, 0.60m, 10.00m, 48),
            ("DRK-004", "8851028002109", "Green Tea 500ml", drinks, 1.00m, 0.50m, 10.00m, 60),
            ("DRK-005", "8858998581016", "Energy Drink 250ml", drinks, 1.50m, 0.80m, 10.00m, 36),
            ("SNK-001", "8850718801015", "Potato Chips 50g", snacks, 1.20m, 0.55m, 10.00m, 40),
            ("SNK-002", "8850157400019", "Chocolate Bar", snacks, 1.00m, 0.45m, 10.00m, 50),
            ("SNK-003", "8851123212021", "Peanuts 100g", snacks, 0.80m, 0.35m, 10.00m, 30),
            ("SNK-004", "8850329113014", "Cookies 120g", snacks, 1.75m, 0.90m, 10.00m, 25),
            ("SNK-005", "8852052110018", "Instant Noodles", snacks, 0.60m, 0.25m, 0.00m, 3),
        ];
        foreach (var p in products)
        {
            if (db.Products.Any(x => x.Sku == p.Sku)) continue;
            // Invariant: stockQty changes only alongside a StockMovement
            var product = new Product
            {
                Sku = p.Sku, Barcode = p.Barcode, Name = p.Name, Category = p.Cat,
                Price = p.Price, Cost = p.Cost, TaxRate = p.Tax, StockQty = p.Stock, ReorderLevel = 10,
            };
            db.Products.Add(product);
            db.StockMovements.Add(new StockMovement
            {
                Product = product, QtyChange = p.Stock, Reason = StockReason.Receive, UserId = owner.Id, Note = "Opening stock (seed)",
            });
        }

        foreach (var (name, phone, email) in new (string, string?, string?)[]
        {
            ("Sokha Chan", "+85512345678", "sokha@example.com"),
            ("Dara Kim", "+85598765432", null),
            ("Maly Sok", null, "maly@example.com"),
        })
        {
            if (!db.Customers.Any(c => c.Name == name))
                db.Customers.Add(new Customer { Name = name, Phone = phone, Email = email });
        }

        db.SaveChanges();
    }
}
