using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class SwingStructureAnalyzerTests
{
    [Fact]
    public void Analyze_DoesNotExposePivotBeforeRightWindowCloses()
    {
        var candles = CreateCandles((10m, 5m, 7m), (15m, 6m, 10m), (11m, 4m, 8m));
        var options = OneBarOptions();

        Assert.Empty(SwingStructureAnalyzer.Analyze(candles[..2], options).Swings);

        var swing = Assert.Single(
            SwingStructureAnalyzer.Analyze(candles, options).Swings,
            value => value.Side == SwingSide.High && value.Degree == SwingDegree.Micro);
        Assert.Equal(candles[1].CloseTimeUtc, swing.OccurredAtUtc);
        Assert.Equal(candles[2].CloseTimeUtc, swing.ConfirmedAtUtc);
        Assert.Equal(candles[2].CloseTimeUtc, swing.AvailableAtUtc);
        Assert.Equal(15m, swing.Price);
    }

    [Fact]
    public void Analyze_StrictTiesDoNotCreateSwings()
    {
        var candles = CreateCandles((10m, 5m, 7m), (12m, 3m, 8m), (12m, 3m, 8m));

        var result = SwingStructureAnalyzer.Analyze(candles, OneBarOptions());

        Assert.DoesNotContain(result.Swings, swing => swing.Degree == SwingDegree.Micro);
    }

    [Fact]
    public void Analyze_OutsideCandleCanCreateHighAndLowSwingAtSameConfirmation()
    {
        var candles = CreateCandles((10m, 5m, 7m), (12m, 3m, 8m), (11m, 4m, 8m));

        var swings = SwingStructureAnalyzer.Analyze(candles, OneBarOptions()).Swings
            .Where(swing => swing.Degree == SwingDegree.Micro)
            .ToArray();

        Assert.Collection(
            swings,
            high => Assert.Equal(SwingSide.High, high.Side),
            low => Assert.Equal(SwingSide.Low, low.Side));
        Assert.All(swings, swing => Assert.Equal(candles[2].CloseTimeUtc, swing.ConfirmedAtUtc));
    }

    [Fact]
    public void Analyze_ClassifiesHigherAndEqualHighsUsingTolerance()
    {
        var candles = CreateCandles(
            (10m, 5m, 7m),
            (15m, 6m, 10m),
            (11m, 4m, 8m),
            (17m, 6m, 10m),
            (12m, 4m, 8m),
            (17.5m, 6m, 10m),
            (11m, 4m, 8m));
        var options = OneBarOptions(equalTolerance: 0.5m);

        var highs = SwingStructureAnalyzer.Analyze(candles, options).Swings
            .Where(swing => swing is { Degree: SwingDegree.Micro, Side: SwingSide.High })
            .ToArray();

        Assert.Equal(SwingLabel.Unclassified, highs[0].Label);
        Assert.Equal(SwingLabel.HigherHigh, highs[1].Label);
        Assert.Equal(SwingLabel.EqualHigh, highs[2].Label);
    }

    [Fact]
    public void Analyze_WhenLatestHighIsHigherAndLowIsHigher_TransitionsToBull()
    {
        var candles = CreateBullStructureCandles();

        var result = SwingStructureAnalyzer.Analyze(candles[..6], OneBarOptions());

        var transition = Assert.Single(result.StateTransitions);
        Assert.Equal(StructureTrend.Bull, transition.State);
        Assert.Equal(candles[5].CloseTimeUtc, transition.AvailableAtUtc);
    }

    [Fact]
    public void Analyze_BullTrendClassifiesHighBreakAsBosAndLowBreakAsChoch()
    {
        var candles = CreateBullStructureCandles();

        var events = SwingStructureAnalyzer.Analyze(candles, OneBarOptions()).Events
            .Where(value => value.Kind != StructureEventKind.WickFalseBreakCandidate)
            .ToArray();

        Assert.Contains(events, value =>
            value.Kind == StructureEventKind.Bos && value.Direction == StructureDirection.Bullish);
        Assert.Contains(events, value =>
            value.Kind == StructureEventKind.Choch && value.Direction == StructureDirection.Bearish);
        Assert.All(events, value => Assert.Equal(value.Trigger.CloseTimeUtc, value.AvailableAtUtc));
    }

    [Fact]
    public void Analyze_BearTrendClassifiesLowBreakAsBosAndHighBreakAsChoch()
    {
        var candles = CreateCandles(
            (10m, 5m, 7m),
            (15m, 9m, 10m),
            (12m, 4m, 8m),
            (14m, 8m, 10m),
            (11m, 2m, 5m),
            (12m, 5m, 8m),
            (10m, 1m, 1m),
            (16m, 2m, 15m));

        var result = SwingStructureAnalyzer.Analyze(candles, OneBarOptions());

        Assert.Contains(result.StateTransitions, value => value.State == StructureTrend.Bear);
        Assert.Contains(result.Swings, value => value.Label == SwingLabel.LowerHigh);
        Assert.Contains(result.Swings, value => value.Label == SwingLabel.LowerLow);
        Assert.Contains(result.Events, value =>
            value.Kind == StructureEventKind.Bos && value.Direction == StructureDirection.Bearish);
        Assert.Contains(result.Events, value =>
            value.Kind == StructureEventKind.Choch && value.Direction == StructureDirection.Bullish);
    }

    [Fact]
    public void Analyze_WickPenetrationIsCandidateButBoundaryAndRepeatedCloseDoNotDuplicateBreak()
    {
        var candles = CreateCandles(
            (10m, 5m, 7m),
            (15m, 6m, 10m),
            (11m, 4m, 8m),
            (16m, 7m, 15m),
            (17m, 8m, 16m));
        var options = OneBarOptions(breakTolerance: 0m);

        var events = SwingStructureAnalyzer.Analyze(candles, options).Events;

        Assert.Contains(events, value =>
            value.Kind == StructureEventKind.WickFalseBreakCandidate &&
            value.Trigger == candles[3]);
        Assert.Single(events, value =>
            value.Direction == StructureDirection.Bullish &&
            value.Kind == StructureEventKind.UnclassifiedBreak);
    }

    [Fact]
    public void Analyze_BreakToleranceUsesStrictBoundaryAndAllowsRecurringWickCandidates()
    {
        var candles = CreateCandles(
            (10m, 5m, 7m),
            (15m, 6m, 10m),
            (11m, 4m, 8m),
            (17m, 7m, 16m),
            (18m, 8m, 16m),
            (18m, 9m, 16.1m));

        var bullishEvents = SwingStructureAnalyzer.Analyze(
                candles,
                OneBarOptions(breakTolerance: 1m))
            .Events
            .Where(value => value.Direction == StructureDirection.Bullish)
            .ToArray();

        Assert.Equal(2, bullishEvents.Count(value =>
            value.Kind == StructureEventKind.WickFalseBreakCandidate));
        var closeBreak = Assert.Single(bullishEvents, value =>
            value.Kind == StructureEventKind.UnclassifiedBreak);
        Assert.Equal(candles[5], closeBreak.Trigger);
    }

    [Fact]
    public void Analyze_WhenPricesAndToleranceUseDecimalExtremes_DoesNotOverflowBoundaries()
    {
        var candles = CreateCandles(
            (decimal.MaxValue - 1m, 1m, 7m),
            (decimal.MaxValue, 0m, 10m),
            (decimal.MaxValue - 1m, 1m, 8m));

        var exception = Record.Exception(() => SwingStructureAnalyzer.Analyze(
            candles,
            OneBarOptions(breakTolerance: decimal.MaxValue)));

        Assert.Null(exception);
    }

    [Theory]
    [InlineData(SwingDegree.Micro, 2)]
    [InlineData(SwingDegree.Minor, 5)]
    [InlineData(SwingDegree.Major, 10)]
    public void Analyze_DefaultWindowsConfirmEachDegreeAfterItsRightBars(
        SwingDegree degree,
        int sideBars)
    {
        var values = Enumerable.Repeat((High: 10m, Low: 5m, Close: 7m), (sideBars * 2) + 1)
            .ToArray();
        values[sideBars] = (20m, 1m, 7m);
        var candles = CreateCandles(values);

        var swings = SwingStructureAnalyzer.Analyze(candles).Swings
            .Where(value => value.Degree == degree)
            .ToArray();

        Assert.Collection(
            swings,
            high =>
            {
                Assert.Equal(SwingSide.High, high.Side);
                Assert.Equal(candles[^1].CloseTimeUtc, high.ConfirmedAtUtc);
            },
            low =>
            {
                Assert.Equal(SwingSide.Low, low.Side);
                Assert.Equal(candles[^1].CloseTimeUtc, low.ConfirmedAtUtc);
            });
    }

    [Fact]
    public void Analyze_WhenFutureCandlesAreAppended_DoesNotRewriteConfirmedPrefix()
    {
        var candles = CreateBullStructureCandles();
        var options = OneBarOptions();

        var prefix = SwingStructureAnalyzer.Analyze(candles[..6], options);
        var complete = SwingStructureAnalyzer.Analyze(candles, options);

        Assert.Equal(prefix.Swings, complete.Swings.Take(prefix.Swings.Count));
        Assert.Equal(prefix.StateTransitions, complete.StateTransitions.Take(prefix.StateTransitions.Count));
        Assert.Equal(
            prefix.Events,
            complete.Events.Where(value => value.AvailableAtUtc <= candles[5].CloseTimeUtc));
        Assert.Equal(
            SwingStructureAnalyzer.Analyze(candles, options).Events,
            SwingStructureAnalyzer.Analyze(candles, options).Events);
    }

    [Fact]
    public void Analyze_UsesAllDefaultDegreesAndRecordsVersionAndOptions()
    {
        var options = new SwingStructureOptions();

        var result = SwingStructureAnalyzer.Analyze([], options);

        Assert.Empty(result.Swings);
        Assert.Equal("P2.SWING_STRUCTURE.V1", result.DefinitionVersion);
        Assert.Same(options, result.Options);
        Assert.Equal(new SwingWindow(2, 2), options.MicroWindow);
        Assert.Equal(new SwingWindow(5, 5), options.MinorWindow);
        Assert.Equal(new SwingWindow(10, 10), options.MajorWindow);
        Assert.Equal(SwingDegree.Minor, options.StructureDegree);
    }

    [Fact]
    public void Analyze_ReturnsReadOnlyCollections()
    {
        var result = SwingStructureAnalyzer.Analyze(
            CreateCandles((10m, 5m, 7m), (15m, 3m, 8m), (11m, 4m, 8m)),
            OneBarOptions());

        Assert.True(((ICollection<SwingPoint>)result.Swings).IsReadOnly);
        Assert.True(((ICollection<StructureStateTransition>)result.StateTransitions).IsReadOnly);
        Assert.True(((ICollection<StructureEvent>)result.Events).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<SwingPoint>)result.Swings).Add(result.Swings[0]));
    }

    [Fact]
    public void Analyze_WhenSeriesIsInvalid_RejectsWithoutRepair()
    {
        var candles = CreateCandles((10m, 5m, 7m), (15m, 6m, 10m), (11m, 4m, 8m));
        var otherInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");

        Assert.Throws<ArgumentNullException>(() => SwingStructureAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() => SwingStructureAnalyzer.Analyze([candles[0], candles[2]]));
        Assert.Throws<ArgumentException>(() => SwingStructureAnalyzer.Analyze([candles[0], candles[1], candles[1]]));
        Assert.Throws<ArgumentException>(() => SwingStructureAnalyzer.Analyze([candles[1], candles[0]]));
        Assert.Throws<ArgumentException>(() => SwingStructureAnalyzer.Analyze([
            candles[0],
            CreateCandle(1, 15m, 6m, 10m, instrument: otherInstrument)]));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void SwingWindow_WhenEitherSideIsNotPositive_RejectsIt(int left, int right)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwingWindow(left, right));
    }

    [Fact]
    public void SwingStructureOptions_WhenToleranceIsNegative_RejectsIt()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwingStructureOptions(equalTolerance: -0.1m));
        Assert.Throws<ArgumentOutOfRangeException>(() => new SwingStructureOptions(breakTolerance: -0.1m));
    }

    [Fact]
    public void SwingStructureOptions_WhenAWindowIsDefaultValue_RejectsIt()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SwingStructureOptions(microWindow: default(SwingWindow)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SwingStructureOptions(minorWindow: default(SwingWindow)));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new SwingStructureOptions(majorWindow: default(SwingWindow)));
    }

    private static SwingStructureOptions OneBarOptions(
        decimal equalTolerance = 0m,
        decimal breakTolerance = 0m) =>
        new(
            microWindow: new SwingWindow(1, 1),
            minorWindow: new SwingWindow(1, 1),
            majorWindow: new SwingWindow(1, 1),
            structureDegree: SwingDegree.Micro,
            equalTolerance: equalTolerance,
            breakTolerance: breakTolerance);

    private static Candle[] CreateBullStructureCandles() =>
        CreateCandles(
            (10m, 5m, 7m),
            (15m, 9m, 10m),
            (12m, 4m, 8m),
            (17m, 10m, 12m),
            (13m, 6m, 9m),
            (14m, 8m, 12m),
            (19m, 9m, 18m),
            (18m, 2m, 3m));

    private static Candle[] CreateCandles(params (decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
            CreateCandle(index, value.High, value.Low, value.Close)).ToArray();

    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        int index,
        decimal high,
        decimal low,
        decimal close,
        Instrument? instrument = null)
    {
        var openTime = Start.AddMinutes(index * 15);
        return new Candle(
            instrument ?? Instrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            close,
            high,
            low,
            close,
            1m,
            new DataProviderId("BINANCE"),
            "V1");
    }
}
