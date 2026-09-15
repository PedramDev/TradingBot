using Research.Application.Backtesting;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.MarketData;
using Research.Domain.Metrics;
using Research.Domain.Pivots;
using Research.Domain.Runs;

namespace Research.Application.Tests;

public sealed class ResearchBacktestEngineTests
{
    [Fact]
    public async Task RunAsync_LoadsDatasetOncePersistsParametersAndProducesResearchOnlyResult()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0])
            .Select(candle => new ResearchCandle(candle.Symbol, candle.Timeframe, candle.Sequence, candle.OpenTimeUtc, candle.CloseTimeUtc, candle.Open, candle.High, candle.Low, candle.Close, candle.Volume, "dataset-v1"))
            .ToArray();
        var source = new StubCandleSource(candles);
        var store = new RecordingResultStore();
        var started = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var request = new ResearchBacktestRequest(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "pivot-run-001",
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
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
        Assert.Equal(request.ExperimentId, result.Run.ExperimentId);
        Assert.Equal(request.StrategyVersionId, result.Run.StrategyVersionId);
        Assert.Equal(request.DatasetDefinitionId, result.Run.DatasetDefinitionId);
        Assert.Equal(request.IdempotencyKey, result.Run.IdempotencyKey);
        Assert.Equal(64, result.Run.ConfigurationHash.Length);
        Assert.Equal("SHA-256", result.Run.ConfigurationHashAlgorithm);
        Assert.Contains("\"LeftWindow\":3", result.Run.ParametersJson, StringComparison.Ordinal);
        Assert.Contains("\"TiePolicy\":\"RejectTies\"", result.Run.ParametersJson, StringComparison.Ordinal);
        Assert.Single(result.Pivots);
        Assert.Equal(candles.Length, result.Frames.Count);
        Assert.Empty(result.Frames[3].AvailablePivots);
        Assert.Single(result.Frames[6].AvailablePivots);
        Assert.Empty(result.Outcomes);
        Assert.Equal(0, result.Metrics.TradeCount);
    }

    [Fact]
    public async Task ExecuteAsync_DoesNotPersistCompletedResult()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0])
            .Select(candle => new ResearchCandle(candle.Symbol, candle.Timeframe, candle.Sequence, candle.OpenTimeUtc, candle.CloseTimeUtc, candle.Open, candle.High, candle.Low, candle.Close, candle.Volume, "dataset-v1"))
            .ToArray();
        var store = new RecordingResultStore();
        var started = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "deferred-persistence", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", candles[0].CloseTimeUtc, candles[^1].CloseTimeUtc,
            "dataset-v1", "pivot-feature-v1", PivotParameters.Default, null);
        var engine = new ResearchBacktestEngine(
            new StubCandleSource(candles), store, new StubClock(started, started.AddSeconds(1)));

        var result = await engine.ExecuteAsync(request, CancellationToken.None);

        Assert.Null(store.Saved);
        Assert.Equal(BacktestRunStatus.Completed, result.Run.Status);
    }

    [Fact]
    public async Task RunAsync_WhenSourceReturnsAnotherSymbol_RejectsResultWithoutPersisting()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var wrongCandle = new ResearchCandle("ETHUSDT", "M15", 0, start, start.AddMinutes(15), 1m, 1m, 1m, 1m, null);
        var source = new StubCandleSource([wrongCandle]);
        var store = new RecordingResultStore();
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "invalid-source-run", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "pivot-feature-v1",
            PivotParameters.Default, null);
        var engine = new ResearchBacktestEngine(source, store, new StubClock(start, start.AddSeconds(1)));

        await Assert.ThrowsAsync<InvalidDataException>(() => engine.RunAsync(request, CancellationToken.None));

        Assert.Null(store.Saved);
        Assert.NotNull(store.Failed);
        Assert.Equal(BacktestRunStatus.Failed, store.Failed!.Status);
        Assert.Equal("InvalidData", store.Failed.FailureCode);
    }

    [Fact]
    public async Task RunAsync_WhenCancelled_PersistsCancelledTerminalRunAndRethrows()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var store = new RecordingResultStore();
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "cancelled-run", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "pivot-feature-v1",
            PivotParameters.Default, null);
        var engine = new ResearchBacktestEngine(
            new CancellingCandleSource(), store, new StubClock(start, start.AddSeconds(1)));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            engine.RunAsync(request, new CancellationToken(canceled: true)));

        Assert.NotNull(store.Failed);
        Assert.Equal(BacktestRunStatus.Cancelled, store.Failed!.Status);
        Assert.Equal("Cancelled", store.Failed.FailureCode);
    }

    [Fact]
    public async Task RunAsync_WhenLoadedDatasetVersionDiffers_PersistsFailureAndRejects()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new ResearchCandle("BTCUSDT", "M15", 0, start, start.AddMinutes(15), 1m, 1m, 1m, 1m, null, "other-dataset");
        var store = new RecordingResultStore();
        var request = new ResearchBacktestRequest(Guid.NewGuid(), "dataset-mismatch", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "feature-v1", PivotParameters.Default, null);

        await Assert.ThrowsAsync<InvalidDataException>(() => new ResearchBacktestEngine(new StubCandleSource([candle]), store, new StubClock(start, start.AddSeconds(1))).RunAsync(request, CancellationToken.None));
        Assert.Equal("InvalidData", store.Failed!.FailureCode);
    }

    [Fact]
    public void ResearchCandle_WhenTimestampHasInvalidUtcOffset_RejectsBeforeReplay()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentException>(() => new ResearchCandle("BTCUSDT", "M15", 0, start.ToOffset(TimeSpan.FromHours(1)), start.AddMinutes(15), 1m, 1m, 1m, 1m, null, "dataset-v1"));
    }

    [Fact]
    public async Task RunAsync_WhenLoadedCandleSequenceOrCloseTimeIsNotStrictlyIncreasing_Rejects()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candles = new[]
        {
            new ResearchCandle("BTCUSDT", "M15", 1, start, start.AddMinutes(15), 1m, 1m, 1m, 1m, null, "dataset-v1"),
            new ResearchCandle("BTCUSDT", "M15", 1, start.AddMinutes(15), start.AddMinutes(30), 1m, 1m, 1m, 1m, null, "dataset-v1")
        };
        var request = new ResearchBacktestRequest(Guid.NewGuid(), "ordering-mismatch", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "feature-v1", PivotParameters.Default, null);

        await Assert.ThrowsAsync<InvalidDataException>(() => new ResearchBacktestEngine(new StubCandleSource(candles), new RecordingResultStore(), new StubClock(start, start.AddSeconds(1))).RunAsync(request, CancellationToken.None));
    }

    [Fact]
    public async Task RunAsync_WhenTerminalFailurePersistenceFails_RethrowsOriginalExecutionException()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var original = new InvalidOperationException("execution failure");
        var store = new RecordingResultStore { TerminalFailureException = new InvalidOperationException("persistence failure") };
        var request = new ResearchBacktestRequest(Guid.NewGuid(), "failure-preservation", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "feature-v1", PivotParameters.Default, null);
        var source = new ThrowingCandleSource(original);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => new ResearchBacktestEngine(source, store, new StubClock(start, start.AddSeconds(1))).RunAsync(request, CancellationToken.None));
        Assert.Same(original, actual);
    }

    [Fact]
    public async Task RunAsync_WhenCancelledPersistenceFails_RethrowsOriginalCancellation()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var store = new RecordingResultStore
        {
            TerminalFailureException = new InvalidOperationException("persistence failure")
        };
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "cancellation-preservation", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1", "feature-v1",
            PivotParameters.Default, null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var exception = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new ResearchBacktestEngine(
                    new CancellingCandleSource(), store, new StubClock(start, start.AddSeconds(1)))
                .RunAsync(request, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
    }

    [Fact]
    public async Task RunAsync_WhenExecutionModelChanges_ChangesConfigurationIdentityAndPersistsPolicy()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new ResearchCandle(
            "BTCUSDT", "M15", 0, start, start.AddMinutes(15), 100m, 101m, 99m, 100m, null, "dataset-v1");
        var baselineRequest = new ResearchBacktestRequest(
            Guid.NewGuid(), "execution-baseline", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", candle.CloseTimeUtc, candle.CloseTimeUtc.AddMinutes(1),
            "dataset-v1", "feature-v1", PivotParameters.Default, null);
        var changedRequest = baselineRequest with
        {
            RunId = Guid.NewGuid(),
            IdempotencyKey = "execution-changed",
            ExecutionModelVersion = "execution-v1",
            CostModel = new ExecutionCostModel(2m, 0.5m, 0.25m, 0.1m),
            AmbiguityPolicy = IntrabarAmbiguityPolicy.TargetFirst
        };

        var baseline = await new ResearchBacktestEngine(
                new StubCandleSource([candle]), new RecordingResultStore(), new StubClock(start, start.AddSeconds(1)))
            .RunAsync(baselineRequest, CancellationToken.None);
        var changed = await new ResearchBacktestEngine(
                new StubCandleSource([candle]), new RecordingResultStore(), new StubClock(start, start.AddSeconds(1)))
            .RunAsync(changedRequest, CancellationToken.None);

        Assert.NotEqual(baseline.Run.ConfigurationHash, changed.Run.ConfigurationHash);
        Assert.Equal("execution-v1", changed.Run.ExecutionModelVersion);
        Assert.Equal(IntrabarAmbiguityPolicy.TargetFirst, changed.Run.AmbiguityPolicy);
        Assert.Contains("\"SpreadPerUnit\":2", changed.Run.ExecutionCostModelJson, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunAsync_WhenIntentStrategySignals_ExecutesAndPersistsTradeOutcomesAndMetrics()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candles = new[]
        {
            new ResearchCandle("BTCUSDT", "M15", 0, start, start.AddMinutes(15), 100m, 101m, 99m, 100m, null, "dataset-v1"),
            new ResearchCandle("BTCUSDT", "M15", 1, start.AddMinutes(15), start.AddMinutes(30), 100m, 106m, 99m, 105m, null, "dataset-v1"),
            new ResearchCandle("BTCUSDT", "M15", 2, start.AddMinutes(30), start.AddMinutes(45), 105m, 106m, 104m, 105m, null, "dataset-v1")
        };
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "execution-path", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", candles[0].CloseTimeUtc, candles[^1].CloseTimeUtc,
            "dataset-v1", "feature-v1", PivotParameters.Default, null);
        var store = new RecordingResultStore();
        var strategy = new SingleIntentStrategy(candles[0].Sequence);

        var result = await new ResearchBacktestEngine(
                new StubCandleSource(candles), store, new StubClock(start, start.AddSeconds(1)), strategy)
            .RunAsync(request, CancellationToken.None);

        var trade = Assert.Single(result.Trades);
        var outcome = Assert.Single(result.Outcomes);
        Assert.Equal(trade.TradeId, outcome.TradeId);
        Assert.Equal(trade.ResultR, outcome.ResultR);
        Assert.Equal(1, result.Metrics.TradeCount);
        Assert.Equal(PerformanceMetricDefinitions.Count * 6, result.MetricValues.Count);
        Assert.Equal(trade.NetPnl, result.Metrics.NetPnl);
        Assert.Contains(result.MetricValues, metric =>
            metric.Scope == Research.Domain.Foundation.MetricScope.Overall &&
            metric.Name == "NetPnL" &&
            metric.Value == trade.NetPnl);
        Assert.Equal("TEST-INTENT-001", result.Run.StrategyCode);
        Assert.Equal(1, result.Run.RulesetVersion);
        Assert.Same(result, store.Saved);
    }

    [Fact]
    public async Task RunAsync_WhenIntentStrategyClaimsDetectorIdentity_RejectsOrderGeneratingAdapter()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new ResearchCandle(
            "BTCUSDT", "M15", 0, start, start.AddMinutes(15), 100m, 101m, 99m, 100m, null, "dataset-v1");
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "detector-impersonation", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", candle.OpenTimeUtc, candle.CloseTimeUtc,
            "dataset-v1", "feature-v1", PivotParameters.Default, null);
        var store = new RecordingResultStore();

        await Assert.ThrowsAsync<ArgumentException>(() => new ResearchBacktestEngine(
                new StubCandleSource([candle]), store, new StubClock(start, start.AddSeconds(1)), new DetectorImpersonatingStrategy())
            .RunAsync(request, CancellationToken.None));
        Assert.Null(store.Saved);
    }

    [Fact]
    public async Task RunAsync_WhenIntentStrategyIdentityIsInvalid_RejectsAdapter()
    {
        var start = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new ResearchCandle(
            "BTCUSDT", "M15", 0, start, start.AddMinutes(15), 100m, 101m, 99m, 100m, null, "dataset-v1");
        var request = new ResearchBacktestRequest(
            Guid.NewGuid(), "invalid-strategy-identity", Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "BTCUSDT", "M15", candle.OpenTimeUtc, candle.CloseTimeUtc,
            "dataset-v1", "feature-v1", PivotParameters.Default, null);

        await Assert.ThrowsAsync<ArgumentException>(() => new ResearchBacktestEngine(
                new StubCandleSource([candle]), new RecordingResultStore(), new StubClock(start, start.AddSeconds(1)),
                new IdentifiedNoopStrategy(" ", 1))
            .RunAsync(request, CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => new ResearchBacktestEngine(
                new StubCandleSource([candle]), new RecordingResultStore(), new StubClock(start, start.AddSeconds(1)),
                new IdentifiedNoopStrategy("TEST-INTENT-001", 0))
            .RunAsync(request, CancellationToken.None));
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
        public Research.Domain.Runs.BacktestRun? Failed { get; private set; }
        public Exception? TerminalFailureException { get; init; }

        public Task SaveAsync(BacktestResult result, CancellationToken cancellationToken)
        {
            Saved = result;
            return Task.CompletedTask;
        }

        public Task SaveTerminalFailureAsync(
            Research.Domain.Runs.BacktestRun run,
            CancellationToken cancellationToken)
        {
            if (TerminalFailureException is not null)
            {
                return Task.FromException(TerminalFailureException);
            }
            Failed = run;
            return Task.CompletedTask;
        }
    }

    private sealed class SingleIntentStrategy(long signalSequence) : ITradeIntentStrategy
    {
        public string StrategyCode => "TEST-INTENT-001";

        public int RulesetVersion => 1;

        public IReadOnlyList<TradeIntent> Evaluate(
            ResearchBacktestRequest request,
            BacktestFrame frame,
            CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return frame.Candle.Sequence != signalSequence
                ? []
                :
                [
                    new TradeIntent(
                        Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), request.RunId,
                        frame.Candle.Sequence, frame.Candle.CloseTimeUtc, TradeDirection.Long,
                        EntryOrderType.MarketNextOpen, null, 1, 95m, 104m, 1m, "test", "test")
                ];
        }
    }

    private sealed class DetectorImpersonatingStrategy : ITradeIntentStrategy
    {
        public string StrategyCode => JtPivotRuleset.StrategyCode;

        public int RulesetVersion => JtPivotRuleset.RulesetVersion;

        public IReadOnlyList<TradeIntent> Evaluate(
            ResearchBacktestRequest request,
            BacktestFrame frame,
            CancellationToken cancellationToken) => [];
    }

    private sealed class IdentifiedNoopStrategy(string strategyCode, int rulesetVersion) : ITradeIntentStrategy
    {
        public string StrategyCode => strategyCode;

        public int RulesetVersion => rulesetVersion;

        public IReadOnlyList<TradeIntent> Evaluate(
            ResearchBacktestRequest request,
            BacktestFrame frame,
            CancellationToken cancellationToken) => [];
    }

    private sealed class ThrowingCandleSource(Exception exception) : IHistoricalCandleSource
    {
        public Task<IReadOnlyList<ResearchCandle>> LoadAsync(CandleRangeRequest request, CancellationToken cancellationToken) => Task.FromException<IReadOnlyList<ResearchCandle>>(exception);
    }

    private sealed class CancellingCandleSource : IHistoricalCandleSource
    {
        public Task<IReadOnlyList<ResearchCandle>> LoadAsync(
            CandleRangeRequest request,
            CancellationToken cancellationToken) => Task.FromCanceled<IReadOnlyList<ResearchCandle>>(cancellationToken);
    }

    private sealed class StubClock(params DateTimeOffset[] values) : IResearchClock
    {
        private int _index;

        public DateTimeOffset UtcNow => values[_index++];
    }
}
