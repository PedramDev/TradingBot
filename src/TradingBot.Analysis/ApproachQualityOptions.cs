namespace TradingBot.Analysis;

public sealed record ApproachQualityOptions
{
    public ApproachQualityOptions(
        SupplyDemandOptions? supplyDemandOptions = null,
        int lookbackBars = 3)
    {
        if (lookbackBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(lookbackBars));
        }

        SupplyDemandOptions = supplyDemandOptions ?? new SupplyDemandOptions();
        LookbackBars = lookbackBars;
    }

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public int LookbackBars { get; }
}
