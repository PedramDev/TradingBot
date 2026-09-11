namespace TradingBot.Analysis;

public sealed class CandleFeatureSeries
{
    internal CandleFeatureSeries(
        CandleFeatureOptions options,
        IReadOnlyList<CandleFeaturePoint> points)
    {
        Options = options;
        Points = points;
    }

    public const string CurrentDefinitionVersion = "P1.CANDLE_FEATURES.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public CandleFeatureOptions Options { get; }

    public IReadOnlyList<CandleFeaturePoint> Points { get; }
}
