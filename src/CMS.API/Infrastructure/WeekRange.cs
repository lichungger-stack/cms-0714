namespace CMS.API.Infrastructure;

/// <summary>
/// Monday–Sunday week arithmetic for the FeaturedPromoItem board.
/// <see cref="DayOfWeek"/> counts from Sunday = 0, so the shift below rotates it to Monday = 0.
/// </summary>
public static class WeekRange
{
    /// <summary>The Monday of the week containing <paramref name="date"/> (returns it unchanged if it is already a Monday).</summary>
    public static DateOnly StartOfWeek(DateOnly date)
        => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

    /// <summary>The Sunday of the week containing <paramref name="date"/>.</summary>
    public static DateOnly EndOfWeek(DateOnly date) => StartOfWeek(date).AddDays(6);
}
