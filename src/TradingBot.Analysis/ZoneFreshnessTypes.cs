namespace TradingBot.Analysis;

public enum ZoneFreshnessState
{
    Active = 0,
    FirstTouch = 1,
    Retested = 2,
    Invalidated = 3,
}

public enum ZoneFreshnessEventKind
{
    Activated = 0,
    FirstTouch = 1,
    Retested = 2,
    GapThrough = 3,
    Invalidated = 4,
}

public enum ZoneContactMode
{
    WickOnly = 0,
    Body = 1,
}

public enum ZoneMetricStatus
{
    Available = 0,
    NotObserved = 1,
    ZeroDenominator = 2,
}
