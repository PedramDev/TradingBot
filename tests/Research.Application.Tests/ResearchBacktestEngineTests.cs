using Research.Application.Backtesting;
using Research.Contracts;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Tests;

public sealed class ResearchBacktestEngineTests
{
    [Fact]
    public async Task RunAsync_LoadsDatasetOncePersistsParametersAndProducesResearchOnlyResult()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var source = new StubCandleSource(candles);
        var store = new RecordingResultStore();
        var started = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var request = new ResearchBacktestRequest(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "BTCUSDT",
            "M15",
            candles[0].CloseTimeUtc,
            candles[^1].CloseTimeUtc,
            "dataset-v1",
            "pivot-feature-v1",
            PivotParameters.Default,
            null);
        var engine = new ResearchBacktestEngine(source, store, new StubClock(started, started.AddSeconds(1)));

        var result = await engine.RunAsync(request, CancellationToken.None);

        Assert.Equal(1, source.LoadCount);
        Assert.Same(result, store.Saved);
        Assert.Equal("JT-PIVOT-001", result.Run.StrategyCode);
        Assert.Equal(1, result.Run.RulesetVersion);
        Assert.Equal("Research", result.Run.LifecycleStatus);
        Assert.False(result.Run.LiveEligible);
        Assert.Contains("\"LeftWindow\":3", result.Run.ParametersJson, StringComparison.Ordinal);
        Assert.Contains("\"TiePolicy\":\"RejectTies\"", result.Run.ParametersJson, StringComparison.Ordinal);
        Assert.Single(result.Pivots);
        Assert.Equal(candles.Count, result.Frames.Count);
        Assert.Empty(result.Frames[3].AvailablePivots);
        Assert.Single(result.Frames[6].AvailablePivots);
        Assert.Empty(result.Outcomes);
        Assert.Equal(0, result.Metrics.TradeCount);
    }

    [Fact]
    public async Task RunAsync_WhenSourceReturnsAnotherSymbol_RejectsResultWithoutPersisting()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var wrongCandle = new ResearchCandle("ETHUSDT", "M15", 0, start, start.AddMinutes(15), 1m, 1m, 1m, 1m, null);
        var source = new StubCandleSource([wrongCandle]);
        var store = new RecordingResultStore();
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "pivot-feature-v1",
            PivotParameters.Default, null);
        var engine = new ResearchBacktestEngine(source, store, new StubClock(start));

        await Assert.ThrowsAsync<InvalidDataException>(() => engine.RunAsync(request, CancellationToken.None));

        Assert.Null(store.Saved);
    }

    private sealed class StubCandleSource(IReadOnlyList<ResearchCandle> candles) : IHistoricalCandleSource
    {
        public int LoadCount { get; private set; }

        public Task<IReadOnlyList<ResearchCandle>> LoadAsync(CandleRangeRequest request, CancellationToken cancellationToken)
        {
            LoadCount++;
            return Task.FromResult(candles);
        }
    }

    private sealed class RecordingResultStore : IBacktestResultStore
    {
        public BacktestResult? Saved { get; private set; }

        public Task SaveAsync(BacktestResult result, CancellationToken cancellationToken)
        {
            Saved = result;
            return Task.CompletedTask;
        }
    }

    private sealed class StubClock(params DateTimeOffset[] values) : IResearchClock
    {
        private int _index;

        public DateTimeOffset UtcNow => values[_index++];
    }
}
