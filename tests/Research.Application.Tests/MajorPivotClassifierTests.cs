using Research.Application.Pivots;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Tests;

public sealed class MajorPivotClassifierTests
{
    [Fact]
    public void Detect_WhenHighRetracesAndMacdChangesPositiveToNegative_EmitsMajorHigh()
    {
        var candles = PriceSeries([10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8]);
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);

        var pivots = new JtPivotDetector().Detect(candles, parameters);
        var major = Assert.Single(pivots, p => p.Level == PivotLevel.Major && p.Kind == PivotKind.High);
        var minor = Assert.Single(pivots, p => p.PivotId == major.BasePivotId);

        Assert.Equal(PivotLevel.Minor, minor.Level);
        Assert.NotNull(major.RetracementConfirmationTimeUtc);
        Assert.NotNull(major.MacdSignChangeTimeUtc);
        Assert.Equal(
            new[] { minor.ConfirmationTimeUtc, major.RetracementConfirmationTimeUtc.Value, major.MacdSignChangeTimeUtc.Value }.Max(),
            major.ConfirmationTimeUtc);
    }

    [Fact]
    public void Detect_WhenLowRetracesAndMacdChangesNegativeToPositive_EmitsMajorLow()
    {
        var candles = PriceSeries([10, 11, 12, 13, 14, 13, 12, 11, 10, 8, 6, 8, 10, 11, 12]);
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);

        var pivots = new JtPivotDetector().Detect(candles, parameters);
        var major = Assert.Single(pivots, p => p.Level == PivotLevel.Major && p.Kind == PivotKind.Low);

        Assert.NotNull(major.RetracementConfirmationTimeUtc);
        Assert.NotNull(major.MacdSignChangeTimeUtc);
    }

    [Fact]
    public void Detect_WhenPreviousOppositePivotIsMissing_LeavesPivotMinorOnly()
    {
        var candles = PriceSeries([6, 7, 8, 9, 12, 10, 8, 7]);
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);

        var pivots = new JtPivotDetector().Detect(candles, parameters);

        Assert.Contains(pivots, p => p.Level == PivotLevel.Minor && p.Kind == PivotKind.High);
        Assert.DoesNotContain(pivots, p => p.Level == PivotLevel.Major);
    }

    [Fact]
    public void Detect_WhenMacdHasInsufficientWarmup_LeavesPivotsMinorOnly()
    {
        var candles = PriceSeries([10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8]);
        var parameters = new PivotParameters(2, 2, 0.38m, 12, 26, 9);

        var pivots = new JtPivotDetector().Detect(candles, parameters);

        Assert.Contains(pivots, p => p.Level == PivotLevel.Minor);
        Assert.DoesNotContain(pivots, p => p.Level == PivotLevel.Major);
    }

    [Fact]
    public void Detect_WhenHistogramIsOnlyZero_ZeroDoesNotCountAsSignChange()
    {
        var candles = Enumerable.Range(0, 12)
            .Select(index => MinorPivotDetectorTests.Candle(index, index == 5 ? 12m : 11m, index == 2 ? 8m : 9m, 10m))
            .ToArray();
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);

        var pivots = new JtPivotDetector().Detect(candles, parameters);

        Assert.DoesNotContain(pivots, p => p.Level == PivotLevel.Major);
    }

    [Fact]
    public void CalculateHistogram_UsesSmaSeedAndTreatsZeroAsNeutral()
    {
        var histogram = MacdCalculator.CalculateHistogram([1m, 2m, 3m, 4m], 2, 3, 2);

        Assert.Null(histogram[0]);
        Assert.Null(histogram[1]);
        Assert.Null(histogram[2]);
        Assert.Equal(0m, histogram[3]);
    }

    [Fact]
    public void CalculateHistogram_WithKnownValues_ProducesExpectedPositiveThenNegativeValues()
    {
        var histogram = MacdCalculator.CalculateHistogram([1m, 2m, 3m, 5m, 4m], 2, 3, 2);

        Assert.Equal(0.083333333333m, histogram[3]!.Value, 12);
        Assert.Equal(-0.092592592593m, histogram[4]!.Value, 12);
    }

    [Fact]
    public void Detect_WithIdenticalDatasetAndConfiguration_ProducesIdenticalMinorAndMajorSequence()
    {
        var candles = PriceSeries([10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8]);
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);
        var detector = new JtPivotDetector();

        Assert.Equal(detector.Detect(candles, parameters), detector.Detect(candles, parameters));
    }

    [Fact]
    public void Replay_DoesNotExposeMajorPivotBeforeAllMajorConditionsAreConfirmed()
    {
        var candles = PriceSeries([10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8]);
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);
        var pivots = new JtPivotDetector().Detect(candles, parameters);
        var major = Assert.Single(pivots, pivot => pivot.Level == PivotLevel.Major && pivot.Kind == PivotKind.High);

        var frames = new Research.Application.Backtesting.SequentialBacktestKernel().Replay(candles, pivots, parameters);
        var confirmationPosition = Array.FindIndex(candles.ToArray(), candle => candle.Sequence == major.ConfirmationIndex);

        Assert.DoesNotContain(major, frames[confirmationPosition - 1].AvailablePivots);
        Assert.Contains(major, frames[confirmationPosition].AvailablePivots);
    }

    private static IReadOnlyList<ResearchCandle> PriceSeries(decimal[] closes)
    {
        return closes.Select((close, index) =>
            MinorPivotDetectorTests.Candle(index, close + 1m, close - 1m, close)).ToArray();
    }
}
