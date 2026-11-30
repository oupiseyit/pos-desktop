using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>Values from the product form. Stock is deliberately absent: it changes only through inventory.</summary>
public sealed record ProductInput(
    string Sku, string? Barcode, string Name, Guid? CategoryId,
    decimal Price, decimal Cost, decimal TaxRate, int ReorderLevel, bool Active);

public sealed record CategoryRow(Guid Id, string Name, int ProductCount);

public enum ActiveFilter { Active, Inactive, All }

/// <summary>Products (B3), categories (B4) and settings (B10). Port of pos-system routes/products, categories, settings.</summary>
public sealed partial class CatalogService(PosDb db, User actor)
{
    [GeneratedRegex("^[A-Z]{3}$")] private static partial Regex CurrencyFormat();

    void Require(Role min)
    {
        if (actor.Role < min) throw new UnauthorizedAccessException($"{min} role required");
    }

    // ---------- Products ----------

    public List<Product> Products(string? search = null, Guid? categoryId = null, ActiveFilter active = ActiveFilter.Active)
    {
        var q = db.Products.Include(p => p.Category).AsQueryable();
        if (categoryId is { } cid) q = q.Where(p => p.CategoryId == cid);
        if (active != ActiveFilter.All) q = q.Where(p => p.Active == (active == ActiveFilter.Active));
        if (!string.IsNullOrWhiteSpace(search))
        {
            // SQLite LIKE is case-insensitive for ASCII, like the web's `mode: 'insensitive'`
            var like = $"%{search.Trim()}%";
            q = q.Where(p => EF.Functions.Like(p.Name, like) || EF.Functions.Like(p.Sku, like) || EF.Functions.Like(p.Barcode, like));
        }
        return q.OrderBy(p => p.Name).ThenBy(p => p.Id).ToList();
    }

    /// <summary>
    /// Scanner/search Enter: an exact barcode or SKU wins, else the only match. Returns the product, or null
    /// with how many products matched (0 = "Not found", more = "pick one").
    /// </summary>
    public (Product? Hit, int Matches) FindForScan(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return (null, 0);
        var matches = Products(text);
        var hit = matches.FirstOrDefault(p => p.Barcode == text || string.Equals(p.Sku, text, StringComparison.OrdinalIgnoreCase))
                  ?? (matches.Count == 1 ? matches[0] : null);
        return (hit, matches.Count);
    }

    /// <summary>Creates (id null) or updates a product.</summary>
    public Product SaveProduct(Guid? id, ProductInput input)
    {
        Require(Role.Manager);
        var sku = Input.Required("SKU", input.Sku, 64);
        var barcode = Input.Optional("Barcode", input.Barcode, 64);
        var name = Input.Required("Name", input.Name, 200);
        var price = Input.Money("Price", input.Price);
        var cost = Input.Money("Cost", input.Cost);
        var taxRate = Input.Rate("Tax rate", input.TaxRate);
        var reorder = Input.Qty("Reorder level", input.ReorderLevel);
        if (input.CategoryId is { } cid && db.Categories.Find(cid) is null) throw new ValidationException("Unknown category");

        // Friendly duplicate messages ("Already used by Water 500ml") before the unique index would throw
        if (db.Products.FirstOrDefault(p => p.Sku == sku && p.Id != id) is { } bySku)
            throw new ValidationException($"SKU already used by {bySku.Name}");
        if (barcode is not null && db.Products.FirstOrDefault(p => p.Barcode == barcode && p.Id != id) is { } byBarcode)
            throw new ValidationException($"Barcode already used by {byBarcode.Name}");

        Product product;
        if (id is { } existing)
            product = db.Products.Find(existing) ?? throw new ValidationException("Product not found");
        else
            db.Products.Add(product = new Product { Sku = sku, Name = name });

        product.Sku = sku;
        product.Barcode = barcode;
        product.Name = name;
        product.CategoryId = input.CategoryId;
        product.Price = price;
        product.Cost = cost;
        product.TaxRate = taxRate;
        product.ReorderLevel = reorder;
        product.Active = input.Active;
        db.SaveChanges();
        return product;
    }

    // ---------- Categories ----------

    public List<CategoryRow> Categories() =>
        db.Categories.OrderBy(c => c.Name).Select(c => new CategoryRow(c.Id, c.Name, c.Products.Count)).ToList();

    public Category AddCategory(string name)
    {
        Require(Role.Manager);
        var category = new Category { Name = UniqueCategoryName(name, null) };
        db.Categories.Add(category);
        db.SaveChanges();
        return category;
    }

    public void RenameCategory(Guid id, string name)
    {
        Require(Role.Manager);
        var category = db.Categories.Find(id) ?? throw new ValidationException("Category not found");
        category.Name = UniqueCategoryName(name, id);
        db.SaveChanges();
    }

    public void DeleteCategory(Guid id)
    {
        Require(Role.Manager);
        var category = db.Categories.Find(id) ?? throw new ValidationException("Category not found");
        if (db.Products.Any(p => p.CategoryId == id)) throw new ValidationException("Category is used by products");
        db.Categories.Remove(category);
        db.SaveChanges();
    }

    string UniqueCategoryName(string name, Guid? exceptId)
    {
        var n = Input.Required("Name", name, 100);
        var lower = n.ToLowerInvariant();
        if (db.Categories.Any(c => c.Name.ToLower() == lower && c.Id != exceptId))
            throw new ValidationException($"A category named {n} already exists");
        return n;
    }

    // ---------- Settings ----------

    public Setting Settings() => db.Settings.Find(1) ?? new Setting();

    public Setting SaveSettings(Setting input)
    {
        Require(Role.Admin);
        var s = db.Settings.Find(1);
        if (s is null) db.Settings.Add(s = new Setting());
        s.ShopName = Input.Required("Shop name", input.ShopName, 500);
        s.Address = Input.Optional("Address", input.Address) ?? "";
        s.Phone = Input.Optional("Phone", input.Phone) ?? "";
        s.TaxId = Input.Optional("Tax id", input.TaxId) ?? "";
        s.ReceiptFooter = Input.Optional("Footer", input.ReceiptFooter) ?? "";
        var currency = input.Currency.Trim().ToUpperInvariant();
        if (!CurrencyFormat().IsMatch(currency)) throw new ValidationException("Currency must be a 3-letter code");
        s.Currency = currency;
        s.DeviceCode = Input.Required("Till code", input.DeviceCode, 20);
        db.SaveChanges();
        return s;
    }
}
