using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record MarketRegimePoint(
    Candle Source,
    TrendRegime RawTrendCandidate,
    TrendRegime Trend,
    VolatilityRegime Volatility,
    FeatureValue AtrPercentile,
    SwingLabel? LatestHighLabel,
    SwingLabel? LatestLowLabel,
    int ConfirmedHighCount,
    int ConfirmedLowCount)
{
    public DateTimeOffset AvailableAtUtc => Source.CloseTimeUtc;
}

public sealed class MarketRegimeSeries
{
    internal MarketRegimeSeries(
        MarketRegimeOptions options,
        IReadOnlyList<MarketRegimePoint> points)
    {
        Options = options;
        Points = points;
    }

    public const string CurrentDefinitionVersion = "P7.MARKET_REGIME.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SwingDefinitionVersion => SwingStructureResult.CurrentDefinitionVersion;

    public MarketRegimeOptions Options { get; }

    public IReadOnlyList<MarketRegimePoint> Points { get; }
}
