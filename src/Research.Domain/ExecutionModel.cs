using Research.Domain.Metrics;

namespace Research.Domain.Backtesting;

public enum EntryOrderType
{
    MarketNextOpen,
    Limit
}

public enum IntrabarAmbiguityPolicy
{
    StopFirst,
    TargetFirst
}

public enum AmbiguityResolution
{
    None,
    Stop,
    Target
}

public enum TradeExitReason
{
    Stop,
    Target,
    EndOfData
}

public sealed record TradeIntent
{
    public TradeIntent(
        Guid tradeId,
        Guid runId,
        long signalSequence,
        DateTimeOffset signalTimeUtc,
        TradeDirection direction,
        EntryOrderType entryOrderType,
        decimal? limitPrice,
        int entryExpiryBars,
        decimal stopPrice,
        decimal targetPrice,
        decimal quantity,
        string? session,
        string? regime)
    {
        if (tradeId == Guid.Empty || runId == Guid.Empty)
        {
            throw new ArgumentException("Trade and run identifiers are required.");
        }

        if (signalSequence < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(signalSequence));
        }

        if (signalTimeUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Signal timestamp must be UTC.", nameof(signalTimeUtc));
        }

        if (!Enum.IsDefined(direction))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        if (!Enum.IsDefined(entryOrderType))
        {
            throw new ArgumentOutOfRangeException(nameof(entryOrderType));
        }

        if (entryOrderType == EntryOrderType.Limit && limitPrice is null)
        {
            throw new ArgumentException("Limit entry requires an explicit limit price.", nameof(limitPrice));
        }

        if (quantity <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity));
        }

        if (stopPrice <= 0m || targetPrice <= 0m || limitPrice is <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(stopPrice), "Configured prices must be positive.");
        }

        if (entryOrderType == EntryOrderType.Limit && entryExpiryBars <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(entryExpiryBars));
        }

        TradeId = tradeId;
        RunId = runId;
        SignalSequence = signalSequence;
        SignalTimeUtc = signalTimeUtc;
        Direction = direction;
        EntryOrderType = entryOrderType;
        LimitPrice = limitPrice;
        EntryExpiryBars = entryExpiryBars;
        StopPrice = stopPrice;
        TargetPrice = targetPrice;
        Quantity = quantity;
        Session = session;
        Regime = regime;
    }

    public Guid TradeId { get; }
    public Guid RunId { get; }
    public long SignalSequence { get; }
    public DateTimeOffset SignalTimeUtc { get; }
    public TradeDirection Direction { get; }
    public EntryOrderType EntryOrderType { get; }
    public decimal? LimitPrice { get; }
    public int EntryExpiryBars { get; }
    public decimal StopPrice { get; }
    public decimal TargetPrice { get; }
    public decimal Quantity { get; }
    public string? Session { get; }
    public string? Regime { get; }
}

public sealed record ExecutionCostModel
{
    public ExecutionCostModel(
        decimal spreadPerUnit,
        decimal slippagePerUnitPerSide,
        decimal commissionPerUnitPerSide,
        decimal swapPerUnitPerBar)
    {
        if (spreadPerUnit < 0m || slippagePerUnitPerSide < 0m ||
            commissionPerUnitPerSide < 0m || swapPerUnitPerBar < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(spreadPerUnit), "Execution costs cannot be negative.");
        }

        SpreadPerUnit = spreadPerUnit;
        SlippagePerUnitPerSide = slippagePerUnitPerSide;
        CommissionPerUnitPerSide = commissionPerUnitPerSide;
        SwapPerUnitPerBar = swapPerUnitPerBar;
    }

    public decimal SpreadPerUnit { get; }
    public decimal SlippagePerUnitPerSide { get; }
    public decimal CommissionPerUnitPerSide { get; }
    public decimal SwapPerUnitPerBar { get; }

    public static ExecutionCostModel Zero { get; } = new(0m, 0m, 0m, 0m);
}
