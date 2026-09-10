using Research.Domain.Pivots;
using Research.Domain.Runs;

namespace Research.Infrastructure.Persistence.Entities;

public sealed class ResearchCandleEntity
{
    public Guid Id { get; set; }
    public required string DatasetVersion { get; set; }
    public required string Symbol { get; set; }
    public required string Timeframe { get; set; }
    public long Sequence { get; set; }
    public DateTimeOffset OpenTimeUtc { get; set; }
    public DateTimeOffset CloseTimeUtc { get; set; }
    public decimal Open { get; set; }
    public decimal High { get; set; }
    public decimal Low { get; set; }
    public decimal Close { get; set; }
    public decimal? Volume { get; set; }
}

public sealed class BacktestRunEntity
{
    public Guid RunId { get; set; }
    public required string StrategyCode { get; set; }
    public int RulesetVersion { get; set; }
    public required string DatasetVersion { get; set; }
    public required string FeatureVersion { get; set; }
    public required string ParametersJson { get; set; }
    public required string Symbol { get; set; }
    public required string Timeframe { get; set; }
    public DateTimeOffset FromUtc { get; set; }
    public DateTimeOffset ToUtc { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public BacktestRunStatus Status { get; set; }
    public int? RandomSeed { get; set; }
    public required string LifecycleStatus { get; set; }
    public bool LiveEligible { get; set; }
}

public sealed class PivotEventEntity
{
    public Guid PivotId { get; set; }
    public Guid RunId { get; set; }
    public required string StrategyCode { get; set; }
    public int RulesetVersion { get; set; }
    public required string Symbol { get; set; }
    public required string Timeframe { get; set; }
    public PivotKind Kind { get; set; }
    public PivotLevel Level { get; set; }
    public long OccurrenceIndex { get; set; }
    public long ConfirmationIndex { get; set; }
    public DateTimeOffset OccurrenceTimeUtc { get; set; }
    public DateTimeOffset ConfirmationTimeUtc { get; set; }
    public decimal Price { get; set; }
    public Guid? BasePivotId { get; set; }
    public Guid? PreviousOppositePivotId { get; set; }
    public DateTimeOffset? RetracementConfirmationTimeUtc { get; set; }
    public DateTimeOffset? MacdSignChangeTimeUtc { get; set; }
}

public sealed class TradeOutcomeEntity
{
    public Guid TradeId { get; set; }
    public Guid RunId { get; set; }
    public decimal ResultR { get; set; }
    public decimal MfeR { get; set; }
    public decimal MaeR { get; set; }
    public DateTimeOffset EntryTimeUtc { get; set; }
    public DateTimeOffset ExitTimeUtc { get; set; }
}

public sealed class BacktestMetricEntity
{
    public Guid RunId { get; set; }
    public int TradeCount { get; set; }
    public decimal WinRate { get; set; }
    public decimal AverageWinR { get; set; }
    public decimal AverageLossR { get; set; }
    public decimal ExpectancyR { get; set; }
    public decimal? ProfitFactor { get; set; }
    public decimal MaximumDrawdownR { get; set; }
    public int LongestLosingStreak { get; set; }
    public decimal Exposure { get; set; }
    public decimal? RecoveryFactor { get; set; }
    public decimal AverageMfeR { get; set; }
    public decimal AverageMaeR { get; set; }
    public long AverageTimeInTradeTicks { get; set; }
}
