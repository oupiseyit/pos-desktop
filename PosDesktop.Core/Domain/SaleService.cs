using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>Completing a sale. Port of pos-system routes/sales.ts POST (minus sync/idempotency: there is one till).</summary>
public sealed class SaleService(PosDb db)
{
    /// <summary>"PC1-000125": till code + per-till sequence (sales are never deleted, so count + 1 is the next number).</summary>
    public string NextReceiptNo()
    {
        var code = Settings().DeviceCode;
        return $"{code}-{db.Sales.Count(s => s.DeviceCode == code) + 1:000000}";
    }

    Setting Settings() => db.Settings.Find(1) ?? new Setting();

    /// <summary>Writes the sale, its items and payments, the stock decrements and SALE movements, all or nothing.</summary>
    public Sale Complete(User cashier, IReadOnlyList<CartLine> lines, Guid? customerId, IReadOnlyList<PaymentInput> payments)
    {
        // 1. shape
        if (lines.Count == 0) throw new ValidationException("The cart is empty");
        if (payments.Count == 0) throw new ValidationException("Add a payment");
        foreach (var l in lines)
        {
            if (l.Qty < 1) throw new ValidationException($"{l.Name}: quantity must be at least 1");
            Input.Money("Discount", l.Discount);
            if (l.Discount > l.Gross) throw new ValidationException($"{l.Name}: discount exceeds the line amount");
        }

        // 2. totals: only Totals.Compute does money arithmetic
        var (computed, totals) = Totals.Compute(lines.Select(l => l.ToInput()));

        // 3. payments
        foreach (var p in payments)
        {
            Input.Money("Payment", p.Amount);
            if (p.Amount <= 0) throw new ValidationException("Each payment must be more than 0");
            if (p.Method == PaymentMethod.Cash && p.Tendered < p.Amount) throw new ValidationException("Cash tendered is less than the amount");
        }
        var paid = payments.Sum(p => p.Amount);
        if (paid != totals.Total) throw new ValidationException($"Payments ({paid:0.00}) must add up to the total ({totals.Total:0.00})");

        // 4. references
        var ids = lines.Select(l => l.ProductId).Distinct().ToList();
        var products = db.Products.Where(p => ids.Contains(p.Id)).ToDictionary(p => p.Id);
        if (products.Count != ids.Count) throw new ValidationException("A product in the cart no longer exists");
        if (products.Values.FirstOrDefault(p => !p.Active) is { } inactive) throw new ValidationException($"{inactive.Name} is no longer sold");
        if (customerId is { } cid && db.Customers.Find(cid) is null) throw new ValidationException("Unknown customer");

        // 5. write everything or nothing
        using var tx = db.Database.BeginTransaction();
        var sale = new Sale
        {
            ReceiptNo = NextReceiptNo(), DeviceCode = Settings().DeviceCode, CashierId = cashier.Id, CustomerId = customerId,
            Subtotal = totals.Subtotal, Discount = totals.Discount, Tax = totals.Tax, Total = totals.Total, CreatedAt = DateTime.UtcNow,
        };
        for (var i = 0; i < lines.Count; i++)
        {
            var l = lines[i];
            sale.Items.Add(new SaleItem
            {
                ProductId = l.ProductId, NameSnapshot = l.Name, UnitPrice = l.UnitPrice, Qty = l.Qty, Discount = l.Discount,
                TaxRate = l.TaxRate, Tax = computed[i].Tax, LineTotal = computed[i].LineTotal,
            });
            // No floor: stock may go negative (shelf count was wrong, sell anyway and fix it in Inventory)
            products[l.ProductId].StockQty -= l.Qty;
            db.StockMovements.Add(new StockMovement { ProductId = l.ProductId, QtyChange = -l.Qty, Reason = StockReason.Sale, Sale = sale, UserId = cashier.Id });
        }
        foreach (var p in payments)
            sale.Payments.Add(new Payment { Method = p.Method, Amount = p.Amount, Tendered = p.Tendered, Reference = string.IsNullOrWhiteSpace(p.Reference) ? null : p.Reference.Trim() });
        db.Sales.Add(sale);
        try
        {
            db.SaveChanges();
            tx.Commit();
        }
        catch
        {
            // The app keeps one long-lived context: drop the half-applied stock changes so a later save can't write them
            db.ChangeTracker.Clear();
            throw;
        }
        return sale;
    }

    /// <summary>A sale with everything the receipt needs.</summary>
    public Sale Get(Guid id) =>
        db.Sales.Include(s => s.Items).Include(s => s.Payments).Include(s => s.Cashier).Include(s => s.Customer).Include(s => s.VoidedBy)
            .AsSplitQuery().Single(s => s.Id == id);
}
