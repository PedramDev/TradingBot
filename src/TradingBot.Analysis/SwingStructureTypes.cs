namespace TradingBot.Analysis;

public enum SwingSide
{
    High = 0,
    Low = 1,
}

public enum SwingDegree
{
    Micro = 0,
    Minor = 1,
    Major = 2,
}

public enum SwingLabel
{
    Unclassified = 0,
    HigherHigh = 1,
    LowerHigh = 2,
    EqualHigh = 3,
    HigherLow = 4,
    LowerLow = 5,
    EqualLow = 6,
}

public enum StructureTrend
{
    Indeterminate = 0,
    Bull = 1,
    Bear = 2,
}

public enum StructureDirection
{
    Bullish = 0,
    Bearish = 1,
}

public enum StructureEventKind
{
    Bos = 0,
    Choch = 1,
    UnclassifiedBreak = 2,
    WickFalseBreakCandidate = 3,
}
