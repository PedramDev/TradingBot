using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class CandleFeatureCalculatorTests
{
    [Fact]
    public void Calculate_WhenCandleIsBullish_ReturnsExactAnatomyAndRangeRatios()
    {
        var candle = CreateCandle(0, 100m, 115m, 95m, 110m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate([candle]).Points);

        Assert.Same(candle, point.Source);
        Assert.Equal(candle.CloseTimeUtc, point.AvailableAtUtc);
        Assert.Equal(20m, point.Range);
        Assert.Equal(10m, point.Body);
        Assert.Equal(5m, point.UpperWick);
        Assert.Equal(5m, point.LowerWick);
        AssertFeature(0.25m, point.UpperWickRange);
        AssertFeature(0.25m, point.LowerWickRange);
    }

    [Fact]
    public void Calculate_WhenCandleIsBearish_ReturnsExactAnatomy()
    {
        var candle = CreateCandle(0, 110m, 115m, 95m, 100m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate([candle]).Points);

        Assert.Equal(20m, point.Range);
        Assert.Equal(10m, point.Body);
        Assert.Equal(5m, point.UpperWick);
        Assert.Equal(5m, point.LowerWick);
        Assert.Equal(point.Range, point.Body + point.UpperWick + point.LowerWick);
    }

    [Fact]
    public void Calculate_WhenCandleIsDoji_ReturnsZeroBodyAndExactWicks()
    {
        var candle = CreateCandle(0, 100m, 110m, 90m, 100m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate([candle]).Points);

        Assert.Equal(0m, point.Body);
        Assert.Equal(10m, point.UpperWick);
        Assert.Equal(10m, point.LowerWick);
    }

    [Fact]
    public void Calculate_WhenCandleHasZeroRange_ReturnsZeroAnatomyAndUndefinedRangeRatios()
    {
        var candle = CreateCandle(0, 100m, 100m, 100m, 100m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate([candle]).Points);

        Assert.Equal(0m, point.Range);
        Assert.Equal(0m, point.Body);
        Assert.Equal(0m, point.UpperWick);
        Assert.Equal(0m, point.LowerWick);
        AssertUnavailable(FeatureValueStatus.ZeroDenominator, point.UpperWickRange);
        AssertUnavailable(FeatureValueStatus.ZeroDenominator, point.LowerWickRange);
    }

    [Fact]
    public void Calculate_TrueRangeUsesRangeForFirstCandleAndPreviousCloseForGaps()
    {
        var candles = new[]
        {
            CreateCandle(0, 100m, 105m, 95m, 102m),
            CreateCandle(15, 110m, 115m, 108m, 112m),
            CreateCandle(30, 90m, 94m, 85m, 88m),
        };

        var points = CandleFeatureCalculator.Calculate(candles).Points;

        Assert.Equal(10m, points[0].TrueRange);
        Assert.Equal(13m, points[1].TrueRange);
        Assert.Equal(27m, points[2].TrueRange);
    }

    [Fact]
    public void Calculate_WilderAtrBecomesReadyAtPeriodAndUsesDocumentedRecurrence()
    {
        var candles = new[]
        {
            CreateCandle(0, 10m, 12m, 9m, 10m),
            CreateCandle(15, 10m, 16m, 10m, 15m),
            CreateCandle(30, 15m, 24m, 15m, 20m),
            CreateCandle(45, 20m, 32m, 20m, 30m),
        };
        var options = new CandleFeatureOptions(atrPeriod: 3, atrPercentileLookback: 2);

        var points = CandleFeatureCalculator.Calculate(candles, options).Points;

        AssertUnavailable(FeatureValueStatus.InsufficientHistory, points[0].Atr);
        AssertUnavailable(FeatureValueStatus.InsufficientHistory, points[1].Atr);
        AssertFeature(6m, points[2].Atr);
        AssertFeature(8m, points[3].Atr);
        AssertFeature(1.5m, points[2].RangeAtr);
        AssertFeature(5m / 6m, points[2].BodyAtr);
    }

    [Fact]
    public void Calculate_WhenAtrPeriodIsOne_AtrEqualsTrueRangeImmediately()
    {
        var candle = CreateCandle(0, 100m, 105m, 95m, 102m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate(
            [candle],
            new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 1)).Points);

        AssertFeature(point.TrueRange, point.Atr);
    }

    [Fact]
    public void Calculate_WhenAtrIsZero_ReturnsAvailableZeroAtrAndUndefinedAtrRatios()
    {
        var candle = CreateCandle(0, 100m, 100m, 100m, 100m);

        var point = Assert.Single(CandleFeatureCalculator.Calculate(
            [candle],
            new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 1)).Points);

        AssertFeature(0m, point.Atr);
        AssertUnavailable(FeatureValueStatus.ZeroDenominator, point.RangeAtr);
        AssertUnavailable(FeatureValueStatus.ZeroDenominator, point.BodyAtr);
    }

    [Fact]
    public void Calculate_AtrPercentileUsesOnlyConfiguredPriorWindowWithMidRankTies()
    {
        var candles = new[]
        {
            CreateCandle(0, 10m, 11m, 9m, 10m),
            CreateCandle(15, 10m, 12m, 8m, 10m),
            CreateCandle(30, 10m, 13m, 7m, 10m),
            CreateCandle(45, 10m, 13m, 7m, 10m),
            CreateCandle(60, 10m, 10.5m, 9.5m, 10m),
        };
        var options = new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 3);

        var points = CandleFeatureCalculator.Calculate(candles, options).Points;

        AssertUnavailable(FeatureValueStatus.InsufficientHistory, points[2].AtrPercentile);
        AssertFeature(2.5m / 3m, points[3].AtrPercentile);
        AssertFeature(0m, points[4].AtrPercentile);
    }

    [Fact]
    public void Calculate_WhenPriorAtrValuesAreEqual_PercentileIsMidpoint()
    {
        var candles = Enumerable.Range(0, 4)
            .Select(index => CreateCandle(index * 15, 10m, 11m, 9m, 10m))
            .ToArray();

        var point = CandleFeatureCalculator.Calculate(
            candles,
            new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 3)).Points[^1];

        AssertFeature(0.5m, point.AtrPercentile);
    }

    [Fact]
    public void Calculate_WhenInputIsEmpty_ReturnsVersionedEmptySeriesWithEffectiveOptions()
    {
        var options = new CandleFeatureOptions(atrPeriod: 3, atrPercentileLookback: 5);

        var result = CandleFeatureCalculator.Calculate([], options);

        Assert.Empty(result.Points);
        Assert.Same(options, result.Options);
        Assert.Equal("P1.CANDLE_FEATURES.V1", result.DefinitionVersion);
    }

    [Theory]
    [InlineData(0, 10)]
    [InlineData(-1, 10)]
    [InlineData(10, 0)]
    [InlineData(10, -1)]
    public void CandleFeatureOptions_WhenAWindowIsNotPositive_RejectsIt(
        int atrPeriod,
        int percentileLookback)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CandleFeatureOptions(atrPeriod, percentileLookback));
    }

    [Fact]
    public void Calculate_WhenCandlesAreMissingDuplicatedOrOutOfOrder_RejectsInsteadOfRepairing()
    {
        var first = CreateCandle(0, 100m, 105m, 95m, 102m);
        var second = CreateCandle(15, 102m, 106m, 100m, 104m);
        var third = CreateCandle(30, 104m, 108m, 103m, 107m);

        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([first, third]));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([first, second, second]));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([second, first]));
    }

    [Fact]
    public void Calculate_WhenStreamsAreMixed_RejectsInstrumentTimeframeAndProviderChanges()
    {
        var first = CreateCandle(0, 100m, 105m, 95m, 102m);
        var otherInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");

        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([
            first,
            CreateCandle(15, 102m, 106m, 100m, 104m, instrument: otherInstrument)]));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([
            first,
            CreateCandle(15, 102m, 106m, 100m, 104m, timeframe: Timeframe.H1)]));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([
            first,
            CreateCandle(15, 102m, 106m, 100m, 104m, provider: new DataProviderId("OTHER"))]));
    }

    [Fact]
    public void Calculate_WhenFutureCandlesAreAppended_DoesNotRewritePriorFeatures()
    {
        var candles = new[]
        {
            CreateCandle(0, 100m, 105m, 95m, 102m),
            CreateCandle(15, 102m, 106m, 100m, 104m),
            CreateCandle(30, 104m, 108m, 103m, 107m),
            CreateCandle(45, 107m, 200m, 50m, 180m),
        };
        var options = new CandleFeatureOptions(atrPeriod: 2, atrPercentileLookback: 1);

        var prefix = CandleFeatureCalculator.Calculate(candles[..3], options).Points;
        var complete = CandleFeatureCalculator.Calculate(candles, options).Points;

        Assert.Equal(prefix, complete.Take(prefix.Count));
        Assert.Equal(
            CandleFeatureCalculator.Calculate(candles, options).Points,
            CandleFeatureCalculator.Calculate(candles, options).Points);
    }

    [Fact]
    public void Calculate_AtrPercentileEvictsValuesOutsidePriorWindow()
    {
        var candles = new[]
        {
            CreateCandle(0, 10m, 10.5m, 9.5m, 10m),
            CreateCandle(15, 10m, 12m, 8m, 10m),
            CreateCandle(30, 10m, 12.5m, 7.5m, 10m),
            CreateCandle(45, 10m, 11.5m, 8.5m, 10m),
        };

        var point = CandleFeatureCalculator.Calculate(
            candles,
            new CandleFeatureOptions(atrPeriod: 1, atrPercentileLookback: 2)).Points[^1];

        AssertFeature(0m, point.AtrPercentile);
    }

    [Fact]
    public void Calculate_UsesDefaultsAndSupportsDecimalBoundaryPrices()
    {
        var candle = CreateCandle(0, 0m, decimal.MaxValue, 0m, decimal.MaxValue);

        var result = CandleFeatureCalculator.Calculate([candle]);
        var point = Assert.Single(result.Points);

        Assert.Equal(CandleFeatureOptions.DefaultAtrPeriod, result.Options.AtrPeriod);
        Assert.Equal(
            CandleFeatureOptions.DefaultAtrPercentileLookback,
            result.Options.AtrPercentileLookback);
        Assert.Equal(decimal.MaxValue, point.Range);
        Assert.Equal(decimal.MaxValue, point.Body);
        Assert.Equal(decimal.MaxValue, point.TrueRange);
    }

    [Fact]
    public void Calculate_WhenInputOrMemberIsNull_RejectsIt()
    {
        var candle = CreateCandle(0, 100m, 105m, 95m, 102m);

        Assert.Throws<ArgumentNullException>(() => CandleFeatureCalculator.Calculate(null!));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([null!]));
        Assert.Throws<ArgumentException>(() => CandleFeatureCalculator.Calculate([candle, null!]));
    }

    [Fact]
    public void Calculate_WhenSourceVersionChanges_PreservesPerCandleProvenance()
    {
        var first = CreateCandle(0, 100m, 105m, 95m, 102m);
        var second = new Candle(
            first.Instrument,
            first.Timeframe,
            first.CloseTimeUtc,
            first.CloseTimeUtc.Add(first.Timeframe.Duration),
            102m,
            106m,
            100m,
            104m,
            1m,
            first.Provider,
            "V2");

        var points = CandleFeatureCalculator.Calculate([first, second]).Points;

        Assert.Equal("V1", points[0].Source.SourceVersion);
        Assert.Equal("V2", points[1].Source.SourceVersion);
    }

    [Fact]
    public void Calculate_AtrPercentileBecomesReadyOnlyAfterConfiguredPriorAvailableAtrs()
    {
        var candles = Enumerable.Range(0, 5)
            .Select(index => CreateCandle(index * 15, 10m, 11m, 9m, 10m))
            .ToArray();
        var options = new CandleFeatureOptions(atrPeriod: 3, atrPercentileLookback: 2);

        var points = CandleFeatureCalculator.Calculate(candles, options).Points;

        AssertUnavailable(FeatureValueStatus.InsufficientHistory, points[1].Atr);
        AssertFeature(2m, points[2].Atr);
        AssertUnavailable(FeatureValueStatus.InsufficientHistory, points[3].AtrPercentile);
        AssertFeature(0.5m, points[4].AtrPercentile);
    }

    [Fact]
    public void Calculate_ReturnsReadOnlyPointCollection()
    {
        var result = CandleFeatureCalculator.Calculate([
            CreateCandle(0, 100m, 105m, 95m, 102m)]);
        var collection = Assert.IsAssignableFrom<ICollection<CandleFeaturePoint>>(result.Points);

        Assert.True(collection.IsReadOnly);
        Assert.Throws<NotSupportedException>(() => collection.Add(result.Points[0]));
    }

    [Fact]
    public void Calculate_WhenNonDefaultTimeframeIsContiguous_AcceptsIt()
    {
        var candles = new[]
        {
            CreateCandle(0, 100m, 105m, 95m, 102m, timeframe: Timeframe.H1),
            CreateCandle(60, 102m, 106m, 100m, 104m, timeframe: Timeframe.H1),
        };

        var points = CandleFeatureCalculator.Calculate(candles).Points;

        Assert.Equal(2, points.Count);
        Assert.All(points, point => Assert.Equal(Timeframe.H1, point.Source.Timeframe));
    }

    private static readonly DateTimeOffset Start =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");

    private static Candle CreateCandle(
        int openMinute,
        decimal open,
        decimal high,
        decimal low,
        decimal close,
        Instrument? instrument = null,
        Timeframe? timeframe = null,
        DataProviderId? provider = null)
    {
        var actualTimeframe = timeframe ?? Timeframe.M15;
        var openTime = Start.AddMinutes(openMinute);
        return new Candle(
            instrument ?? Instrument,
            actualTimeframe,
            openTime,
            openTime.Add(actualTimeframe.Duration),
            open,
            high,
            low,
            close,
            1m,
            provider ?? new DataProviderId("BINANCE"),
            "V1");
    }

    private static void AssertFeature(decimal expected, FeatureValue actual)
    {
        Assert.Equal(FeatureValueStatus.Available, actual.Status);
        Assert.Equal(expected, actual.Value);
    }

    private static void AssertUnavailable(FeatureValueStatus expectedStatus, FeatureValue actual)
    {
        Assert.Equal(expectedStatus, actual.Status);
        Assert.Null(actual.Value);
    }
}
