using Research.Domain.Backtesting;

namespace Research.Domain.Metrics;

public enum TradeDirection
{
    Long,
    Short
}

public sealed record BacktestTrade
{
    public BacktestTrade(
        Guid tradeId,
        Guid runId,
        string symbol,
        string timeframe,
        TradeDirection direction,
        DateTimeOffset entryTimeUtc,
        DateTimeOffset exitTimeUtc,
        decimal entryPrice,
        decimal exitPrice,
        decimal quantity,
        decimal grossPnl,
        decimal netPnl,
        decimal spreadCost,
        decimal commissionCost,
        decimal slippageCost,
        decimal swapCost,
        decimal resultR,
        decimal mfeR,
        decimal maeR,
        decimal? stopPrice,
        decimal? targetPrice,
        string? session,
        string? regime)
    {
        if (tradeId == Guid.Empty || runId == Guid.Empty)
        {
            throw new ArgumentException("Trade and run identifiers are required.");
        }

        if (string.IsNullOrWhiteSpace(symbol) || string.IsNullOrWhiteSpace(timeframe))
        {
            throw new ArgumentException("Symbol and timeframe are required.");
        }

        if (!Enum.IsDefined(direction))
        {
            throw new ArgumentOutOfRangeException(nameof(direction));
        }

        if (entryTimeUtc.Offset != TimeSpan.Zero || exitTimeUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Trade timestamps must use UTC offset.");
        }

        if (exitTimeUtc <= entryTimeUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(exitTimeUtc));
        }

        if (entryPrice <= 0m || exitPrice <= 0m || quantity <= 0m || stopPrice is <= 0m || targetPrice is <= 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(entryPrice), "Prices and quantity must be positive.");
        }

        if (spreadCost < 0m || commissionCost < 0m || slippageCost < 0m || swapCost < 0m || mfeR < 0m || maeR < 0m)
        {
            throw new ArgumentOutOfRangeException(nameof(spreadCost), "Costs and excursions must be nonnegative.");
        }

        var totalCost = spreadCost + commissionCost + slippageCost + swapCost;
        if (netPnl != grossPnl - totalCost)
        {
            throw new ArgumentException("Net PnL must equal gross PnL less explicit costs.", nameof(netPnl));
        }

        TradeId = tradeId;
        RunId = runId;
        Symbol = symbol;
        Timeframe = timeframe;
        Direction = direction;
        EntryTimeUtc = entryTimeUtc;
        ExitTimeUtc = exitTimeUtc;
        EntryPrice = entryPrice;
        ExitPrice = exitPrice;
        Quantity = quantity;
        GrossPnl = grossPnl;
        NetPnl = netPnl;
        SpreadCost = spreadCost;
        CommissionCost = commissionCost;
        SlippageCost = slippageCost;
        SwapCost = swapCost;
        ResultR = resultR;
        MfeR = mfeR;
        MaeR = maeR;
        StopPrice = stopPrice;
        TargetPrice = targetPrice;
        Session = session;
        Regime = regime;
    }

    public Guid TradeId { get; init; }
    public Guid RunId { get; init; }
    public string Symbol { get; init; }
    public string Timeframe { get; init; }
    public TradeDirection Direction { get; init; }
    public DateTimeOffset EntryTimeUtc { get; init; }
    public DateTimeOffset ExitTimeUtc { get; init; }
    public decimal EntryPrice { get; init; }
    public decimal ExitPrice { get; init; }
    public decimal Quantity { get; init; }
    public decimal GrossPnl { get; init; }
    public decimal NetPnl { get; init; }
    public decimal SpreadCost { get; init; }
    public decimal CommissionCost { get; init; }
    public decimal SlippageCost { get; init; }
    public decimal SwapCost { get; init; }
    public decimal TotalCost => SpreadCost + CommissionCost + SlippageCost + SwapCost;
    public decimal ResultR { get; init; }
    public decimal MfeR { get; init; }
    public decimal MaeR { get; init; }
    public decimal? StopPrice { get; init; }
    public decimal? TargetPrice { get; init; }
    public string? Session { get; init; }
    public string? Regime { get; init; }
    public long SignalSequence { get; init; }
    public DateTimeOffset SignalTimeUtc { get; init; }
    public long EntrySequence { get; init; }
    public long ExitSequence { get; init; }
    public decimal EntryReferencePrice { get; init; }
    public decimal ExitReferencePrice { get; init; }
    public EntryOrderType EntryOrderType { get; init; }
    public decimal? RequestedLimitPrice { get; init; }
    public int EntryExpiryBars { get; init; }
    public TradeExitReason ExitReason { get; init; }
    public IntrabarAmbiguityPolicy AmbiguityPolicy { get; init; }
    public AmbiguityResolution AmbiguityResolution { get; init; }
    public int HoldingBars { get; init; }

    public TradeOutcome ToOutcome() => new(TradeId, ResultR, MfeR, MaeR, EntryTimeUtc, ExitTimeUtc);
}
