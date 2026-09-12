namespace Research.Domain.Metrics;

public sealed record TradeOutcome(
    Guid TradeId,
    decimal ResultR,
    decimal MfeR,
    decimal MaeR,
    DateTimeOffset EntryTimeUtc,
    DateTimeOffset ExitTimeUtc);

public sealed record PerformanceMetrics(
    int TradeCount,
    decimal WinRate,
    decimal AverageWinR,
    decimal AverageLossR,
    decimal ExpectancyR,
    decimal? ProfitFactor,
    decimal MaximumDrawdownR,
    int LongestLosingStreak,
    decimal Exposure,
    decimal? RecoveryFactor,
    decimal AverageMfeR,
    decimal AverageMaeR,
    TimeSpan AverageTimeInTrade)
{
    public decimal GrossPnl { get; init; }
    public decimal NetPnl { get; init; }
    public decimal? PayoffRatio { get; init; }
    public decimal MaximumDrawdownPnl { get; init; }
    public decimal AverageR { get; init; }
    public decimal MedianR { get; init; }
    public decimal SpreadCost { get; init; }
    public decimal CommissionCost { get; init; }
    public decimal SlippageCost { get; init; }
    public decimal SwapCost { get; init; }
}
