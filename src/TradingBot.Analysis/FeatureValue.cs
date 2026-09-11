namespace TradingBot.Analysis;

public enum FeatureValueStatus
{
    Available = 0,
    InsufficientHistory = 1,
    ZeroDenominator = 2,
}

public sealed record FeatureValue
{
    private FeatureValue(FeatureValueStatus status, decimal? value)
    {
        if (status == FeatureValueStatus.Available && value is null)
        {
            throw new ArgumentException("An available feature value requires a number.", nameof(value));
        }

        if (status != FeatureValueStatus.Available && value is not null)
        {
            throw new ArgumentException("An unavailable feature value cannot contain a number.", nameof(value));
        }

        Status = status;
        Value = value;
    }

    public FeatureValueStatus Status { get; }

    public decimal? Value { get; }

    public static FeatureValue FromValue(decimal value) =>
        new(FeatureValueStatus.Available, value);

    public static FeatureValue InsufficientHistory { get; } =
        new(FeatureValueStatus.InsufficientHistory, null);

    public static FeatureValue ZeroDenominator { get; } =
        new(FeatureValueStatus.ZeroDenominator, null);
}
