using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

public sealed record DailyRow(DateOnly Date, int Sales, decimal Subtotal, decimal Discount, decimal Tax, decimal Total);
public sealed record ProductSalesRow(string Sku, string Name, int Qty, decimal Net, decimal Tax, decimal Total, decimal Cost, decimal Margin);
public sealed record CashierRow(string Cashier, int Sales, decimal Total, int Voids);
public sealed record PaymentRow(PaymentMethod Method, int Payments, decimal Amount, decimal? Tendered, decimal? Change);
public sealed record LowStockRow(string Sku, string Name, int Stock, int ReorderLevel);
public sealed record StockValueRow(string Sku, string Name, int Stock, decimal UnitCost, decimal Value);

/// <summary>
/// Reports (B8) and dashboard figures (B2). Port of pos-system routes/reports.ts. Voided sales are excluded except
/// in the cashier void count. Days are shop-local (the PC's time zone).
/// </summary>
// ponytail: rows for the range are loaded and summed in memory (SQLite can't group TEXT decimals by local day);
// fine for one shop's volume, move to SQL views if a range ever holds hundreds of thousands of sales
public sealed class ReportService(PosDb db)
{
    IQueryable<Sale> Completed(DateOnly from, DateOnly to)
    {
        if (from > to) throw new System.ComponentModel.DataAnnotations.ValidationException("'From' must be on or before 'To'");
        var (gte, lt) = LocalDays.Utc(from, to);
        return db.Sales.Where(s => s.Status == SaleStatus.Completed && s.CreatedAt >= gte && s.CreatedAt < lt);
    }

    /// <summary>REP-1: one row per local day that had sales.</summary>
    public List<DailyRow> Daily(DateOnly from, DateOnly to) =>
        Completed(from, to).Select(s => new { s.CreatedAt, s.Subtotal, s.Discount, s.Tax, s.Total }).AsEnumerable()
            .GroupBy(s => DateOnly.FromDateTime(s.CreatedAt.ToLocalTime()))
            .OrderBy(g => g.Key)
            .Select(g => new DailyRow(g.Key, g.Count(), g.Sum(s => s.Subtotal), g.Sum(s => s.Discount), g.Sum(s => s.Tax), g.Sum(s => s.Total)))
            .ToList();

    /// <summary>REP-2: best sellers first. Margin uses the product's current cost (cost isn't snapshotted per sale).</summary>
    public List<ProductSalesRow> Products(DateOnly from, DateOnly to, Guid? categoryId = null)
    {
        var sales = Completed(from, to).Select(s => s.Id);
        var items = db.SaleItems.Where(i => sales.Contains(i.SaleId));
        if (categoryId is { } cid) items = items.Where(i => i.Product!.CategoryId == cid);
        return items.Select(i => new { i.ProductId, i.Product!.Sku, i.Product.Name, ProductCost = i.Product.Cost, i.Qty, i.UnitPrice, i.Discount, i.Tax, i.LineTotal })
            .AsEnumerable()
            .GroupBy(i => i.ProductId)
            .Select(g =>
            {
                var first = g.First();
                var net = g.Sum(i => i.UnitPrice * i.Qty - i.Discount);
                var cost = g.Sum(i => i.Qty * i.ProductCost);
                return new ProductSalesRow(first.Sku, first.Name, g.Sum(i => i.Qty), net, g.Sum(i => i.Tax), g.Sum(i => i.LineTotal), cost, net - cost);
            })
            .OrderByDescending(r => r.Total).ThenBy(r => r.Name)
            .ToList();
    }

    /// <summary>REP-3: completed count and total per cashier, plus how many of their sales were voided.</summary>
    public List<CashierRow> Cashiers(DateOnly from, DateOnly to)
    {
        var (gte, lt) = LocalDays.Utc(from, to);
        return db.Sales.Where(s => s.CreatedAt >= gte && s.CreatedAt < lt)
            .Select(s => new { s.CashierId, s.Cashier!.Name, s.Status, s.Total }).AsEnumerable()
            .GroupBy(s => s.CashierId)
            .Select(g => new CashierRow(g.First().Name,
                g.Count(s => s.Status == SaleStatus.Completed),
                g.Where(s => s.Status == SaleStatus.Completed).Sum(s => s.Total),
                g.Count(s => s.Status == SaleStatus.Voided)))
            .OrderByDescending(r => r.Total).ThenBy(r => r.Cashier)
            .ToList();
    }

