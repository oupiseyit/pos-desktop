using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;
using PosDesktop.Core.Domain;

namespace PosDesktop.Tests;

public sealed class AuthServiceTests : IDisposable
{
    readonly string _path = Path.Combine(Path.GetTempPath(), $"pos-test-{Guid.NewGuid()}.db");
    readonly PosDb _db;
    readonly AuthService _auth;

    public AuthServiceTests()
    {
        _db = PosDb.Open(_path);
        _auth = new AuthService(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    User Cashier() => _db.Users.Single(u => u.Role == Role.Cashier);

    void WithDemo() => _auth.CreateOwner("owner@shop.com", "change-me", addDemoData: true);

    [Fact]
    public void First_run_creates_owner_once_and_validates_input()
    {
        Assert.True(_auth.NeedsFirstRun());
        Assert.Throws<ValidationException>(() => _auth.CreateOwner("not-an-email", "change-me", false));
        Assert.Throws<ValidationException>(() => _auth.CreateOwner("owner@shop.com", "short", false));
        _auth.CreateOwner("Owner@Shop.com", "change-me", false);
        Assert.False(_auth.NeedsFirstRun());
        Assert.Equal(Role.Admin, _db.Users.Single().Role);
        Assert.Throws<ValidationException>(() => _auth.CreateOwner("other@shop.com", "change-me", false));
    }

    [Fact]
    public void Back_office_login_accepts_managers_and_admins_only()
    {
        WithDemo();
        Assert.Equal(Role.Admin, _auth.LoginBackOffice(" OWNER@shop.com ", "change-me").Role);
        Assert.Equal(Role.Manager, _auth.LoginBackOffice("manager@shop.local", "change-me").Role);
        Assert.Equal("Invalid email or password",
            Assert.Throws<AuthException>(() => _auth.LoginBackOffice("owner@shop.com", "wrong-pass")).Message);
        Assert.Equal("Invalid email or password",
            Assert.Throws<AuthException>(() => _auth.LoginBackOffice("nobody@shop.com", "change-me")).Message);
        Assert.Equal("The back office is for managers. Use the POS.",
            Assert.Throws<AuthException>(() => _auth.LoginBackOffice("cashier@shop.local", "change-me")).Message);
    }

    [Fact]
    public void Inactive_user_cannot_sign_in()
    {
        WithDemo();
        var cashier = Cashier();
        cashier.Active = false;
        _db.SaveChanges();
        Assert.Throws<AuthException>(() => _auth.LoginPin(cashier.Id, Seed.DevPin));
        Assert.DoesNotContain(_auth.PinUsers(), u => u.Id == cashier.Id);
    }

    [Fact]
    public void Pin_users_lists_only_active_users_with_a_pin()
    {
        WithDemo();
        Assert.Equal(["Cashier", "Manager"], _auth.PinUsers().Select(u => u.Name)); // owner has no PIN
    }

    [Fact]
    public void Wrong_pin_counts_down_and_correct_pin_resets()
    {
        WithDemo();
        var id = Cashier().Id;
        Assert.Equal("Wrong PIN (4 tries left)", Assert.Throws<AuthException>(() => _auth.LoginPin(id, "0000")).Message);
        Assert.Equal("Wrong PIN (3 tries left)", Assert.Throws<AuthException>(() => _auth.LoginPin(id, "12")).Message);
        _auth.LoginPin(id, Seed.DevPin);
        Assert.Equal(0, Cashier().FailedPinAttempts);
    }

    [Fact]
    public void Fifth_failure_locks_for_15_minutes_even_for_the_right_pin()
    {
        WithDemo();
        var id = Cashier().Id;
        for (var i = 0; i < 4; i++) Assert.Throws<AuthException>(() => _auth.LoginPin(id, "0000"));
        var locked = Assert.Throws<AuthException>(() => _auth.LoginPin(id, "0000"));
        Assert.NotNull(locked.LockedUntil);
        Assert.InRange(locked.LockedUntil.Value - DateTime.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
        Assert.NotNull(Assert.Throws<AuthException>(() => _auth.LoginPin(id, Seed.DevPin)).LockedUntil);
    }

    [Fact]
    public void Expired_lock_allows_sign_in()
    {
        WithDemo();
        var cashier = Cashier();
        cashier.LockedUntil = DateTime.UtcNow.AddSeconds(-1);
        _db.SaveChanges();
        Assert.Null(_auth.LoginPin(cashier.Id, Seed.DevPin).LockedUntil);
    }
}
