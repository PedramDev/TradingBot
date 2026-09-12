using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class GapImbalanceAnalyzerTests
{
    [Fact]
    public void Analyze_BullishGapUsesStrictWickBoundsAndThirdCandleAtr()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m));

        var result = GapImbalanceAnalyzer.Analyze(candles, Options());
        var snapshot = Assert.Single(result.Gaps);
        var gap = snapshot.Gap;

        Assert.Equal(1, gap.GapId);
        Assert.Equal(GapDirection.Bullish, gap.Direction);
        Assert.Equal(10m, gap.LowerBound);
        Assert.Equal(11m, gap.UpperBound);
        Assert.Equal(1m, gap.Size);
        Assert.Equal(FeatureValueStatus.Available, gap.SizeAtr.Status);
        Assert.Equal(1m / 3m, gap.SizeAtr.Value);
        Assert.Equal(candles[2].CloseTimeUtc, gap.CreatedAtUtc);
        Assert.Equal(gap.CreatedAtUtc, gap.ConfirmedAtUtc);
        Assert.Equal(gap.ConfirmedAtUtc, gap.AvailableAtUtc);
        Assert.Equal(GapLifecycleState.Untouched, snapshot.State);
        Assert.Equal(0m, snapshot.FillFraction);
        Assert.Equal(0m, snapshot.FillPercent);
        Assert.Collection(
            result.Events,
            created =>
            {
                Assert.Equal(GapEventKind.Created, created.Kind);
                Assert.Equal(candles[2], created.Trigger);
                Assert.Equal(GapLifecycleState.Untouched, created.State);
            });
    }

    [Fact]
    public void Analyze_BearishGapUsesStrictWickBounds()
    {
        var candles = CreateCandles(
            (12m, 14m, 11m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m));

        var gap = Assert.Single(GapImbalanceAnalyzer.Analyze(candles, Options()).Gaps).Gap;

        Assert.Equal(GapDirection.Bearish, gap.Direction);
        Assert.Equal(10m, gap.LowerBound);
        Assert.Equal(11m, gap.UpperBound);
        Assert.Equal(1m, gap.Size);
        Assert.Equal(1m / 3m, gap.SizeAtr.Value);
    }

    [Fact]
    public void Analyze_ExactWickEqualityDoesNotCreateGap()
    {
        var bullishEquality = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (11m, 14m, 10m, 13m));
        var bearishEquality = CreateCandles(
            (12m, 14m, 10m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m));

        Assert.Empty(GapImbalanceAnalyzer.Analyze(bullishEquality, Options()).Gaps);
        Assert.Empty(GapImbalanceAnalyzer.Analyze(bearishEquality, Options()).Gaps);
    }

    [Fact]
    public void Analyze_BullishFillIsMonotonicAcrossPartialHalfAndFullStates()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m),
            (13m, 14m, 10.75m, 12m),
            (12m, 14m, 10.9m, 13m),
            (13m, 14m, 10.5m, 12m),
            (12m, 13m, 9m, 10m),
            (10m, 11m, 8m, 9m));

        var result = GapImbalanceAnalyzer.Analyze(candles, Options());
        var snapshot = Assert.Single(result.Gaps, value => value.Gap.GapId == 1);
        var events = result.Events.Where(value => value.Gap.GapId == 1).ToArray();

        Assert.Equal(GapLifecycleState.FullyFilled, snapshot.State);
        Assert.Equal(1m, snapshot.FillFraction);
        Assert.Null(snapshot.InvalidatedAtUtc);
        Assert.Collection(
            events,
            created => Assert.Equal(GapEventKind.Created, created.Kind),
            partial =>
            {
                Assert.Equal(GapLifecycleState.PartiallyFilled, partial.State);
                Assert.Equal(0.25m, partial.FillFraction);
            },
            half =>
            {
                Assert.Equal(GapLifecycleState.HalfFilled, half.State);
                Assert.Equal(0.5m, half.FillFraction);
            },
            full =>
            {
                Assert.Equal(GapLifecycleState.FullyFilled, full.State);
                Assert.Equal(1m, full.FillFraction);
            });
        Assert.DoesNotContain(events, value => value.Trigger == candles[4]);
        Assert.DoesNotContain(events, value => value.Kind == GapEventKind.Invalidated);
    }

    [Fact]
    public void Analyze_StrictInvalidationEmitsFullFillThenInvalidatedAtSameClose()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m),
            (13m, 14m, 9m, 9m));

        var result = GapImbalanceAnalyzer.Analyze(candles, Options());
        var snapshot = Assert.Single(result.Gaps, value => value.Gap.GapId == 1);
        var sameClose = result.Events.Where(value =>
            value.Gap.GapId == 1 && value.AvailableAtUtc == candles[3].CloseTimeUtc).ToArray();

        Assert.Equal(GapLifecycleState.Invalidated, snapshot.State);
        Assert.Equal(1m, snapshot.FillFraction);
        Assert.Equal(candles[3].CloseTimeUtc, snapshot.InvalidatedAtUtc);
        Assert.Collection(
            sameClose,
            fill => Assert.Equal(GapEventKind.FillIncreased, fill.Kind),
            invalidated => Assert.Equal(GapEventKind.Invalidated, invalidated.Kind));
    }

    [Fact]
    public void Analyze_BearishFillUsesHighAndFarBoundaryEqualityFullyFills()
    {
        var partialCandles = CreateCandles(
            (12m, 14m, 11m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m),
            (8m, 10.25m, 7m, 9m));
        var fullCandles = CreateCandles(
            (12m, 14m, 11m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m),
            (8m, 11m, 7m, 11m));

        var partial = Assert.Single(
            GapImbalanceAnalyzer.Analyze(partialCandles, Options()).Gaps,
            value => value.Gap.GapId == 1);
        var full = Assert.Single(
            GapImbalanceAnalyzer.Analyze(fullCandles, Options()).Gaps,
            value => value.Gap.GapId == 1);

        Assert.Equal(0.25m, partial.FillFraction);
        Assert.Equal(GapLifecycleState.PartiallyFilled, partial.State);
        Assert.Equal(1m, full.FillFraction);
        Assert.Equal(GapLifecycleState.FullyFilled, full.State);
        Assert.Null(full.InvalidatedAtUtc);
    }

    [Fact]
    public void Analyze_NormalizationRepresentsWarmupAndZeroAtrAndAppliesThreshold()
    {
        var ordinary = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m));
        var zeroAtr = CreateCandles(
            (8m, 10m, 7m, 9m),
            (11m, 11m, 11m, 11m),
            (11m, 11m, 11m, 11m));

        var warmup = Assert.Single(GapImbalanceAnalyzer.Analyze(ordinary).Gaps).Gap;
        var zero = Assert.Single(GapImbalanceAnalyzer.Analyze(zeroAtr, Options()).Gaps).Gap;
        var equality = GapImbalanceAnalyzer.Analyze(
            ordinary,
            new GapImbalanceOptions(new CandleFeatureOptions(1, 1), 1m / 3m));
        var belowThreshold = GapImbalanceAnalyzer.Analyze(
            ordinary,
            new GapImbalanceOptions(new CandleFeatureOptions(1, 1), 0.34m));
        var unavailableThreshold = GapImbalanceAnalyzer.Analyze(
            ordinary,
            new GapImbalanceOptions(minimumSizeAtr: 0.01m));

        Assert.Equal(FeatureValueStatus.InsufficientHistory, warmup.SizeAtr.Status);
        Assert.Equal(FeatureValueStatus.ZeroDenominator, zero.SizeAtr.Status);
        Assert.Single(equality.Gaps);
        Assert.Empty(belowThreshold.Gaps);
        Assert.Empty(unavailableThreshold.Gaps);
    }

    [Fact]
    public void Options_RejectsNegativeMinimumAndShortInputIsEmpty()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new GapImbalanceOptions(minimumSizeAtr: -0.01m));
        Assert.Empty(GapImbalanceAnalyzer.Analyze([], Options()).Gaps);
        Assert.Empty(GapImbalanceAnalyzer.Analyze(CreateCandles((1m, 1m, 1m, 1m)), Options()).Gaps);
    }

    [Fact]
    public void Analyze_ExactNearBoundaryContactDoesNotIncreaseFill()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m),
            (13m, 14m, 11m, 12m));

        var result = GapImbalanceAnalyzer.Analyze(candles, Options());
        var snapshot = Assert.Single(result.Gaps, value => value.Gap.GapId == 1);

        Assert.Equal(GapLifecycleState.Untouched, snapshot.State);
        Assert.Equal(0m, snapshot.FillFraction);
        Assert.Single(result.Events, value => value.Gap.GapId == 1);
    }

    [Fact]
    public void Analyze_BearishStrictCloseBeyondFarBoundaryInvalidates()
    {
        var candles = CreateCandles(
            (12m, 14m, 11m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m),
            (8m, 12m, 7m, 12m));

        var snapshot = Assert.Single(
            GapImbalanceAnalyzer.Analyze(candles, Options()).Gaps,
            value => value.Gap.GapId == 1);

        Assert.Equal(GapLifecycleState.Invalidated, snapshot.State);
        Assert.Equal(1m, snapshot.FillFraction);
        Assert.Equal(candles[3].CloseTimeUtc, snapshot.InvalidatedAtUtc);
    }

    [Fact]
    public void Analyze_ConsecutiveGapsAreIndependentAndEventsAreGloballyOrdered()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (11m, 12m, 11m, 12m),
            (13m, 14m, 13m, 14m),
            (14m, 15m, 14m, 15m),
            (13m, 15m, 9m, 13m));

        var result = GapImbalanceAnalyzer.Analyze(candles, Options());
        var actual = result.Events
            .Select(value => (value.AvailableAtUtc, value.Gap.GapId, value.Kind))
            .ToArray();
        var expected = actual
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.GapId)
            .ThenBy(value => value.Kind)
            .ToArray();

        Assert.Equal([1L, 2L], result.Gaps.Select(value => value.Gap.GapId));
        Assert.All(result.Gaps, value => Assert.Equal(GapLifecycleState.FullyFilled, value.State));
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Analyze_AppendingFutureCandlePreservesPriorEvents()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m),
            (13m, 14m, 10.5m, 12m));
        var prefix = GapImbalanceAnalyzer.Analyze(candles[..3], Options());
        var full = GapImbalanceAnalyzer.Analyze(candles, Options());

        Assert.Equal(
            prefix.Events.Select(EventProjection),
            full.Events
                .Where(value => value.AvailableAtUtc <= candles[2].CloseTimeUtc)
                .Select(EventProjection));
        Assert.Equal(GapLifecycleState.Untouched, Assert.Single(prefix.Gaps).State);
        Assert.Equal(GapLifecycleState.HalfFilled, Assert.Single(full.Gaps).State);
    }

    [Fact]
    public void Analyze_IsRepeatableReadOnlyAndRetainsVersionsAndOptions()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m));
        var options = new GapImbalanceOptions(new CandleFeatureOptions(1, 7), 0.25m);

        var first = GapImbalanceAnalyzer.Analyze(candles, options);
        var second = GapImbalanceAnalyzer.Analyze(candles, options);

        Assert.Equal(first.Events.Select(EventProjection), second.Events.Select(EventProjection));
        Assert.Equal("P5.GAP_IMBALANCE.V1", first.DefinitionVersion);
        Assert.Equal("P1.CANDLE_FEATURES.V1", first.CandleFeatureDefinitionVersion);
        Assert.Same(options, first.Options);
        Assert.Equal(7, first.Options.FeatureOptions.AtrPercentileLookback);
        Assert.Equal(0.25m, first.Options.MinimumSizeAtr);
        Assert.IsAssignableFrom<IReadOnlyList<GapSnapshot>>(first.Gaps);
        Assert.IsNotAssignableFrom<List<GapSnapshot>>(first.Gaps);
        Assert.IsAssignableFrom<IReadOnlyList<GapLifecycleEvent>>(first.Events);
        Assert.IsNotAssignableFrom<List<GapLifecycleEvent>>(first.Events);
    }

    [Fact]
    public void Analyze_InvalidStreamIsRejected()
    {
        var candles = CreateCandles(
            (8m, 10m, 7m, 9m),
            (9m, 13m, 8m, 12m),
            (12m, 14m, 11m, 13m));
        var duplicate = new[] { candles[0], candles[1], candles[1] };

        Assert.Throws<ArgumentException>(() =>
            GapImbalanceAnalyzer.Analyze(duplicate, Options()));
    }

    private static GapImbalanceOptions Options() =>
        new(featureOptions: new CandleFeatureOptions(1, 1));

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

    private static object EventProjection(GapLifecycleEvent value) => new
    {
        value.Gap.GapId,
        value.Kind,
        value.State,
        value.AvailableAtUtc,
        value.FillFraction,
    };
}
