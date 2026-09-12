using Research.Domain.Backtesting;

namespace Research.Domain.Runs;

public enum BacktestRunStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled
}

public sealed record BacktestRun(
    Guid RunId,
    string StrategyCode,
    int RulesetVersion,
    string DatasetVersion,
    string FeatureVersion,
    string ParametersJson,
    string Symbol,
    string Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset? CompletedAtUtc,
    BacktestRunStatus Status,
    int? RandomSeed)
{
    public string LifecycleStatus => "Research";
    public bool LiveEligible => false;
    public Guid ExperimentId { get; init; }
    public Guid StrategyVersionId { get; init; }
    public Guid DatasetDefinitionId { get; init; }
    public string IdempotencyKey { get; init; } = string.Empty;
    public string CanonicalConfigurationJson { get; init; } = string.Empty;
    public string ConfigurationHash { get; init; } = string.Empty;
    public string ConfigurationHashAlgorithm { get; init; } = string.Empty;
    public string? FailureCode { get; init; }
    public string? FailureDetail { get; init; }
    public string ExecutionModelVersion { get; init; } = string.Empty;
    public string ExecutionCostModelJson { get; init; } = string.Empty;
    public IntrabarAmbiguityPolicy AmbiguityPolicy { get; init; }
}
