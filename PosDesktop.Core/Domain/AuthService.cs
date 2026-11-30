using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using PosDesktop.Core.Data;

namespace PosDesktop.Core.Domain;

/// <summary>A failed sign-in. <see cref="LockedUntil"/> is set (UTC) when the account is locked.</summary>
public sealed class AuthException(string message, DateTime? lockedUntil = null) : Exception(message)
{
    public DateTime? LockedUntil { get; } = lockedUntil;
}

/// <summary>Port of pos-system routes/auth.ts + docs/07-roles-security.md (bcrypt, 5-try PIN lockout for 15 min).</summary>
public sealed partial class AuthService(PosDb db)
{
    public const int MaxPinAttempts = 5;
    public static readonly TimeSpan LockFor = TimeSpan.FromMinutes(15);

    [GeneratedRegex(@"^\d{4,6}$")] private static partial Regex PinFormat();
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")] private static partial Regex EmailFormat();

    public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    public static void ValidatePassword(string password)
    {
        if (password.Length is < 8 or > 200) throw new ValidationException("Password must be 8–200 characters");
    }

    public static void ValidatePin(string pin)
    {
        if (!PinFormat().IsMatch(pin)) throw new ValidationException("PIN must be 4–6 digits");
    }

    public static void ValidateEmail(string email)
    {
        if (!EmailFormat().IsMatch(NormalizeEmail(email))) throw new ValidationException("Enter a valid email");
    }

    public bool NeedsFirstRun() => !db.Users.Any();

    /// <summary>First-run setup: creates the owner (Admin) and settings; optionally the demo data.</summary>
    public User CreateOwner(string email, string password, bool addDemoData)
    {
        ValidateEmail(email);
        ValidatePassword(password);
        if (!NeedsFirstRun()) throw new ValidationException("The owner account already exists");
        var owner = Seed.EnsureOwner(db, email, password);
        if (addDemoData) Seed.AddDevData(db, owner, password);
        return owner;
    }

    /// <summary>Active users who can sign in to the POS, for the PIN screen's user tiles.</summary>
    public List<User> PinUsers() =>
        db.Users.Where(u => u.Active && u.PinHash != null).OrderBy(u => u.Name).ToList();

    /// <summary>Back office (B1): email + password, manager or admin only.</summary>
    public User LoginBackOffice(string email, string password)
    {
        email = NormalizeEmail(email);
        var user = db.Users.SingleOrDefault(u => u.Email == email);
        // ponytail: no dummy-hash timing guard; on a local PC the PIN screen already lists the users
        if (user is not { Active: true } || !BCrypt.Net.BCrypt.Verify(password, user.PasswordHash))
            throw new AuthException("Invalid email or password");
        if (user.Role < Role.Manager) throw new AuthException("The back office is for managers. Use the POS.");
        return user;
    }

    /// <summary>POS (A2): PIN for a chosen user. The 5th consecutive failure locks for 15 minutes.</summary>
    public User LoginPin(Guid userId, string pin)
    {
        var user = db.Users.Find(userId);
        if (user is not { Active: true, PinHash: not null }) throw new AuthException("Invalid user or PIN");

        var now = DateTime.UtcNow;
        if (user.LockedUntil > now) throw new AuthException("Locked", user.LockedUntil);

        if (PinFormat().IsMatch(pin) && BCrypt.Net.BCrypt.Verify(pin, user.PinHash))
        {
            user.FailedPinAttempts = 0;
            user.LockedUntil = null;
            db.SaveChanges();
            return user;
        }

        user.FailedPinAttempts++;
        if (user.FailedPinAttempts >= MaxPinAttempts)
        {
            // the counter restarts for after the lock expires, same as the web API
            user.FailedPinAttempts = 0;
            user.LockedUntil = now + LockFor;
            db.SaveChanges();
            throw new AuthException("Locked", user.LockedUntil);
        }
        db.SaveChanges();
        var left = MaxPinAttempts - user.FailedPinAttempts;
        throw new AuthException($"Wrong PIN ({left} {(left == 1 ? "try" : "tries")} left)");
    }
}
