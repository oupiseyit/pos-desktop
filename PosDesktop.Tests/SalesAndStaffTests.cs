using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class SaleListAndVoidTests : TestDb
{
    readonly SaleService _sales;
    readonly User _cashier, _other, _manager;
    readonly Product _water;

    public SaleListAndVoidTests()
    {
        _sales = new SaleService(Db);
        _cashier = AddUser(Role.Cashier);
        _other = AddUser(Role.Cashier);
        _manager = AddUser(Role.Manager);
        Db.Settings.Add(new Setting());
        Db.Products.Add(_water = new Product { Sku = "WAT", Name = "Water", Price = 0.50m, StockQty = 10 });
        Db.SaveChanges();
    }

    Sale Sell(User who, int qty = 2, Guid? customerId = null, params PaymentInput[] pay)
    {
        var cart = new Cart();
        cart.Add(_water);
        cart.SetQty(_water.Id, qty);
        return _sales.Complete(who, cart.Lines, customerId, pay.Length > 0 ? pay : [new(PaymentMethod.Cash, qty * 0.50m, 5m)]);
    }

    static string Error(Action act) => Assert.Throws<ValidationException>(act).Message;

    [Fact]
    public void Void_returns_stock_once_with_return_movements_and_a_reason()
    {
        var sale = Sell(_cashier, 3);
        Assert.Equal(7, Db.Products.Find(_water.Id)!.StockQty);
        Assert.Throws<UnauthorizedAccessException>(() => _sales.Void(_cashier, sale.Id, "mistake"));
        Assert.Equal("Reason is required", Error(() => _sales.Void(_manager, sale.Id, " ")));

        var voided = _sales.Void(_manager, sale.Id, "Rang up twice");
        Assert.Equal((SaleStatus.Voided, "Rang up twice", _manager.Id), (voided.Status, voided.VoidReason, voided.VoidedById));
        Assert.Equal(10, Db.Products.Find(_water.Id)!.StockQty);
        var ret = Db.StockMovements.Single(m => m.Reason == StockReason.Return);
        Assert.Equal((3, sale.Id, _manager.Id), (ret.QtyChange, ret.SaleId, ret.UserId));

        Assert.Equal("Sale is already voided", Error(() => _sales.Void(_manager, sale.Id, "again")));
        Assert.Equal(10, Db.Products.Find(_water.Id)!.StockQty);
        Assert.Contains("*** VOID ***", Receipt.Lines(_sales.Get(sale.Id), Db.Settings.Find(1)!).Select(l => l.Trim()));
    }

    [Fact]
    public void Cashier_sees_only_own_sales_from_today_managers_see_all_with_filters()
    {
        var mine = Sell(_cashier);
        Sell(_other);
        var old = Sell(_cashier);
        Db.Sales.Find(old.Id)!.CreatedAt = DateTime.UtcNow.AddDays(-2);
        Db.SaveChanges();

        Assert.Equal([mine.ReceiptNo], _sales.List(_cashier, new SaleFilter()).Select(s => s.ReceiptNo));
        Assert.Equal([mine.ReceiptNo], _sales.List(_cashier, new SaleFilter(CashierId: _other.Id)).Select(s => s.ReceiptNo)); // filter ignored
        Assert.Equal(3, _sales.List(_manager, new SaleFilter()).Count);
        Assert.Equal(2, _sales.List(_manager, new SaleFilter(CashierId: _cashier.Id)).Count);
        Assert.Equal(2, _sales.List(_manager, new SaleFilter(From: LocalDays.Today, To: LocalDays.Today)).Count);
        Assert.Equal([old.ReceiptNo], _sales.List(_manager, new SaleFilter(ReceiptNo: old.ReceiptNo[^3..])).Select(s => s.ReceiptNo));
    }

    [Fact]
    public void List_shows_payment_kind_customer_and_status_filter()
    {
        var dara = new CustomerService(Db).Create("Chan Dara", null);
        Sell(_cashier, 2, dara.Id, new PaymentInput(PaymentMethod.Cash, 0.50m, 0.50m), new PaymentInput(PaymentMethod.Card, 0.50m));
        var card = Sell(_cashier, 2, null, new PaymentInput(PaymentMethod.Card, 1.00m));
        _sales.Void(_manager, card.Id, "test");

        var rows = _sales.List(_manager, new SaleFilter()).OrderBy(r => r.ReceiptNo).ToList();
        Assert.Equal([("Split", "Chan Dara"), ("Card", null)], rows.Select(r => (r.Payment, r.Customer)));
        Assert.Equal([card.ReceiptNo], _sales.List(_manager, new SaleFilter(Status: SaleStatus.Voided)).Select(r => r.ReceiptNo));
        Assert.Single(_sales.List(_manager, new SaleFilter(Customer: "dara")));
        Assert.Single(_sales.List(_manager, new SaleFilter(CustomerId: dara.Id)));
    }

    [Fact]
    public void Day_summary_counts_completed_sales_only()
    {
        Sell(_cashier, 2);
        var v = Sell(_cashier, 4);
        _sales.Void(_manager, v.Id, "x");
        Assert.Equal((1, 1.00m), _sales.DaySummary(LocalDays.Today));
    }

    [Fact]
    public void Customer_stats_edit_and_delete_rules()
    {
        var customers = new CustomerService(Db);
        var dara = customers.Create("Chan Dara", "012");
        var bopha = customers.Create("Bopha Lim", null, "BOPHA@mail.com");
        Sell(_cashier, 2, dara.Id);
        var voided = Sell(_cashier, 6, dara.Id);
        _sales.Void(_manager, voided.Id, "x");

        var row = customers.Search("dara").Single();
        Assert.Equal((1, 1.00m), (row.Sales, row.TotalSpent)); // voided sale excluded

        Assert.Throws<UnauthorizedAccessException>(() => customers.Update(_cashier, dara.Id, "X", null, null, null));
        Assert.Equal("Enter a valid email", Assert.Throws<ValidationException>(() => customers.Update(_manager, dara.Id, "Chan Dara", "012", "nope", null)).Message);
        customers.Update(_manager, dara.Id, " Chan Dara ", "012 345", "chan@mail.com", "VIP");
        Assert.Equal(("Chan Dara", "012 345", "VIP"), (customers.Get(dara.Id).Name, customers.Get(dara.Id).Phone, customers.Get(dara.Id).Notes));
        Assert.Equal("bopha@mail.com", customers.Get(bopha.Id).Email);

        Assert.Equal("Customer has sales, so they can't be deleted", Assert.Throws<ValidationException>(() => customers.Delete(_manager, dara.Id)).Message);
        customers.Delete(_manager, bopha.Id);
        Assert.Equal(["Chan Dara"], customers.Search(null).Select(c => c.Name));
    }
}

