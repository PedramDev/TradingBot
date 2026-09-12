using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class LiquiditySweepBoundaryTests
{
    [Fact]
    public void Analyze_LowLevelWickBeyondAndStrictCloseBackSweeps()
    {
        var candles = Candles(
            (10m, 11m, 9m, 10m),
            (6m, 10m, 5m, 6m),
            (9m, 11m, 8m, 9m),
            (6m, 7m, 4m, 6m));

        var result = LiquiditySweepAnalyzer.Analyze(candles, Options());
        var low = Assert.Single(result.Levels, value =>
            value.Level is { Kind: LiquidityLevelKind.SwingLow, LowerBound: 5m });

        Assert.Equal(LiquidityLevelState.Swept, low.State);
        Assert.Equal(candles[3].CloseTimeUtc, low.TerminalAtUtc);
    }

    [Fact]
    public void Analyze_StrictCloseBeyondHighAndLowLevelsBreaks()
    {
        var highCandles = Candles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (15m, 16m, 14m, 16m));
        var lowCandles = Candles(
            (10m, 11m, 9m, 10m),
            (6m, 10m, 5m, 6m),
            (9m, 11m, 8m, 9m),
            (5m, 6m, 4m, 4m));

        var high = Assert.Single(
            LiquiditySweepAnalyzer.Analyze(highCandles, Options()).Levels,
            value => value.Level is { Kind: LiquidityLevelKind.SwingHigh, LowerBound: 15m });
        var low = Assert.Single(
            LiquiditySweepAnalyzer.Analyze(lowCandles, Options()).Levels,
            value => value.Level is { Kind: LiquidityLevelKind.SwingLow, LowerBound: 5m });

        Assert.Equal(LiquidityLevelState.Broken, high.State);
        Assert.Equal(LiquidityLevelState.Broken, low.State);
    }

    [Fact]
    public void Analyze_ToleranceEqualityAndCloseBackEqualityAreNeutral()
    {
        var candles = Candles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (15m, 16m, 14m, 15m));

        var level = Assert.Single(
            LiquiditySweepAnalyzer.Analyze(candles, Options(1m)).Levels,
            value => value.Level is { Kind: LiquidityLevelKind.SwingHigh, LowerBound: 15m });

        Assert.Equal(LiquidityLevelState.Active, level.State);
        Assert.Null(level.TerminalAtUtc);
    }

    [Fact]
    public void Analyze_WickBeyondPoolWithCloseInsideRangeIsNeutral()
    {
        var candles = Candles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15.5m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (15m, 17m, 14m, 15.25m));
        var options = Options(equalTolerance: 0.5m);

        var pool = Assert.Single(
            LiquiditySweepAnalyzer.Analyze(candles, options).Levels,
            value => value.Level.Kind == LiquidityLevelKind.EqualHighPool);

        Assert.Equal(LiquidityLevelState.Active, pool.State);
    }

    [Fact]
    public void Analyze_PartialAndMisalignedUtcDaysDoNotCreatePreviousDayLevels()
    {
        var partial = BuildFlatCandles(Start, 95, Timeframe.M15);
        var misaligned = BuildFlatCandles(Start.AddMinutes(15), 96, Timeframe.M15);
        var nonDivisor = BuildFlatCandles(Start, 7, Timeframe.FromMinutes(239));

        AssertNoPreviousDay(partial);
        AssertNoPreviousDay(misaligned);
        AssertNoPreviousDay(nonDivisor);
    }

    [Fact]
    public void Analyze_TerminalLevelIgnoresLaterCandles()
    {
        var candles = Candles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m),
            (16m, 18m, 14m, 18m));

        var result = LiquiditySweepAnalyzer.Analyze(candles, Options());
        var level = Assert.Single(result.Levels, value =>
            value.Level is { Kind: LiquidityLevelKind.SwingHigh, LowerBound: 15m });
        var terminalEvents = result.Events.Where(value =>
            value.LiquidityLevelId == level.Level.LiquidityLevelId &&
            value.Kind is LiquidityEventKind.Swept or LiquidityEventKind.Broken);

        Assert.Equal(LiquidityLevelState.Swept, level.State);
        Assert.Single(terminalEvents);
        Assert.Equal(candles[3].CloseTimeUtc, level.TerminalAtUtc);
    }

    [Fact]
    public void Analyze_InvalidInputsAndOptionsAreRejected()
    {
        var candles = Candles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new LiquiditySweepOptions(penetrationTolerance: -0.01m));
        Assert.Throws<ArgumentNullException>(() => LiquiditySweepAnalyzer.Analyze(null!));
        Assert.Throws<ArgumentException>(() =>
            LiquiditySweepAnalyzer.Analyze([candles[0], candles[2]], Options()));
        Assert.Throws<ArgumentException>(() =>
            LiquiditySweepAnalyzer.Analyze([candles[0], candles[1], candles[1]], Options()));
    }

    [Fact]
    public void Analyze_IsRepeatableReadOnlyVersionedAndPrefixInvariant()
    {
        var candles = Candles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 11m, 9m, 10m),
            (14m, 16m, 13m, 14m));
        var options = Options();

        var prefix = LiquiditySweepAnalyzer.Analyze(candles[..5], options);
        var full = LiquiditySweepAnalyzer.Analyze(candles, options);
        var repeated = LiquiditySweepAnalyzer.Analyze(candles, options);
        var cutoff = candles[4].CloseTimeUtc;

        Assert.Equal("P6.LIQUIDITY_SWEEP.V1", full.DefinitionVersion);
        Assert.Equal("P2.SWING_STRUCTURE.V1", full.SwingDefinitionVersion);
        Assert.Same(options, full.Options);
        Assert.IsAssignableFrom<IReadOnlyList<LiquidityLevelSnapshot>>(full.Levels);
        Assert.IsNotAssignableFrom<List<LiquidityLevelSnapshot>>(full.Levels);
        Assert.True(((ICollection<LiquidityLevelSnapshot>)full.Levels).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<LiquidityLevelSnapshot>)full.Levels).Add(full.Levels[0]));
        Assert.IsAssignableFrom<IReadOnlyList<LiquidityLifecycleEvent>>(full.Events);
        Assert.IsNotAssignableFrom<List<LiquidityLifecycleEvent>>(full.Events);
        Assert.True(((ICollection<LiquidityLifecycleEvent>)full.Events).IsReadOnly);
        Assert.Throws<NotSupportedException>(() =>
            ((ICollection<LiquidityLifecycleEvent>)full.Events).Add(full.Events[0]));
        Assert.Equal(prefix.Events.Select(Project), full.Events.Where(value => value.AvailableAtUtc <= cutoff).Select(Project));
        Assert.Equal(full.Events.Select(Project), repeated.Events.Select(Project));
        Assert.Equal(
            full.Events.Select(value => (value.AvailableAtUtc, value.LiquidityLevelId, value.Kind)),
            full.Events.OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.LiquidityLevelId)
                .ThenBy(value => value.Kind)
                .Select(value => (value.AvailableAtUtc, value.LiquidityLevelId, value.Kind)));
    }

    [Fact]
    public void Analyze_EqualLowPoolExtendsThenTerminatesAndLaterEqualityCreatesNewPool()
    {
        var candles = Candles(
            (9m, 10m, 8m, 9m),
            (6m, 10m, 5m, 6m),
            (9m, 10m, 8m, 9m),
            (6m, 10m, 4.5m, 6m),
            (9m, 10m, 8m, 9m),
            (6m, 10m, 4.75m, 6m),
            (9m, 10m, 8m, 9m),
            (6m, 10m, 3m, 6m),
            (6m, 10m, 3m, 6m),
            (9m, 10m, 8m, 9m),
            (6m, 10m, 4.75m, 6m),
            (9m, 10m, 8m, 9m));
        var result = LiquiditySweepAnalyzer.Analyze(
            candles,
            Options(equalTolerance: 0.75m));
        var pools = result.Levels
            .Where(value => value.Level.Kind == LiquidityLevelKind.EqualLowPool)
            .OrderBy(value => value.Level.CreatedAtUtc)
            .ToArray();

        Assert.Collection(
            pools,
            terminal =>
            {
                Assert.Equal(3, terminal.Level.SourceSwings.Count);
                Assert.Equal(LiquidityLevelState.Swept, terminal.State);
                var terminalEvent = Assert.Single(result.Events, value =>
                    value.LiquidityLevelId == terminal.Level.LiquidityLevelId &&
                    value.Kind == LiquidityEventKind.Swept);
                Assert.Equal(4.5m, terminalEvent.LowerBound);
                Assert.Equal(5m, terminalEvent.UpperBound);
                Assert.Equal(3, terminalEvent.SourceCount);
            },
            later =>
            {
                Assert.Equal(2, later.Level.SourceSwings.Count);
                Assert.Equal(LiquidityLevelState.Active, later.State);
            });
    }

    [Fact]
    public void Analyze_MidnightSpanningCandlesAreRejectedButFlatCompleteDayKeepsSeparateLevels()
    {
        var spanning = BuildFlatCandles(
            Start.AddMinutes(30),
            25,
            Timeframe.H1);
        AssertNoPreviousDay(spanning);

        var flat = Enumerable.Range(0, 96)
            .Select(index => CreateCandle(
                Start.AddMinutes(index * 15),
                Timeframe.M15,
                (10m, 10m, 10m, 10m)))
            .ToArray();
        var daily = LiquiditySweepAnalyzer.Analyze(flat).Levels
            .Where(value => value.Level.Kind is
                LiquidityLevelKind.PreviousDayHigh or LiquidityLevelKind.PreviousDayLow)
            .ToArray();

        Assert.Equal(2, daily.Length);
        Assert.All(daily, value =>
        {
            Assert.Equal(10m, value.Level.LowerBound);
            Assert.Equal(10m, value.Level.UpperBound);
        });
    }

    [Fact]
    public void Analyze_PreviousDayEventsRemainPrefixInvariantAfterNextCandle()
    {
        var prefixCandles = BuildFlatCandles(Start, 96, Timeframe.M15);
        var fullCandles = BuildFlatCandles(Start, 97, Timeframe.M15);
        var prefix = LiquiditySweepAnalyzer.Analyze(prefixCandles);
        var full = LiquiditySweepAnalyzer.Analyze(fullCandles);
        var cutoff = Start.AddDays(1);

        Assert.Equal(
            prefix.Events.Where(value => value.AvailableAtUtc <= cutoff).Select(Project),
            full.Events.Where(value => value.AvailableAtUtc <= cutoff).Select(Project));
    }

    [Fact]
    public void Analyze_DecimalExtremeToleranceEqualityDoesNotOverflowOrBreak()
    {
        var levelPrice = decimal.MaxValue - 10m;
        var candles = Candles(
            (levelPrice - 5m, levelPrice - 4m, levelPrice - 6m, levelPrice - 5m),
            (levelPrice - 2m, levelPrice, levelPrice - 3m, levelPrice - 2m),
            (levelPrice - 5m, levelPrice - 4m, levelPrice - 6m, levelPrice - 5m),
            (levelPrice, decimal.MaxValue, levelPrice, decimal.MaxValue));

        var exception = Record.Exception(() =>
            LiquiditySweepAnalyzer.Analyze(candles, Options(10m)));
        var result = LiquiditySweepAnalyzer.Analyze(candles, Options(10m));
        var level = Assert.Single(result.Levels, value =>
            value.Level is { Kind: LiquidityLevelKind.SwingHigh } &&
            value.Level.UpperBound == levelPrice);

        Assert.Null(exception);
        Assert.Equal(LiquidityLevelState.Active, level.State);
    }

    private static LiquiditySweepOptions Options(
        decimal penetrationTolerance = 0m,
        decimal equalTolerance = 0m) =>
        new(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro,
                equalTolerance: equalTolerance),
            penetrationTolerance,
            includePreviousDayLevels: false);

    private static void AssertNoPreviousDay(IReadOnlyList<Candle> candles) =>
        Assert.DoesNotContain(
            LiquiditySweepAnalyzer.Analyze(candles).Levels,
            value => value.Level.Kind is
                LiquidityLevelKind.PreviousDayHigh or LiquidityLevelKind.PreviousDayLow);

    private static object Project(LiquidityLifecycleEvent value) => new
    {
        value.LiquidityLevelId,
        value.Kind,
        value.State,
        value.AvailableAtUtc,
        value.LowerBound,
        value.UpperBound,
        value.SourceCount,
    };

    private static Candle[] Candles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) => CreateCandle(
            Start.AddMinutes(index * 15),
            Timeframe.M15,
            value)).ToArray();

    private static Candle[] BuildFlatCandles(
        DateTimeOffset start,
        int count,
        Timeframe timeframe) =>
        Enumerable.Range(0, count)
            .Select(index => CreateCandle(
                start.Add(timeframe.Duration * index),
                timeframe,
                (10m, 11m, 9m, 10m)))
            .ToArray();

    private static Candle CreateCandle(
        DateTimeOffset openTime,
        Timeframe timeframe,
        (decimal Open, decimal High, decimal Low, decimal Close) value) =>
        new(
            Instrument,
            timeframe,
            openTime,
            openTime.Add(timeframe.Duration),
            value.Open,
            value.High,
            value.Low,
            value.Close,
            1m,
            new DataProviderId("BINANCE"),
            "V1");

    private static readonly DateTimeOffset Start =
        new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
}
