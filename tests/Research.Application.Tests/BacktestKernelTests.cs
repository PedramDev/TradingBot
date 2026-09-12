using Research.Application.Backtesting;
using Research.Application.Pivots;
using Research.Domain.Pivots;

namespace Research.Application.Tests;

public sealed class BacktestKernelTests
{
    [Fact]
    public void Replay_DoesNotExposePivotBeforeItsConfirmationCandle()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        var frames = new SequentialBacktestKernel().Replay(candles, [pivot]);

        Assert.Empty(frames[3].AvailablePivots);
        Assert.Empty(frames[5].AvailablePivots);
        Assert.Equal(pivot, Assert.Single(frames[6].AvailablePivots));
    }

    [Fact]
    public void Replay_WithIdenticalInputs_ProducesIdenticalFrames()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivots = new JtPivotDetector().DetectMinor(candles, PivotParameters.Default);
        var kernel = new SequentialBacktestKernel();

        Assert.Equal(kernel.Replay(candles, pivots), kernel.Replay(candles, pivots));
    }

    [Fact]
    public void Replay_WhenCancellationIsRequested_StopsProcessing()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            new SequentialBacktestKernel().Replay(candles, [], cancellation.Token));
    }

    [Fact]
    public void Replay_WhenCandlesAreOutOfOrder_RejectsInputBeforeProducingFrames()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]).ToArray();
        (candles[3], candles[4]) = (candles[4], candles[3]);

        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(candles, []));
    }

    [Fact]
    public void Replay_WhenPivotStrategyIdentityIsNotJtPivotV1_RejectsInput()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Throws<ArgumentException>(() =>
            new SequentialBacktestKernel().Replay(candles, [pivot with { StrategyCode = "OTHER" }]));
        Assert.Throws<ArgumentException>(() =>
            new SequentialBacktestKernel().Replay(candles, [pivot with { RulesetVersion = 2 }]));
    }

    [Fact]
    public void Replay_WhenPivotTimelineDoesNotMatchCandleCloses_RejectsInput()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, [pivot with { OccurrenceTimeUtc = pivot.OccurrenceTimeUtc.AddMinutes(1) }]));
        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, [pivot with { ConfirmationIndex = 999 }]));
    }

    [Fact]
    public void Replay_WhenPivotTimestampsRepresentUtcInstantsWithNonZeroOffsets_RejectsInput()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
        var nonUtcPivot = pivot with
        {
            OccurrenceTimeUtc = pivot.OccurrenceTimeUtc.ToOffset(TimeSpan.FromHours(2)),
            ConfirmationTimeUtc = pivot.ConfirmationTimeUtc.ToOffset(TimeSpan.FromHours(2))
        };

        Assert.Throws<ArgumentException>(() =>
            new SequentialBacktestKernel().Replay(candles, [nonUtcPivot]));
    }

    [Fact]
    public void Replay_WhenPivotIdentityIsInvalidOrDuplicated_RejectsInput()
    {
        var candles = MinorPivotDetectorTests.Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, [pivot with { PivotId = Guid.NewGuid() }]));
        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, [pivot, pivot]));
    }

    [Fact]
    public void Replay_WhenMajorPivotGraphIsInvalid_RejectsInput()
    {
        var candles = new decimal[] { 10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8 }
            .Select((close, index) => MinorPivotDetectorTests.Candle(index, close + 1m, close - 1m, close))
            .ToArray();
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);
        var pivots = new JtPivotDetector().Detect(candles, parameters);
        var major = Assert.Single(pivots, pivot => pivot.Level == PivotLevel.Major && pivot.Kind == PivotKind.High);

        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, pivots.Select(pivot => pivot == major ? pivot with { BasePivotId = Guid.NewGuid() } : pivot).ToArray(), parameters));
        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, pivots.Select(pivot => pivot == major ? pivot with { PreviousOppositePivotId = major.BasePivotId } : pivot).ToArray(), parameters));
        Assert.Throws<ArgumentException>(() => new SequentialBacktestKernel().Replay(
            candles, pivots.Select(pivot => pivot == major ? pivot with { RetracementConfirmationTimeUtc = null } : pivot).ToArray(), parameters));
    }

    [Fact]
    public void Replay_WhenMajorConditionTimestampWasFabricated_RejectsInput()
    {
        var candles = new decimal[] { 10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8 }
            .Select((close, index) => MinorPivotDetectorTests.Candle(index, close + 1m, close - 1m, close))
            .ToArray();
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);
        var pivots = new JtPivotDetector().Detect(candles, parameters);
        var major = Assert.Single(pivots, pivot => pivot.Level == PivotLevel.Major);
        var fabricated = pivots.Select(pivot => pivot == major
            ? pivot with { MacdSignChangeTimeUtc = pivot.ConfirmationTimeUtc }
            : pivot).ToArray();

        Assert.Throws<ArgumentException>(() =>
            new SequentialBacktestKernel().Replay(candles, fabricated, parameters));
    }
}
