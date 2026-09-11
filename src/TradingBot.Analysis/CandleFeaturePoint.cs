using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record CandleFeaturePoint
{
    internal CandleFeaturePoint(
        Candle source,
        decimal range,
        decimal body,
        decimal upperWick,
        decimal lowerWick,
        decimal trueRange,
        FeatureValue atr,
        FeatureValue upperWickRange,
        FeatureValue lowerWickRange,
        FeatureValue rangeAtr,
        FeatureValue bodyAtr,
        FeatureValue atrPercentile)
    {
        Source = source;
        Range = range;
        Body = body;
        UpperWick = upperWick;
        LowerWick = lowerWick;
        TrueRange = trueRange;
        Atr = atr;
        UpperWickRange = upperWickRange;
        LowerWickRange = lowerWickRange;
        RangeAtr = rangeAtr;
        BodyAtr = bodyAtr;
        AtrPercentile = atrPercentile;
    }

    public Candle Source { get; }

    public DateTimeOffset AvailableAtUtc => Source.CloseTimeUtc;

    public decimal Range { get; }

    public decimal Body { get; }

    public decimal UpperWick { get; }

    public decimal LowerWick { get; }

    public decimal TrueRange { get; }

    public FeatureValue Atr { get; }

    public FeatureValue UpperWickRange { get; }

    public FeatureValue LowerWickRange { get; }

    public FeatureValue RangeAtr { get; }

    public FeatureValue BodyAtr { get; }

    public FeatureValue AtrPercentile { get; }
}
