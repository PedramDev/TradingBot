using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Strategy;

namespace TradingBot.UnitTests.Strategy;

public sealed class SetupSourceProvenanceTests
{
    [Fact]
    public void Detect_ExactOriginatingP3P4ResultIsAccepted()
    {
        var candles = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, Options());

        var result = SetupDetector.Detect(
            candles,
            freshness,
            new SetupDetectionOptions(candles[0].Timeframe, 2),
            candles[^1].CloseTimeUtc);

        Assert.Empty(result.Setups);
        Assert.Empty(result.Events);
    }

    [Fact]
    public void Detect_LogicallyIdenticalClonedSourceSequenceIsAccepted()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());
        var clone = canonical.Select(Clone).ToArray();

        var result = SetupDetector.Detect(
            clone,
            freshness,
            new SetupDetectionOptions(clone[0].Timeframe, 2),
            clone[^1].CloseTimeUtc);

        Assert.Empty(result.Setups);
    }

    [Fact]
    public void Detect_UnrelatedEmptyP4ResultIsRejectedEvenWhenTargetStreamIsNonEmpty()
    {
        var target = CreateCandles(
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));
        var unrelated = CreateCandles();
        var unrelatedFreshness = ZoneFreshnessAnalyzer.Analyze(unrelated, Options());
        Assert.Empty(unrelatedFreshness.SupplyDemand.Zones);

        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            target,
            unrelatedFreshness,
            new SetupDetectionOptions(target[0].Timeframe, 2),
            target[^1].CloseTimeUtc));
    }

    [Fact]
    public void Detect_SourceInstrumentMismatchIsRejected()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());
        var differentInstrument = CreateCandles(
            instrument: new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT"));

        AssertRejected(differentInstrument, freshness);
    }

    [Fact]
    public void Detect_SourceProviderOrVersionMismatchIsRejected()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());

        AssertRejected(CreateCandles(provider: new DataProviderId("KRAKEN")), freshness);
        AssertRejected(CreateCandles(sourceVersion: "RAW.V2"), freshness);
    }

    [Fact]
    public void Detect_SourceTimeframeMismatchIsRejected()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());
        var differentTimeframe = CreateCandles(timeframe: Timeframe.FromMinutes(37));

        AssertRejected(differentTimeframe, freshness);
    }

    [Fact]
    public void Detect_CompatibleIdentityButDifferentCandleValueIsRejected()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());
        var changed = canonical.ToArray();
        var source = changed[1];
        changed[1] = new Candle(
            source.Instrument,
            source.Timeframe,
            source.OpenTimeUtc,
            source.CloseTimeUtc,
            source.Open,
            source.High,
            source.Low,
            source.Close + 0.25m,
            source.Volume,
            source.Provider,
            source.SourceVersion);

        AssertRejected(changed, freshness);
    }

    [Fact]
    public void Detect_DifferentSequenceLengthOrOrderIsRejected()
    {
        var canonical = CreateCandles();
        var freshness = ZoneFreshnessAnalyzer.Analyze(canonical, Options());

        AssertRejected(canonical[..1], freshness);
        AssertRejected([canonical[1], canonical[0]], freshness);
    }

    private static void AssertRejected(
        IReadOnlyList<Candle> supplied,
        ZoneFreshnessResult freshness)
    {
        Assert.Throws<ArgumentException>(() => SetupDetector.Detect(
            supplied,
            freshness,
            new SetupDetectionOptions(supplied[0].Timeframe, 2),
            supplied[^1].CloseTimeUtc));
    }

    private static SupplyDemandOptions Options() =>
        new(new CandleFeatureOptions(1, 1));

    private static Candle Clone(Candle source) => new(
        new Instrument(
            source.Instrument.Venue,
            source.Instrument.Symbol,
            source.Instrument.BaseAsset,
            source.Instrument.QuoteAsset,
            source.Instrument.InstrumentType),
        source.Timeframe,
        source.OpenTimeUtc,
        source.CloseTimeUtc,
        source.Open,
        source.High,
        source.Low,
        source.Close,
        source.Volume,
        new DataProviderId(source.Provider.Value),
        source.SourceVersion);

    private static Candle[] CreateCandles(
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        CreateCandles(
            Timeframe.FromMinutes(23),
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            new DataProviderId("BINANCE"),
            "RAW.V1",
            values.Length == 0
                ? [(10m, 11m, 9m, 10m), (10m, 12m, 9m, 11m)]
                : values);

    private static Candle[] CreateCandles(
        Timeframe? timeframe = null,
        Instrument? instrument = null,
        DataProviderId? provider = null,
        string? sourceVersion = "RAW.V1") =>
        CreateCandles(
            timeframe ?? Timeframe.FromMinutes(23),
            instrument ?? new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            provider ?? new DataProviderId("BINANCE"),
            sourceVersion,
            [(10m, 11m, 9m, 10m), (10m, 12m, 9m, 11m)]);

    private static Candle[] CreateCandles(
        Timeframe timeframe,
        Instrument instrument,
        DataProviderId provider,
        string? sourceVersion,
        IReadOnlyList<(decimal Open, decimal High, decimal Low, decimal Close)> values)
    {
        var start = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero);
        return values.Select((value, index) => new Candle(
            instrument,
            timeframe,
            start.Add(timeframe.Duration * index),
            start.Add(timeframe.Duration * (index + 1)),
            value.Open,
            value.High,
            value.Low,
            value.Close,
            1m,
            provider,
            sourceVersion)).ToArray();
    }
}
