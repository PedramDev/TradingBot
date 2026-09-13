namespace TradingBot.Analysis;

public enum TimeframeDirectionalState
{
    Missing = 0,
    Neutral = 1,
    Bullish = 2,
    Bearish = 3,
}

public enum TimeframeContextSliceStatus
{
    InsufficientData = 0,
    Available = 1,
}

public enum MultiTimeframeRelationship
{
    AlignedBullish = 0,
    AlignedBearish = 1,
    Mixed = 2,
    Neutral = 3,
    InsufficientData = 4,
}