    /// <summary>REP-4: totals by payment method. Cash also shows tendered and change; cash Amount is what's in the drawer.</summary>
    public List<PaymentRow> Payments(DateOnly from, DateOnly to)
    {
        var sales = Completed(from, to).Select(s => s.Id);
        return db.Payments.Where(p => sales.Contains(p.SaleId)).Select(p => new { p.Method, p.Amount, p.Tendered }).AsEnumerable()
            .GroupBy(p => p.Method)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var amount = g.Sum(p => p.Amount);
                if (g.Key != PaymentMethod.Cash) return new PaymentRow(g.Key, g.Count(), amount, null, null);
                // cash without a tendered amount was exact
                var tendered = g.Sum(p => p.Tendered ?? p.Amount);
                return new PaymentRow(g.Key, g.Count(), amount, tendered, tendered - amount);
            })
            .ToList();
    }

    /// <summary>Expected cash in the drawer for the range: cash taken minus change given.</summary>
    public decimal ExpectedCash(DateOnly from, DateOnly to) =>
        Payments(from, to).Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);

    public List<LowStockRow> LowStock() =>
        db.Products.Where(p => p.Active && p.StockQty <= p.ReorderLevel).OrderBy(p => p.StockQty).ThenBy(p => p.Name)
            .Select(p => new LowStockRow(p.Sku, p.Name, p.StockQty, p.ReorderLevel)).ToList();

    /// <summary>REP-5: stock at cost. Negative stock counts as 0.</summary>
    public List<StockValueRow> InventoryValue() =>
        db.Products.OrderBy(p => p.Name).Select(p => new { p.Sku, p.Name, p.StockQty, p.Cost }).AsEnumerable()
            .Select(p => new StockValueRow(p.Sku, p.Name, p.StockQty, p.Cost, Math.Max(p.StockQty, 0) * p.Cost))
            .ToList();
}

/// <summary>Any list of report records as a table: headers from property names, plus an optional totals row (REP-6 CSV).</summary>
public sealed record ReportTable(string[] Columns, List<object?[]> Rows, object?[]? Totals)
{
    /// <param name="withTotals">Sums int/decimal columns, except per-unit ones (name starts with "Unit") and Reorder level.</param>
    public static ReportTable From<T>(IEnumerable<T> rows, bool withTotals)
    {
        var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance);
        var data = rows.Select(r => props.Select(p => p.GetValue(r)).ToArray()).ToList();
        object?[]? totals = null;
        if (withTotals)
        {
            totals = new object?[props.Length];
            totals[0] = "TOTAL";
            for (var c = 1; c < props.Length; c++)
            {
                var p = props[c];
                if (p.Name.StartsWith("Unit") || p.Name == "ReorderLevel") continue;
                var t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
                if (t == typeof(decimal)) totals[c] = data.Sum(r => (decimal?)r[c] ?? 0m);
                else if (t == typeof(int)) totals[c] = data.Sum(r => (int?)r[c] ?? 0);
            }
        }
        return new ReportTable(props.Select(p => Header(p.Name)).ToArray(), data, totals);
    }

    /// <summary>"ReorderLevel" → "Reorder level".</summary>
    static string Header(string name)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            if (i > 0 && char.IsUpper(name[i])) sb.Append(' ').Append(char.ToLowerInvariant(name[i]));
            else sb.Append(name[i]);
        }
        return sb.ToString();
    }

    public static string Format(object? v) => v switch
    {
        null => "",
        decimal d => d.ToString("0.00", CultureInfo.InvariantCulture),
        DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v.ToString() ?? "",
    };

    /// <summary>RFC 4180 CSV: quotes a cell holding a comma, quote or newline.</summary>
    public string ToCsv()
    {
        static string Cell(object? v)
        {
            var s = v as string ?? Format(v);
            return s.IndexOfAny([',', '"', '\n', '\r']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
        }
        var lines = new[] { Columns.Select(c => (object?)c).ToArray() }.Concat(Rows).Concat(Totals is null ? [] : [Totals]);
        return string.Join("\r\n", lines.Select(r => string.Join(',', r.Select(Cell)))) + "\r\n";
    }
}
