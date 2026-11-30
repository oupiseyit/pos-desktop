using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PosDesktop.Core.Data;

public class PosDb(DbContextOptions<PosDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Setting> Settings => Set<Setting>();

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PosDesktop", "pos.db");

    /// <summary>Opens (creating if needed) the database file and applies pending migrations.</summary>
    public static PosDb Open(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var db = new PosDb(new DbContextOptionsBuilder<PosDb>().UseSqlite($"Data Source={path}").Options);
        db.Database.Migrate();
        return db;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        // Enums as text (readable in a DB browser); decimals stay TEXT (SQLite default), never REAL
        b.Properties<Enum>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<User>().HasIndex(u => u.Email).IsUnique();
        m.Entity<Category>().HasIndex(c => c.Name).IsUnique();

        m.Entity<Product>(e =>
        {
            e.HasIndex(p => p.Sku).IsUnique();
            e.HasIndex(p => p.Barcode).IsUnique(); // SQLite allows many NULLs under UNIQUE
            e.HasIndex(p => p.Name);
            e.HasOne(p => p.Category).WithMany(c => c.Products).OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<StockMovement>(e =>
        {
            e.HasIndex(s => new { s.ProductId, s.CreatedAt });
            e.HasOne(s => s.Product).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.User).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.Sale).WithMany().OnDelete(DeleteBehavior.Restrict);
        });

        m.Entity<Customer>().HasIndex(c => c.Phone).IsUnique();

        m.Entity<Sale>(e =>
        {
            e.HasIndex(s => s.ReceiptNo).IsUnique();
            e.HasIndex(s => s.CreatedAt);
            e.HasIndex(s => new { s.CashierId, s.CreatedAt });
            e.HasOne(s => s.Cashier).WithMany().HasForeignKey(s => s.CashierId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.VoidedBy).WithMany().HasForeignKey(s => s.VoidedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.Customer).WithMany().OnDelete(DeleteBehavior.Restrict);
            e.HasMany(s => s.Items).WithOne().HasForeignKey(i => i.SaleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(s => s.Payments).WithOne().HasForeignKey(p => p.SaleId).OnDelete(DeleteBehavior.Cascade);
        });

        m.Entity<SaleItem>().HasOne(i => i.Product).WithMany().OnDelete(DeleteBehavior.Restrict);

        m.Entity<Setting>().Property(s => s.Id).ValueGeneratedNever();
    }

    // Replaces Prisma's @default(now()) / @updatedAt
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        var now = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.State == EntityState.Added && e.Metadata.FindProperty("CreatedAt") is not null
                && (DateTime)e.Property("CreatedAt").CurrentValue! == default)
                e.Property("CreatedAt").CurrentValue = now;
            if (e.State is EntityState.Added or EntityState.Modified && e.Metadata.FindProperty("UpdatedAt") is not null)
                e.Property("UpdatedAt").CurrentValue = now;
        }
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }
}

// Used only by `dotnet ef migrations add`
public class PosDbDesignFactory : IDesignTimeDbContextFactory<PosDb>
{
    public PosDb CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<PosDb>().UseSqlite("Data Source=design.db").Options);
}
