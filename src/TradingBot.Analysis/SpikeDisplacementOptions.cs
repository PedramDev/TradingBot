namespace TradingBot.Analysis;

public sealed record SpikeDisplacementOptions
{
    public SpikeDisplacementOptions(
        CandleFeatureOptions? featureOptions = null,
        SwingStructureOptions? swingOptions = null,
        decimal minimumRangeAtr = 1.5m,
        decimal minimumBodyAtr = 1m,
        decimal minimumBodyRange = 0.60m,
        decimal minimumDirectionalCloseLocation = 0.75m,
        int speedLookbackBars = 3,
        decimal minimumSpeedAtr = 1m,
        int breakoutLookbackBars = 3,
        int followThroughHorizonBars = 2,
        decimal minimumFollowThroughAtr = 0.5m)
    {
        if (minimumRangeAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumRangeAtr));
        }

        if (minimumBodyAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumBodyAtr));
        }

        if (minimumBodyRange is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumBodyRange));
        }

        if (minimumDirectionalCloseLocation is < 0m or > 1m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumDirectionalCloseLocation));
        }

        if (speedLookbackBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(speedLookbackBars));
        }

        if (minimumSpeedAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumSpeedAtr));
        }

        if (breakoutLookbackBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(breakoutLookbackBars));
        }

        if (followThroughHorizonBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(followThroughHorizonBars));
        }

        if (minimumFollowThroughAtr < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(minimumFollowThroughAtr));
        }

        FeatureOptions = featureOptions ?? new CandleFeatureOptions();
        SwingOptions = swingOptions ?? new SwingStructureOptions();
        MinimumRangeAtr = minimumRangeAtr;
        MinimumBodyAtr = minimumBodyAtr;
        MinimumBodyRange = minimumBodyRange;
        MinimumDirectionalCloseLocation = minimumDirectionalCloseLocation;
        SpeedLookbackBars = speedLookbackBars;
        MinimumSpeedAtr = minimumSpeedAtr;
        BreakoutLookbackBars = breakoutLookbackBars;
        FollowThroughHorizonBars = followThroughHorizonBars;
        MinimumFollowThroughAtr = minimumFollowThroughAtr;
    }

    public CandleFeatureOptions FeatureOptions { get; }

    public SwingStructureOptions SwingOptions { get; }

    public decimal MinimumRangeAtr { get; }

    public decimal MinimumBodyAtr { get; }

    public decimal MinimumBodyRange { get; }

    public decimal MinimumDirectionalCloseLocation { get; }

    public int SpeedLookbackBars { get; }

    public decimal MinimumSpeedAtr { get; }

    public int BreakoutLookbackBars { get; }

    public int FollowThroughHorizonBars { get; }

    public decimal MinimumFollowThroughAtr { get; }
}
