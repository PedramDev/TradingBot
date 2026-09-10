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
}
