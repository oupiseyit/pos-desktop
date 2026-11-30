using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class ReportServiceTests : TestDb
{
    readonly ReportService _reports;
    readonly SaleService _sales;
    readonly User _sokha, _dara;
    readonly Product _coffee, _water;
    readonly Category _drinks;
    static readonly DateOnly Today = LocalDays.Today, Yesterday = LocalDays.Today.AddDays(-1);

    public ReportServiceTests()
    {
        _reports = new ReportService(Db);
        _sales = new SaleService(Db);
        _sokha = AddUser(Role.Cashier);
        _sokha.Name = "Sokha";
        _dara = AddUser(Role.Manager);
        _dara.Name = "Dara";
        Db.Settings.Add(new Setting());
        _drinks = new Category { Name = "Drinks" };
        Db.Products.AddRange(
            _coffee = new Product { Sku = "COF", Name = "Coffee", Price = 6.50m, Cost = 4.00m, TaxRate = 10m, StockQty = 20, ReorderLevel = 5 },
            _water = new Product { Sku = "WAT", Name = "Water", Price = 0.50m, Cost = 0.20m, StockQty = 50, ReorderLevel = 5, Category = _drinks });
        Db.SaveChanges();

        // today: 2 × coffee (−1.00 disc) cash 20, 6 × water card; voided sale; yesterday: 4 water split
        Sale(_sokha, [(_coffee, 2, "1.00")], new PaymentInput(PaymentMethod.Cash, 13.20m, 20m));
        Sale(_dara, [(_water, 6, "")], new PaymentInput(PaymentMethod.Card, 3.00m));
        var v = Sale(_sokha, [(_coffee, 1, "")], new PaymentInput(PaymentMethod.Cash, 7.15m));
        _sales.Void(_dara, v.Id, "mistake");
        var y = Sale(_sokha, [(_water, 4, "")], new PaymentInput(PaymentMethod.Cash, 1.00m, 1.00m), new PaymentInput(PaymentMethod.Other, 1.00m));
        Db.Sales.Find(y.Id)!.CreatedAt = Yesterday.ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local).ToUniversalTime();
        Db.SaveChanges();
    }

    Sale Sale(User who, (Product P, int Qty, string Disc)[] lines, params PaymentInput[] pay)
    {
        var cart = new Cart();
        foreach (var (p, qty, disc) in lines)
        {
            cart.Add(p);
            cart.SetQty(p.Id, qty);
            if (disc.Length > 0) cart.SetDiscount(p.Id, disc);
        }
        return _sales.Complete(who, cart.Lines, null, pay);
    }

    [Fact]
    public void Daily_groups_by_local_day_and_excludes_voided()
    {
        Assert.Equal(
            [new DailyRow(Yesterday, 1, 2.00m, 0m, 0m, 2.00m), new DailyRow(Today, 2, 16.00m, 1.00m, 1.20m, 16.20m)],
            _reports.Daily(Yesterday, Today));
        Assert.Single(_reports.Daily(Today, Today));
        Assert.Throws<System.ComponentModel.DataAnnotations.ValidationException>(() => _reports.Daily(Today, Yesterday));
    }

    [Fact]
    public void Products_report_sums_qty_net_and_margin_and_filters_by_category()
    {
        var rows = _reports.Products(Yesterday, Today);
        Assert.Equal(new ProductSalesRow("COF", "Coffee", 2, 12.00m, 1.20m, 13.20m, 8.00m, 4.00m), rows[0]);
        Assert.Equal(new ProductSalesRow("WAT", "Water", 10, 5.00m, 0m, 5.00m, 2.00m, 3.00m), rows[1]);
        Assert.Equal(["WAT"], _reports.Products(Yesterday, Today, _drinks.Id).Select(r => r.Sku));
    }

    [Fact]
    public void Cashiers_report_counts_voids_separately()
    {
        Assert.Equal([new CashierRow("Sokha", 1, 13.20m, 1), new CashierRow("Dara", 1, 3.00m, 0)], _reports.Cashiers(Today, Today));
    }

    [Fact]
    public void Payments_report_gives_cash_tendered_change_and_expected_cash()
    {
        Assert.Equal(
            [new PaymentRow(PaymentMethod.Cash, 1, 13.20m, 20m, 6.80m), new PaymentRow(PaymentMethod.Card, 1, 3.00m, null, null)],
            _reports.Payments(Today, Today));
        Assert.Equal(13.20m, _reports.ExpectedCash(Today, Today)); // the voided 7.15 cash sale is not in the drawer
        Assert.Equal(14.20m, _reports.ExpectedCash(Yesterday, Today));
    }

    [Fact]
    public void Inventory_value_counts_negative_stock_as_zero()
    {
        Db.Products.Find(_water.Id)!.StockQty = -3;
        Db.SaveChanges();
        var rows = _reports.InventoryValue();
        Assert.Equal(0m, rows.Single(r => r.Sku == "WAT").Value);
        Assert.Equal(18 * 4.00m, rows.Single(r => r.Sku == "COF").Value); // 20 − 2 sold − 1 sold + 1 returned by the void
    }

    [Fact]
    public void Report_table_builds_headers_totals_and_safe_csv()
    {
        var table = ReportTable.From(_reports.Daily(Yesterday, Today), withTotals: true);
        Assert.Equal(["Date", "Sales", "Subtotal", "Discount", "Tax", "Total"], table.Columns);
        Assert.Equal(new object?[] { "TOTAL", 3, 18.00m, 1.00m, 1.20m, 18.20m }, table.Totals);

        var csv = table.ToCsv().Split("\r\n");
        Assert.Equal("Date,Sales,Subtotal,Discount,Tax,Total", csv[0]);
        Assert.Equal($"{Yesterday:yyyy-MM-dd},1,2.00,0.00,0.00,2.00", csv[1]);
        Assert.Equal("TOTAL,3,18.00,1.00,1.20,18.20", csv[3]);

        var tricky = ReportTable.From([new LowStockRow("A,1", "Say \"hi\"", 1, 2)], withTotals: false).ToCsv();
        Assert.Contains("\"A,1\",\"Say \"\"hi\"\"\",1,2", tricky);
        Assert.Equal(["Sku", "Name", "Stock", "Reorder level"], ReportTable.From<LowStockRow>([], false).Columns);
        var valueTotals = ReportTable.From(_reports.InventoryValue(), withTotals: true).Totals!;
        Assert.Null(valueTotals[3]); // unit cost isn't summed
    }
}
