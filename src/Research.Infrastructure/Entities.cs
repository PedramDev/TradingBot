using Research.Domain.Foundation;
using Research.Domain.Backtesting;
using Research.Domain.Metrics;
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
    public Guid? ExperimentId { get; set; }
    public Guid? StrategyVersionId { get; set; }
    public Guid? DatasetDefinitionId { get; set; }
    public string? IdempotencyKey { get; set; }
    public string? CanonicalConfigurationJson { get; set; }
    public string? ConfigurationHash { get; set; }
    public string? ConfigurationHashAlgorithm { get; set; }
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
    public string? FailureCode { get; set; }
    public string? FailureDetail { get; set; }
    public string? ExecutionModelVersion { get; set; }
    public string? ExecutionCostModelJson { get; set; }
    public IntrabarAmbiguityPolicy? AmbiguityPolicy { get; set; }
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

public sealed class ResearchSourceEntity
{
    public Guid SourceId { get; set; }
    public required string Name { get; set; }
    public required string SourceType { get; set; }
    public required string Reference { get; set; }
    public required string Revision { get; set; }
    public required string HashAlgorithm { get; set; }
    public required string ContentHash { get; set; }
    public DateTimeOffset RetrievedAtUtc { get; set; }
}

public sealed class ResearchClaimEntity
{
    public Guid ClaimId { get; set; }
    public Guid SourceId { get; set; }
    public required string Statement { get; set; }
    public ResearchClaimStatus Status { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StrategyDefinitionEntity
{
    public Guid StrategyDefinitionId { get; set; }
    public required string StrategyCode { get; set; }
    public required string Description { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class StrategyVersionEntity
{
    public Guid StrategyVersionId { get; set; }
    public Guid StrategyDefinitionId { get; set; }
    public int Version { get; set; }
    public required string CanonicalDefinitionJson { get; set; }
    public required string DefinitionHash { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class DatasetDefinitionEntity
{
    public Guid DatasetDefinitionId { get; set; }
    public Guid SourceId { get; set; }
    public required string Name { get; set; }
    public required string Version { get; set; }
    public required string Symbol { get; set; }
    public required string Timeframe { get; set; }
    public DateTimeOffset FromUtc { get; set; }
    public DateTimeOffset ToUtc { get; set; }
    public long CandleCount { get; set; }
    public required string CanonicalManifestJson { get; set; }
    public required string HashAlgorithm { get; set; }
    public required string ContentHash { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class ExperimentEntity
{
    public Guid ExperimentId { get; set; }
    public Guid ClaimId { get; set; }
    public Guid StrategyVersionId { get; set; }
    public Guid DatasetDefinitionId { get; set; }
    public required string Name { get; set; }
    public required string Objective { get; set; }
    public required string CanonicalParametersJson { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class BacktestTradeEntity
{
    public Guid TradeId { get; set; }
    public Guid RunId { get; set; }
    public required string Symbol { get; set; }
    public required string Timeframe { get; set; }
    public TradeDirection Direction { get; set; }
    public DateTimeOffset EntryTimeUtc { get; set; }
    public DateTimeOffset ExitTimeUtc { get; set; }
    public decimal EntryPrice { get; set; }
    public decimal ExitPrice { get; set; }
    public decimal Quantity { get; set; }
    public decimal GrossPnl { get; set; }
    public decimal NetPnl { get; set; }
    public decimal SpreadCost { get; set; }
    public decimal CommissionCost { get; set; }
    public decimal SlippageCost { get; set; }
    public decimal SwapCost { get; set; }
    public decimal ResultR { get; set; }
    public decimal MfeR { get; set; }
    public decimal MaeR { get; set; }
    public decimal? StopPrice { get; set; }
    public decimal? TargetPrice { get; set; }
    public string? Session { get; set; }
    public string? Regime { get; set; }
    public long? SignalSequence { get; set; }
    public DateTimeOffset? SignalTimeUtc { get; set; }
    public long? EntrySequence { get; set; }
    public long? ExitSequence { get; set; }
    public decimal? EntryReferencePrice { get; set; }
    public decimal? ExitReferencePrice { get; set; }
    public EntryOrderType? EntryOrderType { get; set; }
    public decimal? RequestedLimitPrice { get; set; }
    public int? EntryExpiryBars { get; set; }
    public TradeExitReason? ExitReason { get; set; }
    public IntrabarAmbiguityPolicy? AmbiguityPolicy { get; set; }
    public AmbiguityResolution? AmbiguityResolution { get; set; }
    public int? HoldingBars { get; set; }
}

public sealed class MetricValueEntity
{
    public Guid BacktestMetricId { get; set; }
    public Guid RunId { get; set; }
    public required string MetricVersion { get; set; }
    public required string Name { get; set; }
    public decimal? Value { get; set; }
    public required string Unit { get; set; }
    public MetricScope Scope { get; set; }
    public string? Symbol { get; set; }
    public string? Timeframe { get; set; }
    public string? Session { get; set; }
    public string? Regime { get; set; }
    public int? CalendarYear { get; set; }
    public DateTimeOffset CalculatedAtUtc { get; set; }
}

public sealed class ValidationResultEntity
{
    public Guid ValidationResultId { get; set; }
    public Guid ExperimentId { get; set; }
    public Guid RunId { get; set; }
    public required string Method { get; set; }
    public ValidationDecision Decision { get; set; }
    public DateTimeOffset TrainingFromUtc { get; set; }
    public DateTimeOffset TrainingToUtc { get; set; }
    public DateTimeOffset ValidationFromUtc { get; set; }
    public DateTimeOffset ValidationToUtc { get; set; }
    public required string MetricsJson { get; set; }
    public required string ConfigurationHash { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
