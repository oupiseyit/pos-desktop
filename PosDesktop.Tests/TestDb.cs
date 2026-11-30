using PosDesktop.Core.Data;

namespace PosDesktop.Tests;

/// <summary>A fresh, migrated SQLite file per test class instance; deleted on dispose.</summary>
public abstract class TestDb : IDisposable
{
    readonly string _path = Path.Combine(Path.GetTempPath(), $"pos-test-{Guid.NewGuid()}.db");
    protected PosDb Db { get; }

    protected TestDb() => Db = PosDb.Open(_path);

    /// <summary>Re-opens the same file in a new context, so reads come from disk.</summary>
    protected PosDb Reopen() => PosDb.Open(_path);

    /// <summary>A user without bcrypt cost, for tests that don't sign in.</summary>
    protected User AddUser(Role role)
    {
        var u = new User { Name = role.ToString(), Email = $"{role}-{Guid.NewGuid()}@t.local".ToLowerInvariant(), PasswordHash = "x", Role = role };
        Db.Users.Add(u);
        Db.SaveChanges();
        return u;
    }

    public void Dispose()
    {
        Db.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_path);
        GC.SuppressFinalize(this);
    }
}
