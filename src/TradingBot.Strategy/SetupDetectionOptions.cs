using TradingBot.Domain;

namespace TradingBot.Strategy;

public sealed record SetupDetectionOptions
{
    public SetupDetectionOptions(Timeframe timeframe, int maxWatchingBars)
    {
        if (timeframe.Minutes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(timeframe));
        }

        if (maxWatchingBars <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxWatchingBars),
                "Maximum watching bars must be positive.");
        }

        Timeframe = timeframe;
        MaxWatchingBars = maxWatchingBars;
        ConfigurationFingerprint = CanonicalSetupIdentity.ConfigurationFingerprint(this);
    }

    public Timeframe Timeframe { get; }

    public int MaxWatchingBars { get; }

    public string ConfigurationFingerprint { get; }
}
