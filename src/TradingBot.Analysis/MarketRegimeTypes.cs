namespace TradingBot.Analysis;

public enum TrendRegime
{
    InsufficientHistory = 0,
    Transition = 1,
    BullTrend = 2,
    BearTrend = 3,
    Range = 4,
}

public enum VolatilityRegime
{
    InsufficientHistory = 0,
    Low = 1,
    Normal = 2,
    High = 3,
}
