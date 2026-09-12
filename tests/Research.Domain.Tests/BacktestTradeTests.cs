using Research.Domain.Metrics;

namespace Research.Domain.Tests;

public sealed class BacktestTradeTests
{
    [Fact]
    public void Constructor_WhenExecutionAndCostsAreConsistent_CreatesAuditableTrade()
    {
        var entry = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        var trade = new BacktestTrade(
            Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", TradeDirection.Long,
            entry, entry.AddMinutes(30), 100m, 103m, 2m, 6m, 4.6m,
            0.4m, 0.5m, 0.25m, 0.25m, 1.5m, 2m, 0.5m,
            98m, 104m, "London", "Trend");

        Assert.Equal(6m, trade.GrossPnl);
        Assert.Equal(4.6m, trade.NetPnl);
        Assert.Equal(1.4m, trade.TotalCost);
    }

    [Fact]
    public void Constructor_WhenNetPnlDoesNotReconcile_Throws()
    {
        var entry = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => new BacktestTrade(
            Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", TradeDirection.Long,
            entry, entry.AddMinutes(30), 100m, 103m, 2m, 6m, 5m,
            0.4m, 0.5m, 0.25m, 0.25m, 1.5m, 2m, 0.5m,
            98m, 104m, null, null));
    }

    [Fact]
    public void Constructor_WhenDirectionIsUnknown_Throws()
    {
        var entry = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => new BacktestTrade(
            Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", (TradeDirection)999,
            entry, entry.AddMinutes(30), 100m, 103m, 2m, 6m, 6m,
            0m, 0m, 0m, 0m, 1.5m, 2m, 0.5m,
            98m, 104m, null, null));
    }
}
