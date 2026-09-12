using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class SpikeDisplacementBoundaryTests
{
    [Fact]
    public void Options_InvalidThresholdsLookbacksAndHorizonAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(minimumRangeAtr: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(minimumBodyAtr: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(minimumBodyRange: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(minimumBodyRange: 1.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SpikeDisplacementOptions(minimumDirectionalCloseLocation: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SpikeDisplacementOptions(minimumDirectionalCloseLocation: 1.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(speedLookbackBars: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(minimumSpeedAtr: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(breakoutLookbackBars: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SpikeDisplacementOptions(followThroughHorizonBars: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new SpikeDisplacementOptions(minimumFollowThroughAtr: -0.1m));
    }

    [Fact]
    public void Analyze_InvalidStreamsAreRejectedWithoutRepair()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (10m, 13m, 9.5m, 12.5m),
            (12m, 12.5m, 11.5m, 12m));
        var otherInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");

        Assert.Throws<ArgumentNullException>(() => SpikeDisplacementAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() => SpikeDisplacementAnalyzer.Analyze([candles[0], candles[2]]));
        Assert.Throws<ArgumentException>(() => SpikeDisplacementAnalyzer.Analyze([candles[0], candles[1], candles[1]]));
        Assert.Throws<ArgumentException>(() => SpikeDisplacementAnalyzer.Analyze([candles[1], candles[0]]));
        Assert.Throws<ArgumentException>(() => SpikeDisplacementAnalyzer.Analyze([
            candles[0],
            CreateCandle(1, 10m, 13m, 9.5m, 12.5m, instrument: otherInstrument)]));
        Assert.Throws<ArgumentException>(() => SpikeDisplacementAnalyzer.Analyze([
            candles[0],
            CreateCandle(1, 10m, 13m, 9.5m, 12.5m, provider: new DataProviderId("OTHER"))]));
    }

    [Fact]
    public void Analyze_EmptyInputReturnsVersionedReadOnlyResultWithEffectiveOptions()
    {
        var options = Options(minimumFollowThroughAtr: 1m / 3m);

        var result = SpikeDisplacementAnalyzer.Analyze([], options);

        Assert.Same(options, result.Options);
        Assert.Equal(SpikeDisplacementResult.CurrentDefinitionVersion, result.DefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, result.CandleFeatureDefinitionVersion);
        Assert.Equal(SwingStructureResult.CurrentDefinitionVersion, result.SwingDefinitionVersion);
        Assert.Equal(GapImbalanceResult.CurrentDefinitionVersion, result.GapDefinitionVersion);
        Assert.Empty(result.Spikes);
        Assert.Empty(result.Displacements);
        Assert.Empty(result.Events);
        Assert.True(((ICollection<SpikeObservation>)result.Spikes).IsReadOnly);
        Assert.True(((ICollection<DisplacementSnapshot>)result.Displacements).IsReadOnly);
        Assert.True(((ICollection<DisplacementLifecycleEvent>)result.Events).IsReadOnly);
    }

    [Fact]
    public void Analyze_NonEmptyOutputsAreReadOnlyAndRetainFrozenSourceValues()
    {
        var candles = BullishCandidateCandles();
        var options = Options();

        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);
        var spike = Assert.Single(result.Spikes);
        var snapshot = Assert.Single(result.Displacements);

        Assert.Same(options, result.Options);
        Assert.Equal(3.5m, snapshot.Candidate.SourceAtr);
        Assert.Equal(11.25m, snapshot.Candidate.SourceBodyMidpoint);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<SpikeObservation>)result.Spikes).Add(spike));
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<DisplacementSnapshot>)result.Displacements).Add(snapshot));
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<DisplacementLifecycleEvent>)result.Events).Add(result.Events[0]));
    }

    [Fact]
    public void Analyze_AttachesSameDirectionBosAndChochWithoutUsingThemAsGates()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (12m, 17m, 10m, 12m),
            (9m, 13m, 6m, 9m),
            (12m, 14m, 8m, 12m),
            (12m, 19m, 9m, 18m),
            (12m, 18m, 2m, 3m));
        var options = Options(
            minimumRangeAtr: 0m,
            minimumBodyAtr: 0m,
            minimumBodyRange: 0.1m,
            minimumDirectionalCloseLocation: 0m,
            minimumSpeedAtr: 0m,
            minimumFollowThroughAtr: 0m);

        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);

        var bos = Assert.Single(result.Displacements, value => value.Candidate.Source == candles[6]);
        var choch = Assert.Single(result.Displacements, value => value.Candidate.Source == candles[7]);
        Assert.True(bos.Candidate.HasSameDirectionBos);
        Assert.False(bos.Candidate.HasSameDirectionChoch);
        Assert.True(choch.Candidate.HasSameDirectionChoch);
        Assert.False(choch.Candidate.HasSameDirectionBos);
    }

    [Fact]
    public void Analyze_EventsUseDeterministicAvailabilityCandidateAndKindOrdering()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (10m, 13m, 9.5m, 12.5m),
            (12.5m, 13m, 11.5m, 12m),
            (12m, 12.5m, 8m, 8.5m));

        var result = SpikeDisplacementAnalyzer.Analyze(candles, Options());
        var expected = result.Events
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Candidate.CandidateId)
            .ThenBy(value => value.Kind)
            .ToArray();

        Assert.Equal(expected, result.Events);
        Assert.Equal(2, result.Displacements.Count);
        Assert.Equal(DisplacementEventKind.Failed, result.Events[1].Kind);
        Assert.Equal(DisplacementEventKind.Created, result.Events[2].Kind);
    }

    [Fact]
    public void Analyze_RepeatedRunsAreLogicallyIdentical()
    {
        var candles = BullishCandidateCandles()
            .Concat(CreateCandlesAt(2,
                (12m, 12.5m, 11.5m, 12m),
                (14m, 14.5m, 12m, 14.25m)))
            .ToArray();
        var options = Options();

        var first = SpikeDisplacementAnalyzer.Analyze(candles, options);
        var second = SpikeDisplacementAnalyzer.Analyze(candles, options);

        Assert.Equal(first.Spikes, second.Spikes);
        Assert.Equal(first.Displacements, second.Displacements);
        Assert.Equal(first.Events, second.Events);
    }

    [Fact]
    public void Analyze_DecimalExtremesAndExactFractionThresholdsDoNotOverflowOrLoseBoundary()
    {
        var maximum = decimal.MaxValue;
        var candles = CreateCandles(
            (maximum - 10m, maximum - 8m, maximum - 12m, maximum - 10m),
            (maximum - 10m, maximum, maximum - 11m, maximum - 1m));
        var options = Options(
            minimumRangeAtr: 1m,
            minimumBodyAtr: 9m / 11m,
            minimumBodyRange: 9m / 11m,
            minimumDirectionalCloseLocation: 10m / 11m,
            minimumSpeedAtr: 9m / 11m);

        var exception = Record.Exception(() => SpikeDisplacementAnalyzer.Analyze(candles, options));
        Assert.Null(exception);
        var result = SpikeDisplacementAnalyzer.Analyze(candles, options);
        Assert.Single(result.Spikes);
        Assert.Single(result.Displacements);
    }

    private static SpikeDisplacementOptions Options(
        decimal minimumRangeAtr = 0.7m,
        decimal minimumBodyAtr = 0.5m,
        decimal minimumBodyRange = 0.5m,
        decimal minimumDirectionalCloseLocation = 0.7m,
        decimal minimumSpeedAtr = 0.5m,
        decimal minimumFollowThroughAtr = 0.5m) => new(
            featureOptions: new CandleFeatureOptions(1, 1),
            swingOptions: OneBarSwingOptions(),
            minimumRangeAtr: minimumRangeAtr,
            minimumBodyAtr: minimumBodyAtr,
            minimumBodyRange: minimumBodyRange,
            minimumDirectionalCloseLocation: minimumDirectionalCloseLocation,
            speedLookbackBars: 1,
            minimumSpeedAtr: minimumSpeedAtr,
            breakoutLookbackBars: 1,
            followThroughHorizonBars: 2,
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
        new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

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
