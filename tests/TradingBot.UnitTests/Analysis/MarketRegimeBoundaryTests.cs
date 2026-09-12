using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class MarketRegimeBoundaryTests
{
    [Fact]
    public void Analyze_CustomVolatilityThresholdEqualitiesEnterHoldAndExitDeterministically()
    {
        var candles = CreateCandlesWithRanges(1m, 2m, 3m, 4m, 10m, 5m, 4.5m, 1m, 4m, 4.25m);
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 4),
            lowVolatilityEnter: 0.25m,
            lowVolatilityExit: 0.50m,
            highVolatilityExit: 0.50m,
            highVolatilityEnter: 0.75m);

        var points = MarketRegimeAnalyzer.Analyze(candles, options).Points.Skip(4).ToArray();

        Assert.Equal([1m, 0.75m, 0.50m, 0m, 0.25m, 0.50m], points.Select(PointPercentile));
        Assert.Equal(
            [
                VolatilityRegime.High,
                VolatilityRegime.High,
                VolatilityRegime.Normal,
                VolatilityRegime.Low,
                VolatilityRegime.Low,
                VolatilityRegime.Normal,
            ],
            points.Select(value => value.Volatility));
    }

    [Fact]
    public void Analyze_MixedLatestLabelsProduceTransition()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (12m, 17m, 8m, 12m),
            (5m, 13m, 2m, 5m),
            (8m, 14m, 5m, 8m));
        var options = new MarketRegimeOptions(
            OneBarSwingOptions(),
            new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 1);

        var point = MarketRegimeAnalyzer.Analyze(candles, options).Points[^1];

        Assert.Equal(SwingLabel.HigherHigh, point.LatestHighLabel);
        Assert.Equal(SwingLabel.LowerLow, point.LatestLowLabel);
        Assert.Equal(TrendRegime.Transition, point.RawTrendCandidate);
        Assert.Equal(TrendRegime.Transition, point.Trend);
    }

    [Fact]
    public void Analyze_IsDeterministicAndFutureAppendDoesNotRewritePrefix()
    {
        var candles = CreateCandlesWithRanges(1m, 2m, 3m, 4m, 10m, 5m, 4.5m, 1m, 4m, 4.25m);
        var options = new MarketRegimeOptions(
            OneBarSwingOptions(),
            new CandleFeatureOptions(1, 4));

        var first = MarketRegimeAnalyzer.Analyze(candles, options);
        var repeat = MarketRegimeAnalyzer.Analyze(candles, options);
        var prefix = MarketRegimeAnalyzer.Analyze(candles[..8], options);

        Assert.Equal(first.Points, repeat.Points);
        Assert.Equal(prefix.Points, first.Points.Take(prefix.Points.Count));
    }

    [Fact]
    public void Analyze_EmptyInputReturnsVersionedReadOnlySeriesWithEffectiveOptions()
    {
        var options = new MarketRegimeOptions(
            OneBarSwingOptions(),
            new CandleFeatureOptions(1, 2),
            trendConfirmationBars: 3);

        var result = MarketRegimeAnalyzer.Analyze([], options);

        Assert.Empty(result.Points);
        Assert.Same(options, result.Options);
        Assert.Equal("P7.MARKET_REGIME.V1", result.DefinitionVersion);
        Assert.Equal(CandleFeatureSeries.CurrentDefinitionVersion, result.CandleFeatureDefinitionVersion);
        Assert.Equal(SwingStructureResult.CurrentDefinitionVersion, result.SwingDefinitionVersion);
        Assert.Throws<NotSupportedException>(() =>
            ((IList<MarketRegimePoint>)result.Points).Add(null!));
    }

    [Fact]
    public void Analyze_NullOrInvalidCandleStreamsFailExplicitly()
    {
        Assert.Throws<ArgumentNullException>(() => MarketRegimeAnalyzer.Analyze(null!));

        var candles = CreateCandlesWithRanges(2m, 2m, 2m);
        var mixedInstrument = Copy(
            candles[1],
            instrument: new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT"));
        var mixedProvider = Copy(candles[1], provider: new DataProviderId("OTHER"));
        var mixedTimeframe = Copy(candles[1], timeframe: Timeframe.H1);

        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[0], candles[0]]));
        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[0], candles[2]]));
        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[1], candles[0]]));
        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[0], mixedInstrument]));
        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[0], mixedProvider]));
        Assert.Throws<ArgumentException>(() => MarketRegimeAnalyzer.Analyze([candles[0], mixedTimeframe]));
    }

    [Fact]
    public void Options_RejectInvalidTrendConfirmationAndVolatilityThresholdOrdering()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new MarketRegimeOptions(trendConfirmationBars: 0));
        Assert.Throws<ArgumentException>(() =>
            new MarketRegimeOptions(lowVolatilityEnter: -0.01m));
        Assert.Throws<ArgumentException>(() =>
            new MarketRegimeOptions(lowVolatilityEnter: 0.30m, lowVolatilityExit: 0.30m));
        Assert.Throws<ArgumentException>(() =>
            new MarketRegimeOptions(lowVolatilityExit: 0.71m, highVolatilityExit: 0.70m));
        Assert.Throws<ArgumentException>(() =>
            new MarketRegimeOptions(highVolatilityExit: 0.80m, highVolatilityEnter: 0.80m));
        Assert.Throws<ArgumentException>(() =>
            new MarketRegimeOptions(highVolatilityEnter: 1.01m));
    }

    private static decimal PointPercentile(MarketRegimePoint point) =>
        Assert.IsType<decimal>(point.AtrPercentile.Value);

    private static SwingStructureOptions OneBarSwingOptions() =>
        new(
            microWindow: new SwingWindow(1, 1),
            minorWindow: new SwingWindow(2, 2),
            majorWindow: new SwingWindow(3, 3),
            structureDegree: SwingDegree.Micro);

    private static Candle[] CreateCandlesWithRanges(params decimal[] ranges) =>
        CreateCandles(ranges
            .Select(range => (10m, 10m + (range / 2m), 10m - (range / 2m), 10m))
            .ToArray());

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

    private static Candle Copy(
        Candle source,
        Instrument? instrument = null,
        Timeframe? timeframe = null,
        DataProviderId? provider = null)
    {
        var effectiveTimeframe = timeframe ?? source.Timeframe;
        return new Candle(
            instrument ?? source.Instrument,
            effectiveTimeframe,
            source.OpenTimeUtc,
            source.OpenTimeUtc + effectiveTimeframe.Duration,
            source.Open,
            source.High,
            source.Low,
            source.Close,
            source.Volume,
            provider ?? source.Provider,
            source.SourceVersion);
    }

    private static readonly DateTimeOffset Start =
        new(2026, 4, 2, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
}
