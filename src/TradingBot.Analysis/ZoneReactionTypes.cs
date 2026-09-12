namespace TradingBot.Analysis;

public enum ZoneReactionState
{
    Pending = 0,
    Rejected = 1,
    Accepted = 2,
    Inconclusive = 3,
    Invalidated = 4,
}

public enum ZoneReactionEventKind
{
    Created = 0,
    Rejected = 1,
    Accepted = 2,
    Inconclusive = 3,
    Invalidated = 4,
}
