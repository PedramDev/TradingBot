using Research.Domain.MarketData;

namespace Research.Domain.Tests;

public sealed class ResearchCandleTests
{
    [Fact]
    public void Constructor_WhenValuesAreValid_CreatesClosedUtcCandle()
    {
        var open = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        var candle = new ResearchCandle("BTCUSDT", "M15", 7, open, open.AddMinutes(15), 100m, 105m, 98m, 103m, 12m);

        Assert.Equal(7, candle.Sequence);
        Assert.Equal(TimeSpan.Zero, candle.CloseTimeUtc.Offset);
    }

    [Theory]
    [InlineData(100, 99, 98, 99)]
    [InlineData(100, 105, 101, 103)]
    public void Constructor_WhenOhlcIsInvalid_Throws(decimal openPrice, decimal high, decimal low, decimal close)
    {
        var open = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ResearchCandle("BTCUSDT", "M15", 1, open, open.AddMinutes(15), openPrice, high, low, close, null));
    }

    [Fact]
    public void Constructor_WhenTimestampIsNotUtc_Throws()
    {
        var open = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.FromHours(2));

        Assert.Throws<ArgumentException>(() =>
            new ResearchCandle("BTCUSDT", "M15", 1, open, open.AddMinutes(15), 1m, 1m, 1m, 1m, null));
    }

    [Fact]
    public void Constructor_WhenCloseDoesNotFollowOpen_Throws()
    {
        var instant = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new ResearchCandle("BTCUSDT", "M15", 1, instant, instant, 1m, 1m, 1m, 1m, null));
    }
}
