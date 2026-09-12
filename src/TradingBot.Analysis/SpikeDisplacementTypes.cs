namespace TradingBot.Analysis;

public enum SpikeDirection
{
    Bullish = 0,
    Bearish = 1,
}

public enum DisplacementLifecycleState
{
    Pending = 0,
    Confirmed = 1,
    Failed = 2,
}

public enum DisplacementEventKind
{
    Created = 0,
    Confirmed = 1,
    Failed = 2,
}
