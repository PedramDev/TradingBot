namespace TradingBot.Analysis;

public sealed record LiquiditySweepOptions
{
    public LiquiditySweepOptions(
        SwingStructureOptions? swingOptions = null,
        decimal penetrationTolerance = 0m,
        bool includePreviousDayLevels = true)
    {
        if (penetrationTolerance < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(penetrationTolerance));
        }

        SwingOptions = swingOptions ?? new SwingStructureOptions();
        PenetrationTolerance = penetrationTolerance;
        IncludePreviousDayLevels = includePreviousDayLevels;
    }

    public SwingStructureOptions SwingOptions { get; }

    public decimal PenetrationTolerance { get; }

    public bool IncludePreviousDayLevels { get; }
}
