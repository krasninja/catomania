namespace Catomania.Models;

/// <summary>
/// The Christmas and New Year season, when the animals wear a Christmas hat. It runs from December 15 to January 14,
/// so it covers the Western Christmas, the New Year, the Orthodox Christmas on January 7 and the Old New Year.
/// </summary>
public static class ChristmasSeason
{
    /// <summary>
    /// First day of the season in December.
    /// </summary>
    public const int FirstDecemberDay = 15;

    /// <summary>
    /// Last day of the season in January.
    /// </summary>
    public const int LastJanuaryDay = 14;

    /// <summary>
    /// Check whether the date is in the season. The season crosses the year boundary, so it is checked by the month
    /// and the day rather than as a range of dates.
    /// </summary>
    /// <param name="date">Local date.</param>
    /// <returns><c>true</c> when the date is in the season.</returns>
    public static bool Contains(DateOnly date)
        => (date.Month == 12 && date.Day >= FirstDecemberDay) || (date.Month == 1 && date.Day <= LastJanuaryDay);

    /// <summary>
    /// Check whether the local date of the time is in the season.
    /// </summary>
    /// <param name="timeProvider">Time provider.</param>
    /// <returns><c>true</c> when today is in the season.</returns>
    public static bool IsNow(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        return Contains(DateOnly.FromDateTime(timeProvider.GetLocalNow().DateTime));
    }
}
