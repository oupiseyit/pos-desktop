namespace PosDesktop.Core.Domain;

/// <summary>Shop-local calendar days → UTC bounds. The PC's time zone is the shop's (replaces the web's Setting.timezone).</summary>
public static class LocalDays
{
    /// <summary>[start of <paramref name="from"/>, start of the day after <paramref name="to"/>) in UTC.</summary>
    public static (DateTime Gte, DateTime Lt) Utc(DateOnly from, DateOnly to) =>
        (from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime(),
         to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime());

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);
}