public sealed class StaffServiceTests : TestDb
{
    readonly User _admin;
    readonly StaffService _staff;

    public StaffServiceTests()
    {
        _admin = AddUser(Role.Admin);
        _staff = new StaffService(Db, _admin);
    }

    static string Error(Action act) => Assert.Throws<ValidationException>(act).Message;

    [Fact]
    public void Only_admins_manage_staff()
    {
        Assert.Throws<UnauthorizedAccessException>(() => new StaffService(Db, AddUser(Role.Manager)));
    }

    [Fact]
    public void Create_validates_and_hashes_and_new_staff_can_sign_in()
    {
        Assert.Equal("PIN must be 4–6 digits", Error(() => _staff.Create("Sokha", "sokha@shop.com", Role.Cashier, "password1", "12")));
        Assert.Equal("Password must be 8–200 characters", Error(() => _staff.Create("Sokha", "sokha@shop.com", Role.Cashier, "short", null)));
        var sokha = _staff.Create(" Sokha ", "Sokha@Shop.com", Role.Cashier, "password1", "4321");
        Assert.Equal("Email already used by Sokha", Error(() => _staff.Create("Other", "sokha@shop.com", Role.Cashier, "password1", null)));

        var auth = new AuthService(Db);
        Assert.Equal(sokha.Id, auth.LoginPin(sokha.Id, "4321").Id);
        var rithy = _staff.Create("Rithy", "rithy@shop.com", Role.Manager, "password1", null);
        Assert.Null(rithy.PinHash);
        Assert.Equal(rithy.Id, auth.LoginBackOffice("rithy@shop.com", "password1").Id);
    }

    [Fact]
    public void Admin_cannot_demote_or_deactivate_themselves()
    {
        Assert.Equal("You can't demote or deactivate yourself", Error(() => _staff.Update(_admin.Id, "Me", _admin.Email, Role.Manager, true)));
        Assert.Equal("You can't demote or deactivate yourself", Error(() => _staff.Update(_admin.Id, "Me", _admin.Email, Role.Admin, false)));
        _staff.Update(_admin.Id, "Dara", _admin.Email, Role.Admin, true);
        Assert.Equal("Dara", Db.Users.Find(_admin.Id)!.Name);
    }

    [Fact]
    public void Deactivated_staff_cannot_sign_in_and_role_change_applies()
    {
        var u = _staff.Create("Mealea", "mealea@shop.com", Role.Cashier, "password1", "1111");
        _staff.Update(u.Id, "Mealea", "mealea@shop.com", Role.Manager, active: false);
        Assert.Throws<AuthException>(() => new AuthService(Db).LoginPin(u.Id, "1111"));
        Assert.Equal(Role.Manager, Db.Users.Find(u.Id)!.Role);
    }

    [Fact]
    public void Reset_password_pin_and_unlock()
    {
        var u = _staff.Create("Sokha", "sokha@shop.com", Role.Cashier, "password1", "1111");
        var auth = new AuthService(Db);
        for (var i = 0; i < AuthService.MaxPinAttempts; i++) Assert.Throws<AuthException>(() => auth.LoginPin(u.Id, "0000"));
        Assert.NotNull(Db.Users.Find(u.Id)!.LockedUntil);

        _staff.Unlock(u.Id);
        Assert.Equal(u.Id, auth.LoginPin(u.Id, "1111").Id);

        _staff.SetPin(u.Id, "2222");
        _staff.SetPassword(u.Id, "new-password");
        Assert.Equal(u.Id, auth.LoginPin(u.Id, "2222").Id);
        Assert.True(BCrypt.Net.BCrypt.Verify("new-password", Db.Users.Find(u.Id)!.PasswordHash));
    }
}
