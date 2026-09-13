using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class ApproachQualityAnalyzerTests
{
    [Fact]
    public void Analyze_DemandTouchUsesExactPreTouchWindowAndEmitsSeparateMetrics()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var options = Options(lookbackBars: 3);

        var result = ApproachQualityAnalyzer.Analyze(candles, options);

        var observation = Assert.Single(result.Observations);
        Assert.Equal(candles[3..6], observation.Window);
        Assert.DoesNotContain(candles[6], observation.Window);
        Assert.Equal(1m, observation.NetMovementAtr.Value);
        Assert.Equal(1m / 3m, observation.AverageSpeedAtrPerBar.Value);
        Assert.Equal(1m, observation.DirectionalBarFraction.Value);
        Assert.Equal(1m, observation.AverageRangeAtr.Value);
        Assert.Equal(1m, observation.RangeChangeRatio.Value);
        Assert.Equal(0m, observation.RangeContractionFraction.Value);
        Assert.Equal(2m / 3m, observation.DistanceToZoneAtr.Value);
        Assert.Equal(candles[5].CloseTimeUtc, observation.WindowAvailableAtUtc);
        Assert.Equal(candles[6].CloseTimeUtc, observation.AvailableAtUtc);
    }

    [Fact]
    public void Analyze_ExplicitFreshnessRetainsExactP4WithoutRerunningIt()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 11m, 12m),
            (12m, 13m, 10m, 11m),
            (11m, 12m, 9m, 10m),
            (10m, 11m, 7m, 8m));
        var options = Options(3);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);

        var result = ApproachQualityAnalyzer.Analyze(candles, freshness, options);

        Assert.Same(freshness, result.Freshness);
        Assert.Same(
            freshness.Events.Single(value => value.Kind == ZoneFreshnessEventKind.FirstTouch),
            Assert.Single(result.Observations).Touch);
    }

    [Fact]
    public void Analyze_ExplicitFreshnessRejectsSourceOrOptionMismatch()
    {
        var candles = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var options = Options(1);
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);

        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze(
            candles[..^1],
            freshness,
            options));
        Assert.Throws<ArgumentException>(() => ApproachQualityAnalyzer.Analyze(
            candles,
            freshness,
            new ApproachQualityOptions(
                new SupplyDemandOptions(new CandleFeatureOptions(2, 1)),
                1)));
    }

    private static ApproachQualityOptions Options(int lookbackBars) => new(
        supplyDemandOptions: new SupplyDemandOptions(
            featureOptions: new CandleFeatureOptions(1, 1)),
        lookbackBars: lookbackBars);

    private static readonly DateTimeOffset Start =
        new(2026, 9, 1, 0, 0, 0, TimeSpan.Zero);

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
