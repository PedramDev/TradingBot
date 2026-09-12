namespace TradingBot.Analysis;

public enum GapDirection
{
    Bullish = 0,
    Bearish = 1,
}

public enum GapLifecycleState
{
    Untouched = 0,
    PartiallyFilled = 1,
    HalfFilled = 2,
    FullyFilled = 3,
    Invalidated = 4,
}

public enum GapEventKind
{
    Created = 0,
    FillIncreased = 1,
    Invalidated = 2,
}
