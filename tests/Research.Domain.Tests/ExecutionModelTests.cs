using Research.Domain.Backtesting;
using Research.Domain.Metrics;

namespace Research.Domain.Tests;

public sealed class ExecutionModelTests
{
    [Fact]
    public void ExecutionCostModel_WhenAnyCostIsNegative_RejectsConfiguration()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExecutionCostModel(0m, -0.01m, 0m, 0m));
    }

    [Fact]
    public void TradeIntent_WhenLimitPriceIsMissing_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            EntryOrderType.Limit, null, 2, 95m, 110m, 1m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenQuantityIsNotPositive_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 0m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenLimitExpiryIsNotPositive_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            EntryOrderType.Limit, 100m, 0, 95m, 110m, 1m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenIdentifiersAreEmpty_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => new TradeIntent(
            Guid.Empty, Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null));
        Assert.Throws<ArgumentException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.Empty, 0, signalTime, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenAnyConfiguredPriceIsNotPositive_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 0m, 110m, 1m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenSignalMetadataIsInvalid_RejectsIntent()
    {
        var nonUtc = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.FromHours(1));

        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), -1, nonUtc.ToUniversalTime(), TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null));
        Assert.Throws<ArgumentException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, nonUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null));
    }

    [Fact]
    public void TradeIntent_WhenEnumValueIsUnknown_RejectsIntent()
    {
        var signalTime = new DateTimeOffset(2026, 1, 1, 0, 15, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, (TradeDirection)999,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), 0, signalTime, TradeDirection.Long,
            (EntryOrderType)999, null, 1, 95m, 110m, 1m, null, null));
    }
}
