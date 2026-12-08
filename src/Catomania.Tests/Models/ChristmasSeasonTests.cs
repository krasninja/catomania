using Catomania.Models;
using Xunit;

namespace Catomania.Tests.Models;

/// <summary>
/// Tests for <see cref="ChristmasSeason" />.
/// </summary>
public sealed class ChristmasSeasonTests
{
    [Theory]
    [InlineData(2026, 12, 15)]
    [InlineData(2026, 12, 25)]
    [InlineData(2026, 12, 31)]
    [InlineData(2027, 1, 1)]
    [InlineData(2027, 1, 7)]
    [InlineData(2027, 1, 14)]
    public void Contains_DateInTheSeason_ShouldReturnTrue(int year, int month, int day)
    {
        // Act.
        var contains = ChristmasSeason.Contains(new DateOnly(year, month, day));

        // Assert.
        Assert.True(contains);
    }

    [Theory]
    [InlineData(2026, 12, 14)]
    [InlineData(2026, 12, 1)]
    [InlineData(2027, 1, 15)]
    [InlineData(2027, 2, 14)]
    [InlineData(2026, 7, 20)]
    [InlineData(2026, 11, 30)]
    public void Contains_DateOutOfTheSeason_ShouldReturnFalse(int year, int month, int day)
    {
        // Act.
        var contains = ChristmasSeason.Contains(new DateOnly(year, month, day));

        // Assert.
        Assert.False(contains);
    }

    [Fact]
    public void IsNow_LocalDateInTheSeasonButUtcDateNot_ShouldUseTheLocalDate()
    {
        // Arrange. Late evening of December 14 in UTC is already December 15 in Tokyo.
        var tokyo = TimeZoneInfo.CreateCustomTimeZone("UTC+9", TimeSpan.FromHours(9), "UTC+9", "UTC+9");
        var time = new FixedTimeProvider(new DateTimeOffset(2026, 12, 14, 20, 0, 0, TimeSpan.Zero), tokyo);

        // Act.
        var isNow = ChristmasSeason.IsNow(time);

        // Assert.
        Assert.True(isNow);
    }

    [Fact]
    public void IsNow_LocalDateAfterTheSeason_ShouldReturnFalse()
    {
        // Arrange. Still January 14 in UTC, already January 15 in Tokyo.
        var tokyo = TimeZoneInfo.CreateCustomTimeZone("UTC+9", TimeSpan.FromHours(9), "UTC+9", "UTC+9");
        var time = new FixedTimeProvider(new DateTimeOffset(2027, 1, 14, 20, 0, 0, TimeSpan.Zero), tokyo);

        // Act.
        var isNow = ChristmasSeason.IsNow(time);

        // Assert.
        Assert.False(isNow);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow, TimeZoneInfo localTimeZone) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => localTimeZone;

        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
