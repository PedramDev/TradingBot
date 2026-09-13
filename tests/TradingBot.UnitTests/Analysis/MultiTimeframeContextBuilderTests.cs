using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.UnitTests.Analysis;

public sealed class MultiTimeframeContextBuilderTests
{
    [Fact]
    public void Build_AllBullishSlicesAreAlignedBullish()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Bullish),
            CreateSource(Timeframe.H1, TrendFixture.Bullish),
            CreateSource(Timeframe.H4, TrendFixture.Bullish));

        Assert.Equal(MultiTimeframeRelationship.AlignedBullish, result.Relationship);
        Assert.Equal(
            [Timeframe.M15, Timeframe.H1, Timeframe.H4],
            result.Slices.Select(value => value.Timeframe));
        Assert.All(result.Slices, slice =>
        {
            Assert.Equal(TimeframeContextSliceStatus.Available, slice.Status);
            Assert.Equal(TimeframeDirectionalState.Bullish, slice.Direction);
            Assert.Equal(TrendRegime.BullTrend, slice.Regime!.Trend);
        });
    }

    [Fact]
    public void Build_AllBearishSlicesAreAlignedBearish()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Bearish),
            CreateSource(Timeframe.H1, TrendFixture.Bearish),
            CreateSource(Timeframe.H4, TrendFixture.Bearish));

        Assert.Equal(MultiTimeframeRelationship.AlignedBearish, result.Relationship);
        Assert.All(result.Slices, value =>
            Assert.Equal(TimeframeDirectionalState.Bearish, value.Direction));
    }

    [Fact]
    public void Build_BullishMajorityAgainstHigherBearishRemainsMixed()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Bullish),
            CreateSource(Timeframe.H1, TrendFixture.Bullish),
            CreateSource(Timeframe.H4, TrendFixture.Bearish));

        Assert.Equal(MultiTimeframeRelationship.Mixed, result.Relationship);
        Assert.Equal(
            [
                TimeframeDirectionalState.Bullish,
                TimeframeDirectionalState.Bullish,
                TimeframeDirectionalState.Bearish,
            ],
            result.Slices.Select(value => value.Direction));
    }

    [Fact]
    public void Build_HigherBullishAgainstLowerBearishRemainsMixed()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Bearish),
            CreateSource(Timeframe.H1, TrendFixture.Bearish),
            CreateSource(Timeframe.H4, TrendFixture.Bullish));

        Assert.Equal(MultiTimeframeRelationship.Mixed, result.Relationship);
    }

    [Fact]
    public void Build_NeutralSlicesDoNotConflictWithDirectionalSlice()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Neutral),
            CreateSource(Timeframe.H1, TrendFixture.Bullish),
            CreateSource(Timeframe.H4, TrendFixture.Neutral));

        Assert.Equal(MultiTimeframeRelationship.AlignedBullish, result.Relationship);
        Assert.Equal(
            [
                TimeframeDirectionalState.Neutral,
                TimeframeDirectionalState.Bullish,
                TimeframeDirectionalState.Neutral,
            ],
            result.Slices.Select(value => value.Direction));
    }

    [Fact]
    public void Build_AllValidNondirectionalSlicesAreNeutral()
    {
        var result = Build(
            CreateSource(Timeframe.M15, TrendFixture.Neutral),
            CreateSource(Timeframe.H1, TrendFixture.Neutral),
            CreateSource(Timeframe.H4, TrendFixture.Neutral));

        Assert.Equal(MultiTimeframeRelationship.Neutral, result.Relationship);
    }

    [Fact]
    public void Build_MissingConfiguredTimeframeIsExplicitlyInsufficient()
    {
        var options = new MultiTimeframeContextOptions(
            [Timeframe.M15, Timeframe.H1, Timeframe.H4]);
        var sources = new[]
        {
            CreateSource(Timeframe.M15, TrendFixture.Bullish),
            CreateSource(Timeframe.H4, TrendFixture.Bullish),
        };

        var result = MultiTimeframeContextBuilder.Build(sources, options, AsOfUtc);

        Assert.Equal(MultiTimeframeRelationship.InsufficientData, result.Relationship);
        var missing = result.Slices[1];
        Assert.Equal(Timeframe.H1, missing.Timeframe);
        Assert.Equal(TimeframeContextSliceStatus.InsufficientData, missing.Status);
        Assert.Equal(TimeframeDirectionalState.Missing, missing.Direction);
        Assert.Null(missing.SourceStateAvailableAtUtc);
        Assert.Null(missing.LatestClosedCandle);
        Assert.Empty(missing.LiquidityStates);
    }

    [Fact]
    public void Build_ExplicitManifestIsRetainedByResultAndMissingSlices()
    {
        var options = new MultiTimeframeContextOptions([Timeframe.M15, Timeframe.H1]);
        var source = CreateSource(Timeframe.M15, TrendFixture.Bullish);
        var manifest = new ContextSourceIdentity(
            Instrument,
            new DataProviderId("BINANCE"),
            "V1");

        var result = MultiTimeframeContextBuilder.Build([source], options, AsOfUtc, manifest);

        Assert.Equal(manifest, result.SourceIdentity);
        Assert.All(result.Slices, value => Assert.Equal(manifest, value.SourceIdentity));
        Assert.Equal(TimeframeContextSliceStatus.InsufficientData, result.Slices[1].Status);
        Assert.Null(result.Slices[1].LatestClosedCandle);
        Assert.Equal(MultiTimeframeRelationship.InsufficientData, result.Relationship);
    }

    [Fact]
    public void Build_ExplicitManifestRejectsEverySourceIdentityMismatch()
    {
        var source = CreateSource(Timeframe.M15, TrendFixture.Bullish);
        var options = new MultiTimeframeContextOptions([Timeframe.M15]);

        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [source], options, AsOfUtc,
            new ContextSourceIdentity(
                new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT"),
                new DataProviderId("BINANCE"),
                "V1")));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [source], options, AsOfUtc,
            new ContextSourceIdentity(Instrument, new DataProviderId("KRAKEN"), "V1")));
        Assert.Throws<ArgumentException>(() => MultiTimeframeContextBuilder.Build(
            [source], options, AsOfUtc,
            new ContextSourceIdentity(Instrument, new DataProviderId("BINANCE"), "V2")));
    }

    internal static MultiTimeframeContextResult Build(params TimeframeContextSource[] sources)
    {
        var options = new MultiTimeframeContextOptions(sources
            .Select(value => value.Timeframe)
            .OrderBy(value => value.Minutes)
            .ToArray());
        return MultiTimeframeContextBuilder.Build(sources, options, AsOfUtc);
    }

    internal static TimeframeContextSource CreateSource(
        Timeframe timeframe,
        TrendFixture fixture,
        int trendConfirmationBars = 1)
    {
        var candles = CreateCandles(timeframe, Values(fixture));
        var regime = MarketRegimeAnalyzer.Analyze(
            candles,
            RegimeOptions(trendConfirmationBars));
        return new TimeframeContextSource(timeframe, candles, regime);
    }

    internal static MarketRegimeOptions RegimeOptions(int trendConfirmationBars = 1) => new(
        swingOptions: SwingOptions(),
        featureOptions: new CandleFeatureOptions(1, 1),
        trendConfirmationBars: trendConfirmationBars);

    internal static SwingStructureOptions SwingOptions() => new(
        microWindow: new SwingWindow(1, 1),
        minorWindow: new SwingWindow(1, 1),
        majorWindow: new SwingWindow(1, 1),
        structureDegree: SwingDegree.Micro);

    internal static (decimal Open, decimal High, decimal Low, decimal Close)[] Values(
        TrendFixture fixture) => fixture switch
        {
            TrendFixture.Bullish =>
            [
                (7m, 10m, 5m, 7m),
                (10m, 15m, 9m, 10m),
                (8m, 12m, 4m, 8m),
                (12m, 17m, 10m, 12m),
                (9m, 13m, 6m, 9m),
                (12m, 14m, 8m, 12m),
                (18m, 19m, 9m, 18m),
            ],
            TrendFixture.Bearish =>
            [
                (7m, 10m, 5m, 7m),
                (10m, 15m, 9m, 10m),
                (8m, 12m, 4m, 8m),
                (10m, 14m, 8m, 10m),
                (5m, 11m, 2m, 5m),
                (8m, 12m, 5m, 8m),
            ],
            TrendFixture.Neutral =>
            [
                (7m, 10m, 5m, 7m),
                (10m, 15m, 7m, 10m),
                (8m, 11m, 4m, 8m),
                (10m, 15m, 8m, 10m),
                (8m, 12m, 4m, 8m),
                (9m, 13m, 6m, 9m),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(fixture)),
        };

    internal static Candle[] CreateCandles(
        Timeframe timeframe,
        IReadOnlyList<(decimal Open, decimal High, decimal Low, decimal Close)> values,
        Instrument? instrument = null,
        DataProviderId? provider = null,
        string? sourceVersion = "V1") =>
        values.Select((value, index) =>
        {
            var openTime = Start.AddTicks(timeframe.Duration.Ticks * index);
            return new Candle(
                instrument ?? Instrument,
                timeframe,
                openTime,
                openTime.Add(timeframe.Duration),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                provider ?? new DataProviderId("BINANCE"),
                sourceVersion);
        }).ToArray();

    internal enum TrendFixture
    {
        Bullish,
        Bearish,
        Neutral,
    }

    internal static readonly DateTimeOffset Start = DateTimeOffset.UnixEpoch;

    internal static readonly DateTimeOffset AsOfUtc = Start.AddDays(2);

    internal static readonly Instrument Instrument =
        new("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
}
