using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class SetupDetectorTests
{
    [Fact]
    public void Detect_DemandZoneCreatesBuyFtbSetupAndPreservesCreatedWatchingEvents()
    {
        var candles = CreateCandles(
            Timeframe.FromMinutes(30),
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var options = new SetupDetectionOptions(Timeframe.FromMinutes(30), maxWatchingBars: 3);

        var result = SetupDetector.Detect(candles, freshness, options, candles[^1].CloseTimeUtc);
        var snapshot = Assert.Single(result.Setups);

        Assert.Equal(SetupFamily.DemandFtb, snapshot.Setup.Family);
        Assert.Equal(SetupDirection.Buy, snapshot.Setup.Direction);
        Assert.Equal(SetupState.Watching, snapshot.State);
        Assert.Equal(candles[2].CloseTimeUtc, snapshot.Setup.CreatedAtUtc);
        Assert.Equal(Timeframe.FromMinutes(30), snapshot.Setup.Timeframe);
        Assert.Collection(
            result.Events,
            created =>
            {
                Assert.Equal(SetupEventKind.Created, created.Kind);
                Assert.Equal(SetupState.Created, created.State);
                Assert.Equal(candles[2].CloseTimeUtc, created.AvailableAtUtc);
            },
            watching =>
            {
                Assert.Equal(SetupEventKind.Watching, watching.Kind);
                Assert.Equal(SetupState.Watching, watching.State);
                Assert.Equal(candles[2].CloseTimeUtc, watching.AvailableAtUtc);
            });
    }

    [Fact]
    public void Detect_SupplyZoneCreatesSellFtbSetup()
    {
        var timeframe = Timeframe.FromMinutes(45);
        var candles = CreateCandles(
            timeframe,
            (5m, 10m, 4m, 9m),
            (7m, 10m, 6m, 8m),
            (8m, 9m, 2m, 3m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 2),
            candles[^1].CloseTimeUtc);
        var setup = Assert.Single(result.Setups).Setup;

        Assert.Equal(SetupFamily.SupplyFtb, setup.Family);
        Assert.Equal(SetupDirection.Sell, setup.Direction);
        Assert.Equal(timeframe, setup.Timeframe);
    }

    [Fact]
    public void Detect_FirstTouchTriggersSetupExactlyOnce()
    {
        var timeframe = Timeframe.FromMinutes(20);
        var candles = CreateCandles(
            timeframe,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 3),
            candles[^1].CloseTimeUtc);
        var snapshot = Assert.Single(result.Setups);
        var trigger = Assert.Single(result.Events, value => value.Kind == SetupEventKind.Triggered);

        Assert.Equal(SetupState.Triggered, snapshot.State);
        Assert.Equal(candles[3].CloseTimeUtc, snapshot.TerminalAtUtc);
        Assert.Equal(1, snapshot.WatchingBarsObserved);
        Assert.Equal(freshness.Events.Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch),
            trigger.Evidence.FreshnessEvent);
        Assert.Equal(candles[3], trigger.Evidence.SourceCandle);
        Assert.Equal(3, result.Events.Count);
    }

    [Fact]
    public void Detect_ZoneInvalidationBeforeFirstTouchRejectsSetup()
    {
        var timeframe = Timeframe.FromMinutes(25);
        var candles = CreateCandles(
            timeframe,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 5m, 5m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 3),
            candles[^1].CloseTimeUtc);
        var snapshot = Assert.Single(result.Setups);
        var rejection = Assert.Single(result.Events, value => value.Kind == SetupEventKind.Rejected);

        Assert.Equal(SetupState.Rejected, snapshot.State);
        Assert.Equal(candles[3].CloseTimeUtc, snapshot.TerminalAtUtc);
        Assert.Equal(ZoneFreshnessEventKind.Invalidated, rejection.Evidence.FreshnessEvent!.Kind);
        Assert.DoesNotContain(result.Events, value => value.Kind == SetupEventKind.Triggered);
    }

    [Fact]
    public void Detect_ExpiresOnExactlyNthLaterClosedCandleWithoutCountingConfirmation()
    {
        var timeframe = Timeframe.FromMinutes(35);
        var candles = CreateCandles(
            timeframe,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 12m, 13m),
            (13m, 15m, 12m, 14m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var options = new SetupDetectionOptions(timeframe, maxWatchingBars: 2);

        var beforeBoundary = SetupDetector.Detect(
            candles,
            freshness,
            options,
            candles[3].CloseTimeUtc);
        var atBoundary = SetupDetector.Detect(
            candles,
            freshness,
            options,
            candles[4].CloseTimeUtc);

        Assert.Equal(SetupState.Watching, Assert.Single(beforeBoundary.Setups).State);
        Assert.DoesNotContain(beforeBoundary.Events, value => value.Kind == SetupEventKind.Expired);
        var expired = Assert.Single(atBoundary.Setups);
        var expiryEvent = Assert.Single(atBoundary.Events, value => value.Kind == SetupEventKind.Expired);
        Assert.Equal(SetupState.Expired, expired.State);
        Assert.Equal(2, expired.WatchingBarsObserved);
        Assert.Equal(candles[4].CloseTimeUtc, expired.TerminalAtUtc);
        Assert.Equal(candles[4], expiryEvent.Evidence.SourceCandle);
        Assert.Null(expiryEvent.Evidence.FreshnessEvent);
    }

    [Fact]
    public void Detect_IdenticalCanonicalInputProducesStableCanonicalSetupId()
    {
        var timeframe = Timeframe.FromMinutes(17);
        var candles = CreateCandles(
            timeframe,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var options = new SetupDetectionOptions(timeframe, maxWatchingBars: 3);

        var first = SetupDetector.Detect(
            candles,
            ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions()),
            options,
            candles[^1].CloseTimeUtc);
        var second = SetupDetector.Detect(
            candles,
            ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions()),
            options,
            candles[^1].CloseTimeUtc);
        var firstId = Assert.Single(first.Setups).Setup.SetupId;

        Assert.Equal(firstId, Assert.Single(second.Setups).Setup.SetupId);
        Assert.Equal(64, firstId.Value.Length);
        Assert.Matches("^[0-9a-f]{64}$", firstId.Value);
        Assert.Equal(firstId, new SetupId(firstId.Value));
        Assert.Throws<ArgumentException>(() => new SetupId("not-canonical"));
    }

    [Fact]
    public void Detect_FirstTouchAfterExpiryDoesNotReviveSetup()
    {
        var timeframe = Timeframe.FromMinutes(19);
        var candles = CreateCandles(
            timeframe,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 12m, 13m),
            (13m, 15m, 12m, 14m),
            (14m, 15m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(timeframe, maxWatchingBars: 2),
            candles[^1].CloseTimeUtc);
        var snapshot = Assert.Single(result.Setups, value => value.Setup.Zone.ZoneId == 1);

        Assert.Equal(SetupState.Expired, snapshot.State);
        Assert.Equal(candles[4].CloseTimeUtc, snapshot.TerminalAtUtc);
        Assert.DoesNotContain(result.Events, value => value.Kind == SetupEventKind.Triggered);
    }

    private static SupplyDemandOptions SupplyDemandOptions() =>
        new(new CandleFeatureOptions(1, 1));

    private static Candle[] CreateCandles(
        Timeframe timeframe,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values)
    {
        var instrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        return values.Select((value, index) =>
            new Candle(
                instrument,
                timeframe,
                start.Add(timeframe.Duration * index),
                start.Add(timeframe.Duration * (index + 1)),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                new DataProviderId("BINANCE"),
                "RAW.V1")).ToArray();
    }
}
