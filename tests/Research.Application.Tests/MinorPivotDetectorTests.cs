using Research.Application.Pivots;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Tests;

public sealed class MinorPivotDetectorTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public void DetectMinor_WhenUniqueHighHasCompleteWindow_EmitsPivotHigh()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);

        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Equal(PivotKind.High, pivot.Kind);
        Assert.Equal(PivotLevel.Minor, pivot.Level);
        Assert.Equal(3, pivot.OccurrenceIndex);
        Assert.Equal(6, pivot.ConfirmationIndex);
        Assert.Equal(10m, pivot.Price);
    }

    [Fact]
    public void DetectMinor_WhenUniqueLowHasCompleteWindow_EmitsPivotLow()
    {
        var candles = Series([10, 10, 10, 10, 10, 10, 10], [9, 8, 7, 1, 6, 7, 8]);

        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Equal(PivotKind.Low, pivot.Kind);
        Assert.Equal(1m, pivot.Price);
    }

    [Fact]
    public void DetectMinor_WhenHighIsTiedInCompleteWindow_RejectsCandidate()
    {
        var candles = Series([1, 2, 10, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);

        Assert.Empty(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void DetectMinor_WhenLowIsTiedInCompleteWindow_RejectsCandidate()
    {
        var candles = Series([10, 10, 10, 10, 10, 10, 10], [5, 4, 1, 1, 3, 4, 5]);

        Assert.Empty(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void DetectMinor_WhenCandidateLacksLeftHistory_EmitsNothing()
    {
        var candles = Series([1, 10, 3, 2, 1, 1], [0, 0, 0, 0, 0, 0]);

        Assert.Empty(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void DetectMinor_WhenCandidateLacksRightHistoryAtEndOfData_EmitsNothing()
    {
        var candles = Series([1, 2, 3, 10, 4, 3], [0, 0, 0, 0, 0, 0]);

        Assert.Empty(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void Stream_WhenCandidateAwaitsRightWindow_KeepsItPendingAndDoesNotEmit()
    {
        var stream = new JtPivotStream(PivotParameters.Default);
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);

        foreach (var candle in candles.Take(6))
        {
            Assert.Empty(stream.Push(candle));
        }

        Assert.True(stream.PendingCandidateCount > 0);
        var pivot = Assert.Single(stream.Push(candles[6]));
        Assert.Equal(3, pivot.OccurrenceIndex);
    }

    [Fact]
    public void DetectMinor_WhenOutsideBarIsBothExtremes_EmitsNeitherKind()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, -1, -2, -10, -3, -2, -1]);

        Assert.Empty(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void DetectMinor_RecordsOccurrenceAndConfirmationFromTheirClosingCandles()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);

        var pivot = Assert.Single(new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));

        Assert.Equal(candles[3].CloseTimeUtc, pivot.OccurrenceTimeUtc);
        Assert.Equal(candles[6].CloseTimeUtc, pivot.ConfirmationTimeUtc);
    }

    [Fact]
    public void DetectMinor_RepeatedRunProducesSameDeterministicIdentityAndSequence()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        var detector = new JtPivotDetector();

        var first = detector.DetectMinor(candles, PivotParameters.Default);
        var second = detector.DetectMinor(candles, PivotParameters.Default);

        Assert.Equal(first, second);
        Assert.NotEqual(Guid.Empty, Assert.Single(first).PivotId);
    }

    [Fact]
    public void DetectMinor_WhenSequencesAreDuplicated_RejectsDataset()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]).ToArray();
        candles[4] = Candle(3, 4m, 0m, 2m);

        Assert.Throws<ArgumentException>(() => new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void DetectMinor_WhenClosingTimesAreOutOfOrder_RejectsDataset()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]).ToArray();
        candles[4] = new ResearchCandle("BTCUSDT", "M15", 4, Start, Start.AddMinutes(5), 2m, 4m, 0m, 2m, null);

        Assert.Throws<ArgumentException>(() => new JtPivotDetector().DetectMinor(candles, PivotParameters.Default));
    }

    [Fact]
    public void Detect_WhenCancellationIsRequested_StopsProcessing()
    {
        var candles = Series([1, 2, 3, 10, 4, 3, 2], [0, 0, 0, 0, 0, 0, 0]);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        Assert.Throws<OperationCanceledException>(() =>
            new JtPivotDetector().Detect(candles, PivotParameters.Default, cancellation.Token));
    }

    internal static IReadOnlyList<ResearchCandle> Series(int[] highs, int[] lows)
    {
        return highs.Select((high, index) => Candle(index, high, lows[index], Math.Clamp(1m, lows[index], high))).ToArray();
    }

    internal static ResearchCandle Candle(long sequence, decimal high, decimal low, decimal close)
    {
        var open = Start.AddMinutes(sequence * 15);
        return new ResearchCandle("BTCUSDT", "M15", sequence, open, open.AddMinutes(15), close, high, low, close, null);
    }
}
