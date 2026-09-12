using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class ZoneFreshnessAnalyzerTests
{
    [Fact]
    public void Analyze_DepartureDoesNotTouchAndNextBoundaryReturnIsFtb()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 10m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones);

        Assert.Equal(1, summary.TouchCount);
        Assert.False(summary.IsFresh);
        Assert.Equal(ZoneFreshnessState.FirstTouch, summary.State);
        Assert.Equal(1, summary.AgeBars);

        Assert.Collection(
            result.Events,
            activated =>
            {
                Assert.Equal(ZoneFreshnessEventKind.Activated, activated.Kind);
                Assert.Equal(candles[2], activated.Trigger);
                Assert.Equal(0, activated.AgeBars);
            },
            firstTouch =>
            {
                Assert.Equal(ZoneFreshnessEventKind.FirstTouch, firstTouch.Kind);
                Assert.True(firstTouch.IsFtb);
                Assert.Equal(1, firstTouch.TouchOrdinal);
                Assert.Equal(ZoneContactMode.WickOnly, firstTouch.ContactMode);
                Assert.Equal(candles[3], firstTouch.Trigger);
                Assert.Equal(0m, firstTouch.PenetrationFraction.Value);
                Assert.Equal(ZoneMetricStatus.Available, firstTouch.PenetrationFraction.Status);
            });
    }

    [Fact]
    public void Analyze_BeforeReturnCloses_ZoneRemainsFreshAndHasNoTouch()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));

        var summary = Assert.Single(ZoneFreshnessAnalyzer.Analyze(candles, Options()).Zones);

        Assert.Equal(0, summary.TouchCount);
        Assert.True(summary.IsFresh);
        Assert.Equal(ZoneFreshnessState.Active, summary.State);
        Assert.Equal(0, summary.AgeBars);
    }

    [Fact]
    public void Analyze_ConsecutiveIntersectionIsOneEpisodeAndLaterRearmAllowsRetest()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 7m),
            (7m, 10m, 7m, 9m),
            (9m, 10m, 7m, 8m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones);
        var touches = result.Events
            .Where(value => value.Kind is
                ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested)
            .ToArray();

        Assert.Collection(
            touches,
            first => Assert.Equal(candles[3], first.Trigger),
            second =>
            {
                Assert.Equal(ZoneFreshnessEventKind.Retested, second.Kind);
                Assert.False(second.IsFtb);
                Assert.Equal(2, second.TouchOrdinal);
                Assert.Equal(candles[6], second.Trigger);
            });
        Assert.Equal(2, summary.TouchCount);
        Assert.Equal(ZoneFreshnessState.Retested, summary.State);
        Assert.Equal(4, summary.AgeBars);
    }

    [Fact]
    public void Analyze_InvalidatingIntersectionDoesNotCountAsTouch()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 5m, 5m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones, value => value.Zone.ZoneId == 1);

        Assert.Equal(0, summary.TouchCount);
        Assert.True(summary.IsFresh);
        Assert.Equal(ZoneFreshnessState.Invalidated, summary.State);
        Assert.Equal(candles[3].CloseTimeUtc, summary.InvalidatedAtUtc);
        Assert.Collection(
            result.Events.Where(value => value.Zone.ZoneId == 1),
            active => Assert.Equal(ZoneFreshnessEventKind.Activated, active.Kind),
            invalidated => Assert.Equal(ZoneFreshnessEventKind.Invalidated, invalidated.Kind));
    }

    [Fact]
    public void Analyze_GapThroughIsNotTouchAndPrecedesSameCloseInvalidation()
    {
        var reclaimed = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (5m, 10m, 4m, 9m),
            (9m, 10m, 7m, 8m));
        var reclaimedResult = ZoneFreshnessAnalyzer.Analyze(reclaimed, Options());
        var reclaimedZoneEvents = reclaimedResult.Events
            .Where(value => value.Zone.ZoneId == 1)
            .ToArray();

        Assert.Collection(
            reclaimedZoneEvents,
            active => Assert.Equal(ZoneFreshnessEventKind.Activated, active.Kind),
            gap => Assert.Equal(ZoneFreshnessEventKind.GapThrough, gap.Kind),
            touch => Assert.Equal(ZoneFreshnessEventKind.FirstTouch, touch.Kind));

        var invalidated = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (5m, 10m, 4m, 5m));
        var sameCloseEvents = ZoneFreshnessAnalyzer.Analyze(invalidated, Options()).Events
            .Where(value =>
                value.Zone.ZoneId == 1 &&
                value.AvailableAtUtc == invalidated[3].CloseTimeUtc)
            .ToArray();

        Assert.Collection(
            sameCloseEvents,
            gap => Assert.Equal(ZoneFreshnessEventKind.GapThrough, gap.Kind),
            invalidation => Assert.Equal(ZoneFreshnessEventKind.Invalidated, invalidation.Kind));
    }

    [Fact]
    public void Analyze_SupplyReturnSupportsBodyContactAndClampedPenetration()
    {
        var candles = CreateCandles(
            (5m, 10m, 4m, 9m),
            (7m, 10m, 6m, 8m),
            (8m, 9m, 2m, 3m),
            (3m, 12m, 2m, 8m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var touch = Assert.Single(result.Events, value =>
            value.Zone.ZoneId == 1 && value.Kind == ZoneFreshnessEventKind.FirstTouch);

        Assert.Equal(ZoneContactMode.Body, touch.ContactMode);
        Assert.Equal(1m, touch.PenetrationFraction.Value);
    }

    [Fact]
    public void Analyze_ZeroWidthZoneTouchHasZeroDenominatorPenetration()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (6m, 10m, 6m, 6m),
            (6m, 14m, 6m, 13m),
            (13m, 14m, 6m, 10m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones);
        var touch = Assert.Single(result.Events, value =>
            value.Kind == ZoneFreshnessEventKind.FirstTouch);

        Assert.Equal(ZoneMetricStatus.ZeroDenominator, touch.PenetrationFraction.Status);
        Assert.Equal(ZoneMetricStatus.ZeroDenominator, summary.MaxPenetrationFraction.Status);
    }

    [Fact]
    public void Analyze_CloseAtDistalIsTouchNotInvalidation()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 5m, 6m));

        var summary = Assert.Single(
            ZoneFreshnessAnalyzer.Analyze(candles, Options()).Zones,
            value => value.Zone.ZoneId == 1);

        Assert.Equal(1, summary.TouchCount);
        Assert.Equal(ZoneFreshnessState.FirstTouch, summary.State);
        Assert.Null(summary.InvalidatedAtUtc);
    }

    [Fact]
    public void Analyze_DisarmedZoneStillInvalidatesWithoutAdditionalTouch()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 7m),
            (7m, 8m, 5m, 5m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones, value => value.Zone.ZoneId == 1);

        Assert.Equal(1, summary.TouchCount);
        Assert.Equal(ZoneFreshnessState.Invalidated, summary.State);
        Assert.Equal(candles[4].CloseTimeUtc, summary.InvalidatedAtUtc);
        Assert.DoesNotContain(
            result.Events,
            value => value.Zone.ZoneId == 1 && value.TouchOrdinal == 2);
    }

    [Fact]
    public void Analyze_AppendingFutureCandleDoesNotChangeEarlierEvents()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var prefix = ZoneFreshnessAnalyzer.Analyze(candles[..4], Options());
        var full = ZoneFreshnessAnalyzer.Analyze(candles, Options());

        var prefixEvents = prefix.Events.Select(EventProjection).ToArray();
        var fullKnownEvents = full.Events
            .Where(value => value.AvailableAtUtc <= candles[3].CloseTimeUtc)
            .Select(EventProjection)
            .ToArray();

        Assert.Equal(prefixEvents, fullKnownEvents);
        Assert.DoesNotContain(prefix.Events, value => value.Kind == ZoneFreshnessEventKind.FirstTouch);
        Assert.Contains(full.Events, value => value.Kind == ZoneFreshnessEventKind.FirstTouch);
    }

    [Fact]
    public void Analyze_IsRepeatableAndOutputsAreReadOnly()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 7m, 8m));

        var first = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var second = ZoneFreshnessAnalyzer.Analyze(candles, Options());

        Assert.Equal(first.Events.Select(EventProjection), second.Events.Select(EventProjection));
        Assert.IsAssignableFrom<IReadOnlyList<ZoneFreshnessSummary>>(first.Zones);
        Assert.IsNotAssignableFrom<List<ZoneFreshnessSummary>>(first.Zones);
        Assert.IsAssignableFrom<IReadOnlyList<ZoneFreshnessEvent>>(first.Events);
        Assert.IsNotAssignableFrom<List<ZoneFreshnessEvent>>(first.Events);
    }

    [Fact]
    public void Analyze_MultipleZonesOrdersEventsByAvailabilityZoneAndKind()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 9m, 10m),
            (10m, 12m, 9m, 11m),
            (11m, 15m, 10m, 14m),
            (14m, 15m, 9m, 10m),
            (9m, 11m, 7m, 10m),
            (10m, 14m, 9m, 13m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var actual = result.Events
            .Select(value => (value.AvailableAtUtc, value.Zone.ZoneId, value.Kind))
            .ToArray();
        var expected = actual
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.ZoneId)
            .ThenBy(value => value.Kind)
            .ToArray();

        Assert.Equal(3, result.Zones.Count);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Analyze_FavorableBoundaryEqualityDoesNotRearm()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 9m),
            (9m, 10m, 7m, 8m),
            (8m, 9m, 7m, 7m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var summary = Assert.Single(result.Zones, value => value.Zone.ZoneId == 1);

        Assert.Equal(1, summary.TouchCount);
        Assert.DoesNotContain(
            result.Events,
            value => value.Zone.ZoneId == 1 && value.Kind == ZoneFreshnessEventKind.Retested);
    }

    [Fact]
    public void Analyze_OpenAtDistalIsTouchRatherThanGapThrough()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (6m, 10m, 5m, 9m));

        var events = ZoneFreshnessAnalyzer.Analyze(candles, Options()).Events
            .Where(value => value.Zone.ZoneId == 1)
            .ToArray();

        Assert.DoesNotContain(events, value => value.Kind == ZoneFreshnessEventKind.GapThrough);
        Assert.Contains(events, value => value.Kind == ZoneFreshnessEventKind.FirstTouch);
    }

    [Fact]
    public void Analyze_DisarmedZoneDoesNotEmitGapThrough()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 9m),
            (5m, 10m, 4m, 9m));

        var result = ZoneFreshnessAnalyzer.Analyze(candles, Options());

        Assert.DoesNotContain(
            result.Events,
            value => value.Zone.ZoneId == 1 && value.Kind == ZoneFreshnessEventKind.GapThrough);
        Assert.Equal(1, Assert.Single(result.Zones, value => value.Zone.ZoneId == 1).TouchCount);
    }

    private static SupplyDemandOptions Options() =>
        new(featureOptions: new CandleFeatureOptions(1, 1));

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) => CreateCandle(
            index,
            value.Open,
            value.High,
            value.Low,
            value.Close)).ToArray();

    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        int index,
        decimal open,
        decimal high,
        decimal low,
        decimal close)
    {
        var openTime = Start.AddMinutes(index * 15);
        return new Candle(
            Instrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            open,
            high,
            low,
            close,
            1m,
            new DataProviderId("BINANCE"),
            "V1");
    }

    private static object EventProjection(ZoneFreshnessEvent value) => new
    {
        value.Zone.ZoneId,
        value.Kind,
        value.State,
        value.AvailableAtUtc,
        value.AgeBars,
        value.TouchOrdinal,
        value.ContactMode,
        value.PenetrationFraction.Status,
        value.PenetrationFraction.Value,
        value.IsFtb,
    };
}
