using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class LiquiditySweepAnalyzerTests
{
    [Fact]
    public void Analyze_ConfirmedSelectedDegreeSwingCreatesActiveLevelAtConfirmation()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m));
        var swingOptions = new SwingStructureOptions(
            microWindow: new SwingWindow(1, 1),
            minorWindow: new SwingWindow(2, 2),
            majorWindow: new SwingWindow(3, 3),
            structureDegree: SwingDegree.Micro);

        var result = LiquiditySweepAnalyzer.Analyze(
            candles,
            new LiquiditySweepOptions(swingOptions, includePreviousDayLevels: false));
        var snapshot = Assert.Single(result.Levels);

        Assert.Equal(LiquidityLevelKind.SwingHigh, snapshot.Level.Kind);
        Assert.Equal(LiquiditySide.High, snapshot.Level.Side);
        Assert.Equal(15m, snapshot.Level.LowerBound);
        Assert.Equal(15m, snapshot.Level.UpperBound);
        Assert.Equal(candles[2].CloseTimeUtc, snapshot.Level.CreatedAtUtc);
        Assert.Equal(candles[2].CloseTimeUtc, snapshot.Level.AvailableAtUtc);
        Assert.Equal(candles[1].CloseTimeUtc, Assert.Single(snapshot.Level.SourceSwings).OccurredAtUtc);
        Assert.Equal(LiquidityLevelState.Active, snapshot.State);
        Assert.Collection(
            result.Events,
            created =>
            {
                Assert.Equal(LiquidityEventKind.Created, created.Kind);
                Assert.Equal(candles[2].CloseTimeUtc, created.AvailableAtUtc);
            });
    }

    [Fact]
    public void Analyze_HighLevelWickBeyondAndStrictCloseBackSweeps()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m));
        var options = new LiquiditySweepOptions(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro),
            includePreviousDayLevels: false);

        var result = LiquiditySweepAnalyzer.Analyze(candles, options);
        var snapshot = Assert.Single(result.Levels, value =>
            value.Level is { Kind: LiquidityLevelKind.SwingHigh, LowerBound: 15m });

        Assert.Equal(LiquidityLevelState.Swept, snapshot.State);
        Assert.Equal(candles[3].CloseTimeUtc, snapshot.TerminalAtUtc);
        Assert.Contains(result.Events, value =>
            value.LiquidityLevelId == snapshot.Level.LiquidityLevelId &&
            value.Kind == LiquidityEventKind.Swept &&
            value.AvailableAtUtc == candles[3].CloseTimeUtc);
    }

    [Fact]
    public void Analyze_SecondEqualHighCreatesPoolAtItsConfirmation()
    {
        var candles = CreateCandles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 11m, 9m, 10m));
        var options = new LiquiditySweepOptions(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro),
            includePreviousDayLevels: false);

        var result = LiquiditySweepAnalyzer.Analyze(candles, options);
        var pool = Assert.Single(result.Levels, value =>
            value.Level.Kind == LiquidityLevelKind.EqualHighPool);

        Assert.Equal(LiquiditySide.High, pool.Level.Side);
        Assert.Equal(15m, pool.Level.LowerBound);
        Assert.Equal(15m, pool.Level.UpperBound);
        Assert.Equal(candles[4].CloseTimeUtc, pool.Level.AvailableAtUtc);
        Assert.Equal(2, pool.Level.SourceSwings.Count);
        Assert.All(pool.Level.SourceSwings, value => Assert.Equal(SwingSide.High, value.Side));
        Assert.Equal(LiquidityLevelState.Active, pool.State);
    }

    [Fact]
    public void Analyze_CompleteUtcDayCreatesPreviousDayHighAndLowAtNextMidnight()
    {
        var values = Enumerable.Range(0, 96)
            .Select(index => index switch
            {
                20 => (Open: 10m, High: 20m, Low: 9m, Close: 10m),
                40 => (Open: 10m, High: 11m, Low: 5m, Close: 10m),
                _ => (Open: 10m, High: 11m, Low: 9m, Close: 10m),
            })
            .ToArray();
        var candles = CreateCandles(values);

        var result = LiquiditySweepAnalyzer.Analyze(candles);
        var previousDay = result.Levels
            .Where(value => value.Level.Kind is
                LiquidityLevelKind.PreviousDayHigh or LiquidityLevelKind.PreviousDayLow)
            .ToArray();

        Assert.Collection(
            previousDay.OrderBy(value => value.Level.Kind),
            high =>
            {
                Assert.Equal(LiquidityLevelKind.PreviousDayHigh, high.Level.Kind);
                Assert.Equal(20m, high.Level.UpperBound);
                Assert.Equal(Start.AddDays(1), high.Level.AvailableAtUtc);
                Assert.Equal(Start, high.Level.SourceDayStartUtc);
                Assert.Equal(Start.AddDays(1), high.Level.SourceDayEndUtc);
                Assert.Equal(96, high.Level.SourceCandleCount);
            },
            low =>
            {
                Assert.Equal(LiquidityLevelKind.PreviousDayLow, low.Level.Kind);
                Assert.Equal(5m, low.Level.LowerBound);
                Assert.Equal(Start.AddDays(1), low.Level.AvailableAtUtc);
            });
    }

    [Fact]
    public void Analyze_ConsecutiveEqualHighExtendsOneActivePool()
    {
        var candles = CreateCandles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15.5m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 14.75m, 11m, 12m),
            (10m, 12m, 9m, 10m));
        var options = new LiquiditySweepOptions(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro,
                equalTolerance: 0.75m),
            includePreviousDayLevels: false);

        var result = LiquiditySweepAnalyzer.Analyze(candles, options);
        var pool = Assert.Single(result.Levels, value =>
            value.Level.Kind == LiquidityLevelKind.EqualHighPool);
        var poolEvents = result.Events
            .Where(value => value.LiquidityLevelId == pool.Level.LiquidityLevelId)
            .ToArray();

        Assert.Equal(14.75m, pool.Level.LowerBound);
        Assert.Equal(15.5m, pool.Level.UpperBound);
        Assert.Equal(3, pool.Level.SourceSwings.Count);
        Assert.Collection(
            poolEvents,
            created =>
            {
                Assert.Equal(LiquidityEventKind.Created, created.Kind);
                Assert.Equal(2, created.SourceCount);
                Assert.Equal(15m, created.LowerBound);
                Assert.Equal(15.5m, created.UpperBound);
            },
            extended =>
            {
                Assert.Equal(LiquidityEventKind.Extended, extended.Kind);
                Assert.Equal(3, extended.SourceCount);
                Assert.Equal(14.75m, extended.LowerBound);
                Assert.Equal(15.5m, extended.UpperBound);
                Assert.Equal(candles[6].CloseTimeUtc, extended.AvailableAtUtc);
            });
    }

    [Fact]
    public void Analyze_EqualHighPoolCloseBeyondOuterBoundBreaks()
    {
        var candles = CreateCandles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 11m, 9m, 10m),
            (14m, 16m, 13m, 16m));
        var options = new LiquiditySweepOptions(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro),
            includePreviousDayLevels: false);

        var result = LiquiditySweepAnalyzer.Analyze(candles, options);
        var pool = Assert.Single(result.Levels, value =>
            value.Level.Kind == LiquidityLevelKind.EqualHighPool);

        Assert.Equal(LiquidityLevelState.Broken, pool.State);
        Assert.Equal(candles[5].CloseTimeUtc, pool.TerminalAtUtc);
        Assert.Contains(result.Events, value =>
            value.LiquidityLevelId == pool.Level.LiquidityLevelId &&
            value.Kind == LiquidityEventKind.Broken);
    }

    [Fact]
    public void Analyze_FirstNextDayCandleCanSweepPreviousDayHigh()
    {
        var values = Enumerable.Range(0, 97)
            .Select(index => index switch
            {
                20 => (Open: 10m, High: 20m, Low: 9m, Close: 10m),
                96 => (Open: 19m, High: 21m, Low: 18m, Close: 19m),
                _ => (Open: 10m, High: 11m, Low: 9m, Close: 10m),
            })
            .ToArray();

        var result = LiquiditySweepAnalyzer.Analyze(CreateCandles(values));
        var previousDayHigh = Assert.Single(result.Levels, value =>
            value.Level.Kind == LiquidityLevelKind.PreviousDayHigh);

        Assert.Equal(LiquidityLevelState.Swept, previousDayHigh.State);
        Assert.Equal(Start.AddDays(1).AddMinutes(15), previousDayHigh.TerminalAtUtc);
        Assert.Equal(
            96,
            Assert.Single(result.Events, value =>
                value.LiquidityLevelId == previousDayHigh.Level.LiquidityLevelId &&
                value.Kind == LiquidityEventKind.Swept).SourceCount);
    }

    [Fact]
    public void Analyze_TerminalPoolIsNotExtendedByLaterEqualSwing()
    {
        var candles = CreateCandles(
            (9m, 10m, 8m, 9m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m),
            (14m, 16m, 13m, 14m),
            (14m, 16m, 13m, 14m),
            (10m, 12m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m));
        var options = new LiquiditySweepOptions(
            new SwingStructureOptions(
                microWindow: new SwingWindow(1, 1),
                minorWindow: new SwingWindow(2, 2),
                majorWindow: new SwingWindow(3, 3),
                structureDegree: SwingDegree.Micro),
            includePreviousDayLevels: false);

        var pools = LiquiditySweepAnalyzer.Analyze(candles, options).Levels
            .Where(value => value.Level.Kind == LiquidityLevelKind.EqualHighPool)
            .OrderBy(value => value.Level.CreatedAtUtc)
            .ToArray();

        Assert.Collection(
            pools,
            terminal =>
            {
                Assert.Equal(2, terminal.Level.SourceSwings.Count);
                Assert.Equal(LiquidityLevelState.Swept, terminal.State);
                Assert.Equal(candles[5].CloseTimeUtc, terminal.TerminalAtUtc);
            },
            later =>
            {
                Assert.Equal(2, later.Level.SourceSwings.Count);
                Assert.Equal(LiquidityLevelState.Active, later.State);
                Assert.Equal(candles[9].CloseTimeUtc, later.Level.AvailableAtUtc);
            });
    }

    private static readonly DateTimeOffset Start =
        new(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
        {
            var openTime = Start.AddMinutes(index * 15);
            return new Candle(
                Instrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                new DataProviderId("BINANCE"),
                "V1");
        }).ToArray();
}
