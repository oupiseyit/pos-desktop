using System.ComponentModel.DataAnnotations;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>Staff (B9), admin only. Port of pos-system routes/users.ts.</summary>
public sealed class StaffService
{
    readonly PosDb _db;
    readonly User _actor;

    public StaffService(PosDb db, User actor)
    {
        if (actor.Role < Role.Admin) throw new UnauthorizedAccessException("Admin role required");
        _db = db;
        _actor = actor;
    }

    static string Hash(string s) => BCrypt.Net.BCrypt.HashPassword(s, 12);

    public List<User> List() => _db.Users.OrderBy(u => u.Name).ToList();

    /// <summary>STAFF-1: name, email, role, password; PIN optional.</summary>
    public User Create(string name, string email, Role role, string password, string? pin)
    {
        var u = new User { Name = "", Email = "", PasswordHash = "", Role = role };
        Apply(u, name, email, role, active: true);
        AuthService.ValidatePassword(password);
        u.PasswordHash = Hash(password);
        if (!string.IsNullOrEmpty(pin))
        {
            AuthService.ValidatePin(pin);
            u.PinHash = Hash(pin);
        }
        _db.Users.Add(u);
        _db.SaveChanges();
        return u;
    }

    /// <summary>STAFF-2: an admin can't demote or deactivate themselves, so there is always an active admin.</summary>
    public User Update(Guid id, string name, string email, Role role, bool active)
    {
        var u = Find(id);
        if (u.Id == _actor.Id && (role != Role.Admin || !active))
            throw new ValidationException("You can't demote or deactivate yourself");
        Apply(u, name, email, role, active);
        _db.SaveChanges();
        return u;
    }

    /// <summary>STAFF-3: reset a forgotten password.</summary>
    public void SetPassword(Guid id, string password)
    {
        AuthService.ValidatePassword(password);
        Find(id).PasswordHash = Hash(password);
        _db.SaveChanges();
    }

    /// <summary>STAFF-3: reset a forgotten PIN (also clears a lockout).</summary>
    public void SetPin(Guid id, string pin)
    {
        AuthService.ValidatePin(pin);
        var u = Find(id);
        u.PinHash = Hash(pin);
        u.FailedPinAttempts = 0;
        u.LockedUntil = null;
        _db.SaveChanges();
    }

    /// <summary>STAFF-3: unlock after 5 wrong PINs.</summary>
    public void Unlock(Guid id)
    {
        var u = Find(id);
        u.FailedPinAttempts = 0;
        u.LockedUntil = null;
        _db.SaveChanges();
    }

    User Find(Guid id) => _db.Users.Find(id) ?? throw new ValidationException("Staff member not found");

    void Apply(User u, string name, string email, Role role, bool active)
    {
        var n = Input.Required("Name", name, 100);
        AuthService.ValidateEmail(email);
        var e = AuthService.NormalizeEmail(email);
        if (_db.Users.FirstOrDefault(x => x.Email == e && x.Id != u.Id) is { } other)
            throw new ValidationException($"Email already used by {other.Name}");
        u.Name = n;
        u.Email = e;
        u.Role = role;
        u.Active = active;
    }
}
