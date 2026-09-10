namespace Research.Domain.Runs;

public enum BacktestRunStatus
{
    Pending,
    Running,
    Completed,
    Failed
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
    public const string LifecycleStatus = "Research";
    public const bool LiveEligible = false;
}
