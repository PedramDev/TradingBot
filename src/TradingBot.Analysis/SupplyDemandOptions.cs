namespace TradingBot.Analysis;

public sealed record SupplyDemandOptions
{
    public SupplyDemandOptions(
        CandleFeatureOptions? featureOptions = null,
        int maximumBaseCandles = 3,
        decimal baseMaxRangeAtr = 1m,
        decimal baseMaxBodyRange = 0.5m,
        decimal legMinBodyAtr = 0.5m)
    {
        if (maximumBaseCandles <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maximumBaseCandles),
                "Maximum base candles must be positive.");
        }

        if (baseMaxRangeAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(baseMaxRangeAtr));
        }

        if (baseMaxBodyRange is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(baseMaxBodyRange));
        }

        if (legMinBodyAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(legMinBodyAtr));
        }

        FeatureOptions = featureOptions ?? new CandleFeatureOptions();
        MaximumBaseCandles = maximumBaseCandles;
        BaseMaxRangeAtr = baseMaxRangeAtr;
        BaseMaxBodyRange = baseMaxBodyRange;
        LegMinBodyAtr = legMinBodyAtr;
    }

    public CandleFeatureOptions FeatureOptions { get; }

    public int MaximumBaseCandles { get; }

    public decimal BaseMaxRangeAtr { get; }

    public decimal BaseMaxBodyRange { get; }

    public decimal LegMinBodyAtr { get; }
}
