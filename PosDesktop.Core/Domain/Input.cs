using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace PosDesktop.Core.Domain;

/// <summary>Field checks shared by the services (the zod building blocks of pos-system http.ts).</summary>
public static class Input
{
    // ponytail: one money ceiling for every field, same as the web API
    public const decimal MaxMoney = 999_999.99m;
    public const int MaxQty = 1_000_000;

    /// <summary>Parses "6.50" / "6.5" / "6" typed in the UI. Invariant culture: "." is always the decimal point.</summary>
    public static decimal ParseMoney(string field, string text)
    {
        if (!decimal.TryParse(text.Trim(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
            throw new ValidationException($"{field}: enter an amount like 6.50");
        return Money(field, value);
    }

    public static decimal Money(string field, decimal value)
    {
        if (value < 0 || value > MaxMoney) throw new ValidationException($"{field}: must be 0–{MaxMoney:0.00}");
        if (value != Math.Round(value, 2)) throw new ValidationException($"{field}: at most 2 decimals");
        return value;
    }

    public static decimal Rate(string field, decimal value)
    {
        Money(field, value);
        if (value > 100) throw new ValidationException($"{field}: must be 0–100");
        return value;
    }

    public static int ParseQty(string field, string text)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value))
            throw new ValidationException($"{field}: enter a whole number");
        return Qty(field, value);
    }

    public static int Qty(string field, int value) =>
        value is < 0 or > MaxQty ? throw new ValidationException($"{field}: must be 0–{MaxQty}") : value;

    /// <summary>Trimmed, 1..max characters.</summary>
    public static string Required(string field, string? text, int max)
    {
        var s = text?.Trim() ?? "";
        if (s.Length == 0) throw new ValidationException($"{field} is required");
        if (s.Length > max) throw new ValidationException($"{field}: at most {max} characters");
        return s;
    }

    /// <summary>Trimmed; blank becomes null so unique columns (barcode, phone) don't collide on "".</summary>
    public static string? Optional(string field, string? text, int max = 500)
    {
        var s = text?.Trim() ?? "";
        if (s.Length > max) throw new ValidationException($"{field}: at most {max} characters");
        return s.Length == 0 ? null : s;
    }
}
