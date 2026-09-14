namespace TradingBot.Strategy;

public readonly record struct PlanId
{
    public PlanId(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length != 64 || value.Any(character =>
                character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        {
            throw new ArgumentException(
                "Plan ID must be exactly 64 lowercase hexadecimal characters.",
                nameof(value));
        }

        Value = value;
    }

    public string Value { get; }

    public override string ToString() => Value;
}

public enum TradeEntryModel
{
    DecisionClose = 0,
}

public enum TradeStopModel
{
    ZoneDistalWithAbsoluteBuffer = 0,
}

public enum TradeTargetModel
{
    FixedR = 0,
}

public enum TradePlanEvaluationState
{
    Ineligible = 0,
    Planned = 1,
    Rejected = 2,
}

public enum TradePlanRejectionReason
{
    P14InvalidRiskGeometry = 0,
    P14RrTooLow = 1,
    P14QuantityZero = 2,
}
