namespace TradingBot.Domain;

public readonly record struct DataProviderId
{
    public DataProviderId(string value)
    {
        Value = Identifier.RequireValid(value, nameof(value));
    }

    public string Value { get; }

    public override string ToString() => Value;
}
