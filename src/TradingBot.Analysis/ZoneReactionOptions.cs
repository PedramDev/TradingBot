namespace TradingBot.Analysis;

public sealed record ZoneReactionOptions
{
    public ZoneReactionOptions(
        SupplyDemandOptions? supplyDemandOptions = null,
        decimal minimumRejectionWickRange = 0.50m,
        decimal minimumRejectionCloseLocation = 0.75m,
        decimal minimumRejectionPenetrationFraction = 0m,
        int acceptanceConsecutiveCloses = 2)
    {
        EnsureFraction(minimumRejectionWickRange, nameof(minimumRejectionWickRange));
        EnsureFraction(minimumRejectionCloseLocation, nameof(minimumRejectionCloseLocation));
        EnsureFraction(minimumRejectionPenetrationFraction, nameof(minimumRejectionPenetrationFraction));
        if (acceptanceConsecutiveCloses <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(acceptanceConsecutiveCloses));
        }

        SupplyDemandOptions = supplyDemandOptions ?? new SupplyDemandOptions();
        MinimumRejectionWickRange = minimumRejectionWickRange;
        MinimumRejectionCloseLocation = minimumRejectionCloseLocation;
        MinimumRejectionPenetrationFraction = minimumRejectionPenetrationFraction;
        AcceptanceConsecutiveCloses = acceptanceConsecutiveCloses;
    }

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public decimal MinimumRejectionWickRange { get; }

    public decimal MinimumRejectionCloseLocation { get; }

    public decimal MinimumRejectionPenetrationFraction { get; }

    public int AcceptanceConsecutiveCloses { get; }

    private static void EnsureFraction(decimal value, string parameterName)
    {
        if (value is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }
}
