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
    TimeSpan AverageTimeInTrade);
