using System.Reflection;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class SetupSourceCoherenceTests
{
    [Fact]
    public void Detect_P4SummaryContradictsEventLifecycle_Throws()
    {
        var timeframe = Timeframe.FromMinutes(10);
        var candles = CreateDemandCandles(timeframe);
        var canonical = ZoneFreshnessAnalyzer.Analyze(candles, SupplyDemandOptions());
        var zone = Assert.Single(canonical.SupplyDemand.Zones);
        var malformedSummary = new ZoneFreshnessSummary(
            zone,
            ZoneFreshnessState.Invalidated,
            0,
            ZoneMetric.NotObserved,
            true,
            0,
            zone.ConfirmedAtUtc);
        var malformed = RebuildFreshness(canonical, [malformedSummary]);

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            candles,
            malformed,
            new SetupDetectionOptions(timeframe, 2),
            candles[^1].CloseTimeUtc));
    }

    private static ZoneFreshnessResult RebuildFreshness(
        ZoneFreshnessResult canonical,
        IReadOnlyList<ZoneFreshnessSummary> summaries)
    {
        var constructor = typeof(ZoneFreshnessResult).GetConstructor(
            BindingFlags.Instance | BindingFlags.NonPublic,
            binder: null,
            [typeof(SupplyDemandResult), typeof(IReadOnlyList<ZoneFreshnessSummary>), typeof(IReadOnlyList<ZoneFreshnessEvent>)],
            modifiers: null)!;
        return (ZoneFreshnessResult)constructor.Invoke(
            [canonical.SupplyDemand, summaries, canonical.Events]);
    }

    private static SupplyDemandOptions SupplyDemandOptions() =>
        new(new CandleFeatureOptions(1, 1));

    private static Candle[] CreateDemandCandles(Timeframe timeframe)
    {
        var instrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var start = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero);
        var values = new[]
        {
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
        };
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
