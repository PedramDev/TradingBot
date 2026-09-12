namespace TradingBot.Analysis;

public sealed record MarketRegimeOptions
{
    public MarketRegimeOptions(
        SwingStructureOptions? swingOptions = null,
        CandleFeatureOptions? featureOptions = null,
        int trendConfirmationBars = 2,
        decimal lowVolatilityEnter = 0.20m,
        decimal lowVolatilityExit = 0.30m,
        decimal highVolatilityExit = 0.70m,
        decimal highVolatilityEnter = 0.80m)
    {
        if (trendConfirmationBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trendConfirmationBars));
        }

        if (lowVolatilityEnter < 0m ||
            lowVolatilityEnter >= lowVolatilityExit ||
            lowVolatilityExit > highVolatilityExit ||
            highVolatilityExit >= highVolatilityEnter ||
            highVolatilityEnter > 1m)
        {
            throw new ArgumentException(
                "Volatility thresholds must satisfy 0 <= low enter < low exit <= high exit < high enter <= 1.");
        }

        SwingOptions = swingOptions ?? new SwingStructureOptions();
        FeatureOptions = featureOptions ?? new CandleFeatureOptions();
        TrendConfirmationBars = trendConfirmationBars;
        LowVolatilityEnter = lowVolatilityEnter;
        LowVolatilityExit = lowVolatilityExit;
        HighVolatilityExit = highVolatilityExit;
        HighVolatilityEnter = highVolatilityEnter;
    }

    public SwingStructureOptions SwingOptions { get; }

    public CandleFeatureOptions FeatureOptions { get; }

    public int TrendConfirmationBars { get; }

    public decimal LowVolatilityEnter { get; }

    public decimal LowVolatilityExit { get; }

    public decimal HighVolatilityExit { get; }

    public decimal HighVolatilityEnter { get; }
}
