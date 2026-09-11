namespace TradingBot.Analysis;

public sealed record CandleFeatureOptions
{
    public const int DefaultAtrPeriod = 14;
    public const int DefaultAtrPercentileLookback = 100;

    public CandleFeatureOptions(
        int atrPeriod = DefaultAtrPeriod,
        int atrPercentileLookback = DefaultAtrPercentileLookback)
    {
        if (atrPeriod <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(atrPeriod), "ATR period must be positive.");
        }

        if (atrPercentileLookback <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(atrPercentileLookback),
                "ATR percentile lookback must be positive.");
        }

        AtrPeriod = atrPeriod;
        AtrPercentileLookback = atrPercentileLookback;
    }

    public int AtrPeriod { get; }

    public int AtrPercentileLookback { get; }
}
