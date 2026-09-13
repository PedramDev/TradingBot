namespace TradingBot.Strategy;

public readonly record struct SetupId
{
    public SetupId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length != 64 || value.Any(character =>
                character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException(
                "Setup ID must be exactly 64 lowercase hexadecimal characters.",
                nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}

public enum SetupFamily
{
    DemandFtb = 0,
    SupplyFtb = 1,
}

public enum SetupDirection
{
    Buy = 0,
    Sell = 1,
}

public enum SetupState
{
    Created = 0,
    Watching = 1,
    Triggered = 2,
    Rejected = 3,
    Expired = 4,
}

public enum SetupEventKind
{
    Created = 0,
    Watching = 1,
    Triggered = 2,
    Rejected = 3,
    Expired = 4,
}
