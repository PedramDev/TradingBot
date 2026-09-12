using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class SpikeDisplacementAnalyzerTests
{
    [Fact]
    public void Analyze_DirectionalCandleMeetingInclusiveShapeThresholdsCreatesBullishSpike()
    {
        var candles = CreateCandles(
            (10m, 10.5m, 9.5m, 10m),
            (10m, 10.5m, 9.5m, 10m),
            (7.5m, 13m, 7m, 12.5m));
        var options = new SpikeDisplacementOptions(
            featureOptions: new CandleFeatureOptions(3, 1),
            minimumRangeAtr: 2.25m,
            minimumBodyAtr: 1.875m,
            minimumBodyRange: 5m / 6m,
            minimumDirectionalCloseLocation: 5.5m / 6m);

        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);

        var spike = Assert.Single(result.Spikes);
        Assert.Equal(SpikeDirection.Bullish, spike.Direction);
        Assert.Equal(candles[2], spike.Source);
        Assert.Equal(candles[2].CloseTimeUtc, spike.AvailableAtUtc);
        Assert.Equal(2.25m, spike.RangeAtr.Value);
        Assert.Equal(1.875m, spike.BodyAtr.Value);
        Assert.Equal(5m / 6m, spike.BodyRange.Value);
        Assert.Equal(5.5m / 6m, spike.DirectionalCloseLocation.Value);
    }

    [Fact]
    public void Analyze_BearishCandleUsesDirectionalMetricsAndCreatesCandidateAtInclusiveSpeedBoundary()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (10m, 10.5m, 7m, 7.5m));
        var options = CandidateOptions(minimumSpeedAtr: 2.5m / 3.5m);

        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);

        var spike = Assert.Single(result.Spikes);
        Assert.Equal(SpikeDirection.Bearish, spike.Direction);
        Assert.Equal(2.5m / 3.5m, spike.BodyAtr.Value);
        Assert.Equal(2.5m / 3.5m, spike.BodyRange.Value);
        Assert.Equal(3m / 3.5m, spike.DirectionalCloseLocation.Value);
        var displacement = Assert.Single(result.Displacements);
        Assert.Equal(2.5m / 3.5m, displacement.Candidate.SpeedAtr.Value);
        Assert.Equal(DisplacementLifecycleState.Pending, displacement.State);
    }

    [Fact]
    public void Analyze_DojiZeroRangeAndAtrWarmupCannotQualify()
    {
        var doji = CreateCandles((10m, 12m, 8m, 10m));
        var zeroRange = CreateCandles((10m, 10m, 10m, 10m));
        var warmup = CreateCandles((10m, 13m, 9m, 12.5m));

        Assert.Empty(SpikeDisplacementAnalyzer.Analyze(doji, CandidateOptions()).Spikes);
        Assert.Empty(SpikeDisplacementAnalyzer.Analyze(zeroRange, CandidateOptions()).Spikes);
        Assert.Empty(SpikeDisplacementAnalyzer.Analyze(
            warmup,
            CandidateOptions(featureOptions: new CandleFeatureOptions(2, 1))).Spikes);
    }

    [Fact]
    public void Analyze_SpikeWithoutRequiredSpeedOrStrictBreakoutIsNotDisplacement()
    {
        var noSpeed = CreateCandles(
            (12m, 12.5m, 11.5m, 12m),
            (9m, 11.5m, 9m, 11m));
        var breakoutEquality = CreateCandles(
            (10m, 11m, 9m, 10m),
            (9.5m, 11.5m, 9m, 11m));

        var noSpeedResult = SpikeDisplacementAnalyzer.Analyze(
            noSpeed,
            CandidateOptions(minimumSpeedAtr: 0m));
        var equalityResult = SpikeDisplacementAnalyzer.Analyze(
            breakoutEquality,
            CandidateOptions(minimumSpeedAtr: 0m));

        Assert.Single(noSpeedResult.Spikes);
        Assert.Empty(noSpeedResult.Displacements);
        Assert.Single(equalityResult.Spikes);
        Assert.Empty(equalityResult.Displacements);
    }

    [Fact]
    public void Analyze_DirectionalSpeedUsesExactlyConfiguredEarlierClose()
    {
        var candles = CreateCandles(
            (12m, 12.5m, 11.5m, 12m),
            (10m, 10.5m, 9.5m, 10m),
            (10m, 12m, 9m, 11.5m));
        var options = CandidateOptions(
            speedLookbackBars: 2,
            minimumSpeedAtr: 0m,
            breakoutLookbackBars: 1);

        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);

        Assert.Single(result.Spikes);
        Assert.Empty(result.Displacements);
    }

    [Fact]
    public void Analyze_CandidateDoesNotRequireStructureOrGapMetadata()
    {
        var candles = BullishCandidateCandles();

        var result = SpikeDisplacementAnalyzer.Analyze(candles, CandidateOptions());

        var candidate = Assert.Single(result.Displacements).Candidate;
        Assert.False(candidate.HasSameDirectionBos);
        Assert.False(candidate.HasSameDirectionChoch);
        Assert.False(candidate.CreatesSameDirectionGap);
        Assert.Equal(candles[1].CloseTimeUtc, candidate.AvailableAtUtc);
        Assert.Equal(DisplacementEventKind.Created, Assert.Single(result.Events).Kind);
    }

    [Fact]
    public void Analyze_StrictP5GapIsAttachedAsIndependentSameDirectionMetadata()
    {
        var candles = CreateCandles(
            (9.5m, 10m, 9m, 9.5m),
            (10m, 10.5m, 9.5m, 10m),
            (11m, 13.5m, 11m, 13m));

        var result = SpikeDisplacementAnalyzer.Analyze(candles, CandidateOptions());

        var candidate = Assert.Single(result.Displacements).Candidate;
        Assert.True(candidate.CreatesSameDirectionGap);
        Assert.False(candidate.HasSameDirectionBos);
        Assert.False(candidate.HasSameDirectionChoch);
    }

    [Fact]
    public void Analyze_ConfirmsOnlyAtFirstQualifyingLaterCloseIncludingEquality()
    {
        var candles = BullishCandidateCandles()
            .Concat(CreateCandlesAt(2,
                (12.4m, 13m, 12m, 12.6m),
                (14m, 14.5m, 12m, 14.25m)))
            .ToArray();

        var result = SpikeDisplacementAnalyzer.Analyze(candles, CandidateOptions());

        var first = result.Displacements.Single(value => value.Candidate.Source == candles[1]);
        Assert.Equal(DisplacementLifecycleState.Confirmed, first.State);
        Assert.Equal(candles[3].CloseTimeUtc, first.TerminalAtUtc);
        var terminal = Assert.Single(result.Events, value =>
            value.Candidate.CandidateId == first.Candidate.CandidateId &&
            value.Kind == DisplacementEventKind.Confirmed);
        Assert.Equal(candles[3], terminal.Trigger);
        Assert.DoesNotContain(result.Events, value =>
            value.Candidate.CandidateId == first.Candidate.CandidateId &&
            value.AvailableAtUtc == candles[1].CloseTimeUtc &&
            value.Kind == DisplacementEventKind.Confirmed);
    }

    [Fact]
    public void Analyze_CompleteHorizonFailsAndUsesStrictFrozenMidpointForExhaustion()
    {
        var equalityCandles = BullishCandidateCandles()
            .Concat(CreateCandlesAt(2,
                (12m, 12.5m, 11.5m, 12m),
                (11.2m, 11.5m, 11m, 11.25m)))
            .ToArray();
        var crossedCandles = equalityCandles.ToArray();
        crossedCandles[^1] = CreateCandle(3, 11.2m, 11.5m, 11m, 11.24m);

        var equality = SpikeDisplacementAnalyzer.Analyze(equalityCandles, CandidateOptions());
        var crossed = SpikeDisplacementAnalyzer.Analyze(crossedCandles, CandidateOptions());

        var equalitySnapshot = equality.Displacements.Single(value => value.Candidate.Source == equalityCandles[1]);
        Assert.Equal(DisplacementLifecycleState.Failed, equalitySnapshot.State);
        Assert.False(equalitySnapshot.IsExhaustionCandidate);
        Assert.Equal(equalityCandles[3].CloseTimeUtc, equalitySnapshot.TerminalAtUtc);
        var crossedSnapshot = crossed.Displacements.Single(value => value.Candidate.Source == crossedCandles[1]);
        Assert.True(crossedSnapshot.IsExhaustionCandidate);
        Assert.True(Assert.Single(crossed.Events, value =>
            value.Candidate.CandidateId == crossedSnapshot.Candidate.CandidateId &&
            value.Kind == DisplacementEventKind.Failed).IsExhaustionCandidate);
    }

    [Fact]
    public void Analyze_IncompleteHorizonRemainsPendingWithoutBackdatedFailure()
    {
        var candles = BullishCandidateCandles()
            .Concat(CreateCandlesAt(2, (12m, 12.5m, 11.5m, 12m)))
            .ToArray();

        var result = SpikeDisplacementAnalyzer.Analyze(candles, CandidateOptions());

        var snapshot = result.Displacements.Single(value => value.Candidate.Source == candles[1]);
        Assert.Equal(DisplacementLifecycleState.Pending, snapshot.State);
        Assert.Null(snapshot.TerminalAtUtc);
        Assert.DoesNotContain(result.Events, value =>
            value.Candidate.CandidateId == snapshot.Candidate.CandidateId &&
            value.Kind == DisplacementEventKind.Failed);
    }

    [Fact]
    public void Analyze_AppendingFutureCandlesPreservesPriorObservationsAndEvents()
    {
        var full = BullishCandidateCandles()
            .Concat(CreateCandlesAt(2,
                (12m, 12.5m, 11.5m, 12m),
                (14m, 14.5m, 12m, 14.25m)))
            .ToArray();
        var options = CandidateOptions();

        var prefix = SpikeDisplacementAnalyzer.Analyze(full[..3], options);
        var complete = SpikeDisplacementAnalyzer.Analyze(full, options);
        var prefixClose = full[2].CloseTimeUtc;

        Assert.Equal(prefix.Spikes, complete.Spikes.Where(value => value.AvailableAtUtc <= prefixClose));
        Assert.Equal(prefix.Events, complete.Events.Where(value => value.AvailableAtUtc <= prefixClose));
        Assert.Equal(
            prefix.Displacements.Select(value => value.Candidate),
            complete.Displacements
                .Select(value => value.Candidate)
                .Where(value => value.AvailableAtUtc <= prefixClose));
    }

    private static SpikeDisplacementOptions CandidateOptions(
        CandleFeatureOptions? featureOptions = null,
        int speedLookbackBars = 1,
        decimal minimumSpeedAtr = 0.5m,
        int breakoutLookbackBars = 1,
        int followThroughHorizonBars = 2,
        decimal minimumFollowThroughAtr = 0.5m) => new(
            featureOptions: featureOptions ?? new CandleFeatureOptions(1, 1),
            swingOptions: OneBarSwingOptions(),
            minimumRangeAtr: 0.7m,
            minimumBodyAtr: 0.5m,
            minimumBodyRange: 0.5m,
            minimumDirectionalCloseLocation: 0.7m,
            speedLookbackBars: speedLookbackBars,
            minimumSpeedAtr: minimumSpeedAtr,
            breakoutLookbackBars: breakoutLookbackBars,
            followThroughHorizonBars: followThroughHorizonBars,
            minimumFollowThroughAtr: minimumFollowThroughAtr);

    private static SwingStructureOptions OneBarSwingOptions() => new(
        microWindow: new SwingWindow(1, 1),
        minorWindow: new SwingWindow(1, 1),
        majorWindow: new SwingWindow(1, 1),
        structureDegree: SwingDegree.Micro);

    private static Candle[] BullishCandidateCandles() => CreateCandles(
        (10m, 11m, 9m, 10m),
        (10m, 13m, 9.5m, 12.5m));

    private static readonly DateTimeOffset Start =
        new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        CreateCandlesAt(0, values);

    private static Candle[] CreateCandlesAt(
        int startIndex,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
            CreateCandle(startIndex + index, value.Open, value.High, value.Low, value.Close)).ToArray();

    private static Candle CreateCandle(
        int index,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        Instrument? instrument = null,
        DataProviderId? provider = null)
    {
        var openTime = Start.AddMinutes(index * 15);
        return new Candle(
            instrument ?? Instrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            open,
            high,
            low,
            close,
            1m,
            provider ?? new DataProviderId("BINANCE"),
            "V1");
    }
}
