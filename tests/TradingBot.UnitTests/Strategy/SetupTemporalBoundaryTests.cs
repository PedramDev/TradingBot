using System.Reflection;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class SetupTemporalBoundaryTests
{
    [Fact]
    public void Detect_ImmediatelyBeforeAndExactlyAtConfirmationUsesInclusiveAvailability()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var confirmation = candles[2].CloseTimeUtc;
        var setupOptions = new SetupDetectionOptions(timeframe, 2);

        var before = SetupDetector.Detect(candles, freshness, setupOptions, confirmation.AddTicks(-1));
        var exact = SetupDetector.Detect(candles, freshness, setupOptions, confirmation);

        Assert.Empty(before.Setups);
        Assert.Empty(before.Events);
        Assert.Equal(SetupState.Watching, Assert.Single(exact.Setups).State);
        Assert.Equal(0, Assert.Single(exact.Setups).WatchingBarsObserved);
        Assert.Collection(
            exact.Events,
            value => Assert.Equal(SetupEventKind.Created, value.Kind),
            value => Assert.Equal(SetupEventKind.Watching, value.Kind));
    }

    [Fact]
    public void Detect_ImmediatelyBeforeAndExactlyAtFirstTouchUsesInclusiveAvailability()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var touchAt = candles[3].CloseTimeUtc;
        var setupOptions = new SetupDetectionOptions(timeframe, 2);

        var before = SetupDetector.Detect(candles, freshness, setupOptions, touchAt.AddTicks(-1));
        var exact = SetupDetector.Detect(candles, freshness, setupOptions, touchAt);

        Assert.Equal(SetupState.Watching, Assert.Single(before.Setups).State);
        Assert.DoesNotContain(before.Events, value => value.Kind == SetupEventKind.Triggered);
        Assert.Equal(SetupState.Triggered, Assert.Single(exact.Setups).State);
        Assert.Equal(touchAt, Assert.Single(exact.Events, value => value.Kind == SetupEventKind.Triggered).AvailableAtUtc);
    }

    [Fact]
    public void Detect_ImmediatelyBeforeAndExactlyAtInvalidationUsesInclusiveAvailability()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 5m, 5m));
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var invalidatedAt = candles[3].CloseTimeUtc;
        var setupOptions = new SetupDetectionOptions(timeframe, 2);

        var before = SetupDetector.Detect(candles, freshness, setupOptions, invalidatedAt.AddTicks(-1));
        var exact = SetupDetector.Detect(candles, freshness, setupOptions, invalidatedAt);

        Assert.Equal(SetupState.Watching, Assert.Single(before.Setups).State);
        Assert.DoesNotContain(before.Events, value => value.Kind == SetupEventKind.Rejected);
        Assert.Equal(SetupState.Rejected, Assert.Single(exact.Setups).State);
        Assert.Equal(invalidatedAt, Assert.Single(exact.Events, value => value.Kind == SetupEventKind.Rejected).AvailableAtUtc);
    }

    [Fact]
    public void Detect_InvalidationOnFinalWatchingBarRejectsInsteadOfExpiring()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 5m, 5m));
        var result = SetupDetector.Detect(
            candles,
            ZoneFreshnessAnalyzer.Analyze(candles, Options()),
            new SetupDetectionOptions(timeframe, 1),
            candles[^1].CloseTimeUtc);

        Assert.Equal(SetupState.Rejected, Assert.Single(result.Setups).State);
        Assert.Contains(result.Events, value => value.Kind == SetupEventKind.Rejected);
        Assert.DoesNotContain(result.Events, value => value.Kind == SetupEventKind.Expired);
    }

    [Fact]
    public void Detect_MalformedSameCandleFirstTouchAndInvalidationIsRejected()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe, (13m, 14m, 5m, 5m));
        var canonical = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var malformedTouch = new ZoneFreshnessEvent(
            zone,
            ZoneFreshnessEventKind.FirstTouch,
            ZoneFreshnessState.FirstTouch,
            candles[3],
            1,
            1,
            ZoneContactMode.Body,
            ZoneMetric.FromValue(1m),
            true);
        var malformed = RebuildFreshness(canonical, canonical.Events.Append(malformedTouch).ToArray());

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            candles,
            malformed,
            new SetupDetectionOptions(timeframe, 2),
            candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_P4EventAfterTerminalInvalidationIsRejected()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(
            timeframe,
            (13m, 14m, 5m, 5m),
            (5m, 9m, 4m, 8m));
        var canonical = ZoneFreshnessAnalyzer.Analyze(candles, Options());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var postTerminal = new ZoneFreshnessEvent(
            zone,
            ZoneFreshnessEventKind.GapThrough,
            ZoneFreshnessState.Invalidated,
            candles[4],
            2,
            null,
            null,
            ZoneMetric.NotObserved,
            false);
        var malformed = RebuildFreshness(canonical, canonical.Events.Append(postTerminal).ToArray());

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            candles,
            malformed,
            new SetupDetectionOptions(timeframe, 3),
            candles[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_FutureContradictoryP4FactsCannotAlterEarlierReconstruction()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var fullCandles = CreateDemandCandles(
            timeframe,
            (13m, 14m, 5m, 5m),
            (5m, 9m, 4m, 8m));
        var canonical = ZoneFreshnessAnalyzer.Analyze(fullCandles, Options());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var postTerminal = new ZoneFreshnessEvent(
            zone,
            ZoneFreshnessEventKind.GapThrough,
            ZoneFreshnessState.Invalidated,
            fullCandles[4],
            2,
            null,
            null,
            ZoneMetric.NotObserved,
            false);
        var malformedFuture = RebuildFreshness(canonical, canonical.Events.Append(postTerminal).ToArray());
        var boundary = fullCandles[2].CloseTimeUtc;
        var options = new SetupDetectionOptions(timeframe, 3);

        var historical = SetupDetector.Detect(fullCandles, malformedFuture, options, boundary);
        var prefixCandles = fullCandles[..3];
        var prefix = SetupDetector.Detect(
            prefixCandles,
            ZoneFreshnessAnalyzer.Analyze(prefixCandles, Options()),
            options,
            boundary);

        AssertEquivalent(prefix, historical);
    }

    [Fact]
    public void Detect_FutureFinalP4SummaryCannotAlterEarlierReconstruction()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var fullCandles = CreateDemandCandles(timeframe, (13m, 14m, 8m, 10m));
        var canonical = ZoneFreshnessAnalyzer.Analyze(fullCandles, Options());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var contradictoryFutureSummary = new ZoneFreshnessSummary(
            zone,
            ZoneFreshnessState.Invalidated,
            0,
            ZoneMetric.NotObserved,
            true,
            1,
            fullCandles[3].CloseTimeUtc);
        var malformedFuture = RebuildFreshness(
            canonical,
            [contradictoryFutureSummary],
            canonical.Events);
        var boundary = fullCandles[2].CloseTimeUtc;
        var options = new SetupDetectionOptions(timeframe, 3);

        var historical = SetupDetector.Detect(fullCandles, malformedFuture, options, boundary);
        var prefixCandles = fullCandles[..3];
        var prefix = SetupDetector.Detect(
            prefixCandles,
            ZoneFreshnessAnalyzer.Analyze(prefixCandles, Options()),
            options,
            boundary);

        AssertEquivalent(prefix, historical);
    }

    [Fact]
    public void Detect_PrefixInvarianceHoldsAtEveryClosedCandleBoundary()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var fullCandles = CreateDemandCandles(
            timeframe,
            (13m, 14m, 8m, 10m),
            (10m, 15m, 9m, 14m),
            (14m, 15m, 12m, 13m));
        var fullFreshness = ZoneFreshnessAnalyzer.Analyze(fullCandles, Options());
        var options = new SetupDetectionOptions(timeframe, 3);

        for (var index = 0; index < fullCandles.Length; index++)
        {
            var prefixCandles = fullCandles[..(index + 1)];
            var boundary = prefixCandles[^1].CloseTimeUtc;
            var historical = SetupDetector.Detect(fullCandles, fullFreshness, options, boundary);
            var prefix = SetupDetector.Detect(
                prefixCandles,
                ZoneFreshnessAnalyzer.Analyze(prefixCandles, Options()),
                options,
                boundary);

            AssertEquivalent(prefix, historical);
        }
    }

    private static void AssertEquivalent(SetupDetectionResult expected, SetupDetectionResult actual)
    {
        Assert.Equal(
            expected.Setups.Select(value =>
                (value.Setup.SetupId, value.State, value.WatchingBarsObserved, value.TerminalAtUtc)),
            actual.Setups.Select(value =>
                (value.Setup.SetupId, value.State, value.WatchingBarsObserved, value.TerminalAtUtc)));
        Assert.Equal(
            expected.Events.Select(value =>
                (value.Setup.SetupId, value.Kind, value.State, value.AvailableAtUtc)),
            actual.Events.Select(value =>
                (value.Setup.SetupId, value.Kind, value.State, value.AvailableAtUtc)));
    }

    private static ZoneFreshnessResult RebuildFreshness(
        ZoneFreshnessResult canonical,
        IReadOnlyList<ZoneFreshnessEvent> events)
        => RebuildFreshness(canonical, canonical.Zones, events);

    private static ZoneFreshnessResult RebuildFreshness(
        ZoneFreshnessResult canonical,
        IReadOnlyList<ZoneFreshnessSummary> summaries,
        IReadOnlyList<ZoneFreshnessEvent> events)
    {
        var constructor = typeof(ZoneFreshnessResult).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            [typeof(SupplyDemandResult), typeof(IReadOnlyList<ZoneFreshnessSummary>), typeof(IReadOnlyList<ZoneFreshnessEvent>)],
            modifiers: null)!;
        return (ZoneFreshnessResult)constructor.Invoke(
            [
                canonical.SupplyDemand,
                Array.AsReadOnly(summaries.ToArray()),
                Array.AsReadOnly(events.ToArray()),
            ]);
    }

    private static SupplyDemandOptions Options() =>
        new(new CandleFeatureOptions(1, 1));

    private static Candle[] CreateDemandCandles(
        Timeframe timeframe,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] later)
    {
        var values = new[]
        {
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
        }.Concat(later).ToArray();
        var instrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var start = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);
        return values.Select((value, index) => new Candle(
            instrument,
            timeframe,
            start.Add(timeframe.Duration * index),
            start.Add(timeframe.Duration * (index + 1)),
            value.Item1,
            value.Item2,
            value.Item3,
            value.Item4,
            1m,
            new DataProviderId("BINANCE"),
            "RAW.V1")).ToArray();
    }
}
