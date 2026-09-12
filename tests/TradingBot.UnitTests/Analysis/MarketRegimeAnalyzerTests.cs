using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class MarketRegimeAnalyzerTests
{
    [Fact]
    public void Analyze_SwitchFromStableBullToBearRequiresFullConfirmationWindow()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (12m, 17m, 10m, 12m),
            (9m, 13m, 6m, 9m),
            (12m, 14m, 8m, 12m),
            (18m, 19m, 9m, 18m),
            (3m, 18m, 2m, 3m),
            (4m, 16m, 3m, 4m),
            (5m, 17m, 4m, 5m),
            (4m, 15m, 3m, 4m),
            (5m, 16m, 2.5m, 5m));
        var options = new MarketRegimeOptions(
            OneBarSwingOptions(),
            new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 2);

        var result = MarketRegimeAnalyzer.Analyze(candles, options);

        Assert.Equal(TrendRegime.BullTrend, result.Points[6].Trend);
        Assert.Equal(TrendRegime.BearTrend, result.Points[10].RawTrendCandidate);
        Assert.Equal(TrendRegime.Transition, result.Points[10].Trend);
        Assert.Equal(TrendRegime.BearTrend, result.Points[11].Trend);
    }

    [Fact]
    public void Analyze_TransitionRetainsStableTrendForImmediateReturn()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (12m, 17m, 10m, 12m),
            (9m, 13m, 6m, 9m),
            (12m, 14m, 8m, 12m),
            (18m, 19m, 9m, 18m),
            (15m, 18m, 10m, 15m),
            (14m, 16m, 11m, 14m),
            (16m, 19m, 12m, 16m),
            (14m, 16m, 13m, 14m),
            (18m, 21m, 14m, 18m),
            (16m, 18m, 15m, 16m));
        var options = new MarketRegimeOptions(
            OneBarSwingOptions(equalTolerance: 0m),
            new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 2);

        var result = MarketRegimeAnalyzer.Analyze(candles, options);

        Assert.Equal(TrendRegime.BullTrend, result.Points[7].Trend);
        Assert.Equal(TrendRegime.Transition, result.Points[10].RawTrendCandidate);
        Assert.Equal(TrendRegime.Transition, result.Points[10].Trend);
        Assert.Equal(TrendRegime.BullTrend, result.Points[12].RawTrendCandidate);
        Assert.Equal(TrendRegime.BullTrend, result.Points[12].Trend);
    }

    [Fact]
    public void Analyze_EqualHighAndEqualLowProduceRangeCandidate()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 7m, 10m),
            (8m, 11m, 4m, 8m),
            (10m, 15m, 8m, 10m),
            (8m, 12m, 4m, 8m),
            (9m, 13m, 6m, 9m));
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 1);

        var point = MarketRegimeAnalyzer.Analyze(candles, options).Points[^1];

        Assert.Equal(SwingLabel.EqualHigh, point.LatestHighLabel);
        Assert.Equal(SwingLabel.EqualLow, point.LatestLowLabel);
        Assert.Equal(TrendRegime.Range, point.RawTrendCandidate);
        Assert.Equal(TrendRegime.Range, point.Trend);
    }

    [Fact]
    public void Analyze_LowerHighAndLowerLowProduceBearCandidate()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (10m, 14m, 8m, 10m),
            (5m, 11m, 2m, 5m),
            (8m, 12m, 5m, 8m));
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 1);

        var point = MarketRegimeAnalyzer.Analyze(candles, options).Points[^1];

        Assert.Equal(SwingLabel.LowerHigh, point.LatestHighLabel);
        Assert.Equal(SwingLabel.LowerLow, point.LatestLowLabel);
        Assert.Equal(TrendRegime.BearTrend, point.RawTrendCandidate);
        Assert.Equal(TrendRegime.BearTrend, point.Trend);
    }

    [Fact]
    public void Analyze_VolatilityUsesPriorOnlyPercentileWithEnterAndExitHysteresis()
    {
        var candles = CreateCandlesWithRanges(1m, 2m, 3m, 4m, 10m, 5m, 4m, 1m, 3m, 4m);
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 4));

        var result = MarketRegimeAnalyzer.Analyze(candles, options);

        Assert.All(result.Points.Take(4), point =>
        {
            Assert.Equal(FeatureValueStatus.InsufficientHistory, point.AtrPercentile.Status);
            Assert.Equal(VolatilityRegime.InsufficientHistory, point.Volatility);
        });
        Assert.Equal(
            [
                VolatilityRegime.High,
                VolatilityRegime.High,
                VolatilityRegime.Normal,
                VolatilityRegime.Low,
                VolatilityRegime.Low,
                VolatilityRegime.Normal,
            ],
            result.Points.Skip(4).Select(value => value.Volatility));
    }

    [Fact]
    public void Analyze_BullCandidateRequiresConfiguredConsecutiveClosedCandles()
    {
        var candles = CreateCandles(
            (7m, 10m, 5m, 7m),
            (10m, 15m, 9m, 10m),
            (8m, 12m, 4m, 8m),
            (12m, 17m, 10m, 12m),
            (9m, 13m, 6m, 9m),
            (12m, 14m, 8m, 12m),
            (18m, 19m, 9m, 18m));
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 1),
            trendConfirmationBars: 2);

        var result = MarketRegimeAnalyzer.Analyze(candles, options);

        Assert.Equal(TrendRegime.BullTrend, result.Points[5].RawTrendCandidate);
        Assert.Equal(TrendRegime.Transition, result.Points[5].Trend);
        Assert.Equal(TrendRegime.BullTrend, result.Points[6].RawTrendCandidate);
        Assert.Equal(TrendRegime.BullTrend, result.Points[6].Trend);
        Assert.Equal(2, result.Points[5].ConfirmedHighCount);
        Assert.Equal(2, result.Points[5].ConfirmedLowCount);
    }

    [Fact]
    public void Analyze_BeforeTwoConfirmedSwingsPerSideReportsStructuralInsufficientHistory()
    {
        var candles = CreateCandles(
            (10m, 11m, 9m, 10m),
            (12m, 15m, 11m, 12m),
            (10m, 12m, 9m, 10m));
        var options = new MarketRegimeOptions(
            swingOptions: OneBarSwingOptions(),
            featureOptions: new CandleFeatureOptions(1, 1));

        var result = MarketRegimeAnalyzer.Analyze(candles, options);

        Assert.Equal(candles.Length, result.Points.Count);
        Assert.All(result.Points, point =>
            Assert.Equal(TrendRegime.InsufficientHistory, point.Trend));
        Assert.Equal(
            candles.Select(value => value.CloseTimeUtc),
            result.Points.Select(value => value.AvailableAtUtc));
    }

    private static SwingStructureOptions OneBarSwingOptions(decimal equalTolerance = 0m) =>
        new(
            microWindow: new SwingWindow(1, 1),
            minorWindow: new SwingWindow(2, 2),
            majorWindow: new SwingWindow(3, 3),
            structureDegree: SwingDegree.Micro,
            equalTolerance: equalTolerance);

    private static readonly DateTimeOffset Start =
        new(2026, 4, 1, 0, 0, 0, TimeSpan.Zero);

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

    private static Candle[] CreateCandlesWithRanges(params decimal[] ranges) =>
        CreateCandles(ranges
            .Select(range => (10m, 10m + (range / 2m), 10m - (range / 2m), 10m))
            .ToArray());
}
