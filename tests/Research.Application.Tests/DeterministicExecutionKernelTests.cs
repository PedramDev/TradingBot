using Research.Application.Backtesting;
using Research.Domain.Backtesting;
using Research.Domain.MarketData;
using Research.Domain.Metrics;

namespace Research.Application.Tests;

public sealed class DeterministicExecutionKernelTests
{
    [Fact]
    public void Execute_WhenMarketIntentIsSignalled_EntersAtNextCandleOpen()
    {
        var candles = Candles(
            (100m, 120m, 80m, 100m),
            (101m, 106m, 100m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 99m, 105m, 1m, null, null);

        var trades = new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None);

        var trade = Assert.Single(trades);
        Assert.Equal(candles[1].Sequence, trade.EntrySequence);
        Assert.Equal(candles[1].OpenTimeUtc, trade.EntryTimeUtc);
        Assert.Equal(candles[1].Open, trade.EntryReferencePrice);
        Assert.Equal(TradeExitReason.Target, trade.ExitReason);
    }

    [Fact]
    public void Execute_WhenStopAndTargetTouchSameCandle_UsesPersistedStopFirstPolicy()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 111m, 94m, 100m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(TradeExitReason.Stop, trade.ExitReason);
        Assert.Equal(AmbiguityResolution.Stop, trade.AmbiguityResolution);
        Assert.Equal(IntrabarAmbiguityPolicy.StopFirst, trade.AmbiguityPolicy);
        Assert.Equal(95m, trade.ExitReferencePrice);
    }

    [Fact]
    public void Execute_WhenStopAndTargetTouchSameCandle_UsesPersistedTargetFirstPolicy()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 111m, 94m, 100m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.TargetFirst,
            CancellationToken.None));

        Assert.Equal(TradeExitReason.Target, trade.ExitReason);
        Assert.Equal(AmbiguityResolution.Target, trade.AmbiguityResolution);
        Assert.Equal(IntrabarAmbiguityPolicy.TargetFirst, trade.AmbiguityPolicy);
        Assert.Equal(110m, trade.ExitReferencePrice);
    }

    [Fact]
    public void Execute_WhenBracketIsUntouchedAtEntry_EvaluatesLaterCompletedCandlesSequentially()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 104m, 96m, 102m),
            (102m, 104m, 94m, 96m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(candles[2].Sequence, trade.ExitSequence);
        Assert.Equal(candles[2].CloseTimeUtc, trade.ExitTimeUtc);
        Assert.Equal(TradeExitReason.Stop, trade.ExitReason);
    }

    [Fact]
    public void Execute_WhenDirectionIsShort_UsesShortStopTargetGeometry()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 101m, 89m, 90m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Short,
            EntryOrderType.MarketNextOpen, null, 1, 105m, 90m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(TradeExitReason.Target, trade.ExitReason);
        Assert.Equal(10m, trade.GrossPnl);
        Assert.Equal(2m, trade.ResultR);
    }

    [Fact]
    public void Execute_WhenCostsAreConfigured_RecordsGrossNetAndEveryCostComponent()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 111m, 96m, 110m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 2m, null, null);
        var costs = new ExecutionCostModel(2m, 0.5m, 0.25m, 0.1m);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], costs, IntrabarAmbiguityPolicy.StopFirst, CancellationToken.None));

        Assert.Equal(101.5m, trade.EntryPrice);
        Assert.Equal(108.5m, trade.ExitPrice);
        Assert.Equal(20m, trade.GrossPnl);
        Assert.Equal(4m, trade.SpreadCost);
        Assert.Equal(2m, trade.SlippageCost);
        Assert.Equal(1m, trade.CommissionCost);
        Assert.Equal(0.2m, trade.SwapCost);
        Assert.Equal(12.8m, trade.NetPnl);
        Assert.Equal(1.28m, trade.ResultR);
    }

    [Fact]
    public void Execute_WhenLimitEntryIsExplicit_WaitsForTouchWithinExpiry()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 102m, 96m, 101m),
            (101m, 102m, 94m, 100m),
            (100m, 106m, 99m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.Limit, 95m, 2, 90m, 105m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(candles[2].Sequence, trade.EntrySequence);
        Assert.Equal(candles[2].CloseTimeUtc, trade.EntryTimeUtc);
        Assert.Equal(95m, trade.EntryReferencePrice);
        Assert.Equal(95m, trade.RequestedLimitPrice);
        Assert.Equal(2, trade.EntryExpiryBars);
        Assert.Equal(candles[3].Sequence, trade.ExitSequence);
        Assert.Equal(1, trade.HoldingBars);
    }

    [Fact]
    public void Execute_WhenLimitEntryCandleAlsoTouchesBracket_DefersExitEvaluationUntilNextCandle()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 106m, 94m, 100m),
            (100m, 101m, 89m, 90m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc,
            TradeDirection.Long, EntryOrderType.Limit, 95m, 2, 90m, 105m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.TargetFirst,
            CancellationToken.None));

        Assert.Equal(candles[2].Sequence, trade.ExitSequence);
        Assert.Equal(TradeExitReason.Stop, trade.ExitReason);
        Assert.Equal(90m, trade.ExitReferencePrice);
    }

    [Fact]
    public void Execute_WhenLimitIsMarketableAtCandleOpen_FillsAtOpenAndEvaluatesEntryCandle()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (94m, 106m, 90m, 100m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc,
            TradeDirection.Long, EntryOrderType.Limit, 95m, 1, 90m, 105m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(94m, trade.EntryReferencePrice);
        Assert.Equal(candles[1].Sequence, trade.ExitSequence);
        Assert.Equal(TradeExitReason.Stop, trade.ExitReason);
        Assert.Equal(AmbiguityResolution.Stop, trade.AmbiguityResolution);
    }

    [Fact]
    public void Execute_WhenCancellationIsRequested_StopsBeforeProcessing()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 106m, 99m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 105m, 1m, null, null);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() => new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            cancellation.Token));
    }

    [Fact]
    public void Execute_WhenSignalTimeDoesNotMatchClosedCandle_RejectsLookAheadInput()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 106m, 99m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[1].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 105m, 1m, null, null);

        Assert.Throws<ArgumentException>(() => new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));
    }

    [Fact]
    public void Execute_WhenBracketDoesNotSurroundEntry_RejectsIntent()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 111m, 99m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 100m, 110m, 1m, null, null);

        Assert.Throws<ArgumentException>(() => new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));
    }

    [Fact]
    public void Execute_WhenIntentInputOrderChanges_ProducesSameDeterministicTradeOrder()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 106m, 99m, 105m),
            (100m, 111m, 99m, 110m));
        var runId = Guid.NewGuid();
        var first = new TradeIntent(
            Guid.Parse("00000000-0000-0000-0000-000000000001"), runId,
            candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 105m, 1m, null, null);
        var second = new TradeIntent(
            Guid.Parse("00000000-0000-0000-0000-000000000002"), runId,
            candles[1].Sequence, candles[1].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 110m, 1m, null, null);
        var kernel = new DeterministicExecutionKernel();

        var chronological = kernel.Execute(
            candles, [first, second], ExecutionCostModel.Zero,
            IntrabarAmbiguityPolicy.StopFirst, CancellationToken.None);
        var reversed = kernel.Execute(
            candles, [second, first], ExecutionCostModel.Zero,
            IntrabarAmbiguityPolicy.StopFirst, CancellationToken.None);

        Assert.Equal(chronological, reversed);
    }

    [Fact]
    public void Execute_WhenPositionRemainsOpen_ClosesAtFinalCompletedCandle()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 102m, 98m, 101m),
            (101m, 103m, 99m, 102m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 90m, 110m, 1m, null, null);

        var trade = Assert.Single(new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero, IntrabarAmbiguityPolicy.StopFirst,
            CancellationToken.None));

        Assert.Equal(TradeExitReason.EndOfData, trade.ExitReason);
        Assert.Equal(candles[^1].Sequence, trade.ExitSequence);
        Assert.Equal(candles[^1].Close, trade.ExitReferencePrice);
        Assert.Equal(candles[^1].CloseTimeUtc, trade.ExitTimeUtc);
    }

    [Fact]
    public void Execute_WhenCandleStreamIsNotStrictlyOrdered_RejectsInput()
    {
        var candles = Candles(
            (100m, 101m, 99m, 100m),
            (100m, 106m, 99m, 105m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc, TradeDirection.Long,
            EntryOrderType.MarketNextOpen, null, 1, 95m, 105m, 1m, null, null);

        Assert.Throws<ArgumentException>(() => new DeterministicExecutionKernel().Execute(
            candles.Reverse().ToArray(), [intent], ExecutionCostModel.Zero,
            IntrabarAmbiguityPolicy.StopFirst, CancellationToken.None));
    }

    [Fact]
    public void Execute_WhenTradeIntentIdentifiersAreDuplicated_RejectsInput()
    {
        var candles = Candles((10m, 11m, 9m, 10m), (10m, 12m, 8m, 11m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc,
            TradeDirection.Long, EntryOrderType.MarketNextOpen, null, 1, 9m, 12m, 1m, null, null);

        Assert.Throws<ArgumentException>(() => new DeterministicExecutionKernel().Execute(
            candles, [intent, intent], ExecutionCostModel.Zero,
            IntrabarAmbiguityPolicy.StopFirst, CancellationToken.None));
    }

    [Fact]
    public void Execute_WhenAmbiguityPolicyIsUnknown_RejectsInput()
    {
        var candles = Candles((10m, 11m, 9m, 10m), (10m, 12m, 8m, 11m));
        var intent = new TradeIntent(
            Guid.NewGuid(), Guid.NewGuid(), candles[0].Sequence, candles[0].CloseTimeUtc,
            TradeDirection.Long, EntryOrderType.MarketNextOpen, null, 1, 9m, 12m, 1m, null, null);

        Assert.Throws<ArgumentOutOfRangeException>(() => new DeterministicExecutionKernel().Execute(
            candles, [intent], ExecutionCostModel.Zero,
            (IntrabarAmbiguityPolicy)999, CancellationToken.None));
    }

    private static ResearchCandle[] Candles(params (decimal Open, decimal High, decimal Low, decimal Close)[] values)
    {
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return values.Select((value, index) => new ResearchCandle(
            "BTCUSDT", "M15", index, start.AddMinutes(index * 15), start.AddMinutes((index + 1) * 15),
            value.Open, value.High, value.Low, value.Close, null, "dataset-v1")).ToArray();
    }
}
