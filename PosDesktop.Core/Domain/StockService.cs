using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

public sealed record ReceiveLine(Guid ProductId, int Qty, decimal? NewCost = null);

/// <summary>Stock before → after for one product, so the UI can say "COF-250 4 → 28".</summary>
public sealed record StockChange(string Sku, string Name, int Before, int After);

public sealed record MovementRow(DateTime CreatedAt, string Product, StockReason Reason, int QtyChange, string User, string? ReceiptNo, string? Note);

/// <summary>Inventory (B5): receive, count, movements, low stock. Port of pos-system routes/inventory.ts.
/// Invariant: stockQty changes only alongside a StockMovement.</summary>
public sealed class StockService(PosDb db, User actor)
{
    void RequireManager()
    {
        if (actor.Role < Role.Manager) throw new UnauthorizedAccessException("Manager role required");
    }

    /// <summary>INV-1: one RECEIVE movement per line; a new cost updates the product.</summary>
    public List<StockChange> Receive(string? note, IReadOnlyList<ReceiveLine> lines)
    {
        RequireManager();
        if (lines.Count == 0) throw new ValidationException("Add at least one product");
        note = Input.Optional("Note", note);
        foreach (var l in lines)
        {
            if (l.Qty < 1) throw new ValidationException("Qty must be at least 1");
            Input.Qty("Qty", l.Qty);
            if (l.NewCost is { } cost) Input.Money("New cost", cost);
        }
        var ids = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id);
        if (products.Count != ids.Count) throw new ValidationException("A product no longer exists");

        var changes = new List<StockChange>();
        foreach (var l in lines)
        {
            var p = products[l.ProductId];
            var before = p.StockQty;
            p.StockQty += l.Qty;
            if (l.NewCost is { } cost) p.Cost = cost;
            db.StockMovements.Add(new StockMovement { ProductId = p.Id, QtyChange = l.Qty, Reason = StockReason.Receive, UserId = actor.Id, Note = note });
            changes.Add(new StockChange(p.Sku, p.Name, before, p.StockQty));
        }
        Save();
        return changes;
    }

    /// <summary>INV-2: set stock to the counted qty; records an ADJUST of the difference. Null when nothing changed.</summary>
    public StockChange? Count(Guid productId, int countedQty, string note)
    {
        RequireManager();
        Input.Qty("Counted qty", countedQty);
        note = Input.Required("Note", note, 500);
        var p = db.Products.Find(productId) ?? throw new ValidationException("Product not found");
        var before = p.StockQty;
        var change = countedQty - before;
        if (change == 0) return null;
        p.StockQty = countedQty;
        db.StockMovements.Add(new StockMovement { ProductId = p.Id, QtyChange = change, Reason = StockReason.Adjust, UserId = actor.Id, Note = note });
        Save();
        return new StockChange(p.Sku, p.Name, before, countedQty);
    }

    /// <summary>INV-3: newest first. Dates are shop-local days, inclusive.</summary>
    public List<MovementRow> Movements(string? product = null, StockReason? reason = null, DateOnly? from = null, DateOnly? to = null, int take = 500)
    {
        var q = db.StockMovements.AsQueryable();
        if (!string.IsNullOrWhiteSpace(product))
        {
            var like = $"%{product.Trim()}%";
            q = q.Where(m => EF.Functions.Like(m.Product!.Name, like) || EF.Functions.Like(m.Product!.Sku, like));
        }
        if (reason is { } r) q = q.Where(m => m.Reason == r);
        if (from is { } f)
        {
            var gte = LocalDays.Utc(f, f).Gte;
            q = q.Where(m => m.CreatedAt >= gte);
        }
        if (to is { } t)
        {
            var lt = LocalDays.Utc(t, t).Lt;
            q = q.Where(m => m.CreatedAt < lt);
        }
        return q.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Take(take)
            .Select(m => new MovementRow(m.CreatedAt, m.Product!.Name, m.Reason, m.QtyChange, m.User!.Name, m.Sale != null ? m.Sale.ReceiptNo : null, m.Note))
            .ToList();
    }

    /// <summary>INV-4: active products at or below their reorder level, negative stock first.</summary>
    public List<Product> LowStock() =>
        db.Products.Where(p => p.Active && p.StockQty <= p.ReorderLevel).OrderBy(p => p.StockQty).ThenBy(p => p.Name).ToList();

    void Save()
    {
        try
        {
            db.SaveChanges();
        }
        catch
        {
            db.ChangeTracker.Clear(); // long-lived context: don't leave half-applied stock changes behind
            throw;
        }
    }
}
