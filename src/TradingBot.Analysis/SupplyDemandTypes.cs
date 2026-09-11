namespace TradingBot.Analysis;

public enum SupplyDemandZoneType
{
    Demand = 0,
    Supply = 1,
}

public enum SupplyDemandPattern
{
    Rbr = 0,
    Dbr = 1,
    Dbd = 2,
    Rbd = 3,
}

public enum ZoneLifecycleState
{
    Active = 0,
    Invalidated = 1,
}

public enum ZoneInvalidationReason
{
    CloseBeyondDistal = 0,
}

internal enum LegDirection
{
    Rally = 0,
    Drop = 1,
}
