namespace TradingBot.Analysis;

public sealed record GapImbalanceOptions
{
    public GapImbalanceOptions(
        CandleFeatureOptions? featureOptions = null,
        decimal minimumSizeAtr = 0m)
    {
        if (minimumSizeAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumSizeAtr));
        }

        FeatureOptions = featureOptions ?? new CandleFeatureOptions();
        MinimumSizeAtr = minimumSizeAtr;
    }

    public CandleFeatureOptions FeatureOptions { get; }

    public decimal MinimumSizeAtr { get; }
}
