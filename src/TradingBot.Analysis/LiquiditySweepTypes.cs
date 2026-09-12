namespace TradingBot.Analysis;

public enum LiquidityLevelKind
{
    SwingHigh = 0,
    SwingLow = 1,
    EqualHighPool = 2,
    EqualLowPool = 3,
    PreviousDayHigh = 4,
    PreviousDayLow = 5,
}

public enum LiquiditySide
{
    High = 0,
    Low = 1,
}

public enum LiquidityLevelState
{
    Active = 0,
    Swept = 1,
    Broken = 2,
}

public enum LiquidityEventKind
{
    Created = 0,
    Extended = 1,
    Swept = 2,
    Broken = 3,
}
