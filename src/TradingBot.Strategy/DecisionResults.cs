using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

public sealed record DecisionGateResult(
    DecisionGateKind Kind,
    bool Passed,
    StrategyReasonCode? FailureReason);

public sealed record ScoringMetricEvidence(
    ScoreFamily Family,
    string Metric,
    ScoringEvidenceStatus Status,
    decimal? Value,
    string UpstreamStatus);

public sealed class DecisionAuditEvidence
{
    internal DecisionAuditEvidence(
        SetupLifecycleEvent trigger,
        ZoneReactionTouchObservation reaction,
        ApproachQualityObservation approach,
        MultiTimeframeContextResult context,
        ScoringMetricEvidence zoneMetric,
        ScoringMetricEvidence reactionMetric,
        ScoringMetricEvidence approachMetric,
        ZoneReactionOptions reactionOptions,
        ApproachQualityOptions approachOptions,
        SupplyDemandOptions supplyDemandOptions,
        DecisionScoringOptions options)
    {
        Trigger = trigger;
        Reaction = reaction;
        Approach = approach;
        Context = context;
        ZoneMetric = zoneMetric;
        ReactionMetric = reactionMetric;
        ApproachMetric = approachMetric;
        ReactionOptions = reactionOptions;
        ApproachOptions = approachOptions;
        SupplyDemandOptions = supplyDemandOptions;
        Options = options;
    }

    public SetupLifecycleEvent Trigger { get; }

    public ZoneReactionTouchObservation Reaction { get; }

    public ApproachQualityObservation Approach { get; }

    public MultiTimeframeContextResult Context { get; }

    public ScoringMetricEvidence ZoneMetric { get; }

    public ScoringMetricEvidence ReactionMetric { get; }

    public ScoringMetricEvidence ApproachMetric { get; }

    public ZoneReactionOptions ReactionOptions { get; }

    public ApproachQualityOptions ApproachOptions { get; }

    public SupplyDemandOptions SupplyDemandOptions { get; }

    public DecisionScoringOptions Options { get; }

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public string ZoneReactionDefinitionVersion => ZoneReactionResult.CurrentDefinitionVersion;

    public string ApproachQualityDefinitionVersion => ApproachQualityResult.CurrentDefinitionVersion;

    public string MultiTimeframeContextDefinitionVersion => MultiTimeframeContextResult.CurrentDefinitionVersion;

    public string SetupDetectionDefinitionVersion => SetupDetectionResult.CurrentDefinitionVersion;

    public string DecisionDefinitionVersion => StrategyDecisionResult.CurrentDefinitionVersion;
}

public sealed class StrategyDecision
{
    internal StrategyDecision(
        DecisionId decisionId,
        SetupId setupId,
        SetupDirection setupDirection,
        Instrument instrument,
        DataProviderId provider,
        string? sourceVersion,
        Timeframe entryTimeframe,
        DateTimeOffset decisionTimestamp,
        StrategyDecisionType decision,
        IReadOnlyList<DecisionGateResult> hardGateResults,
        decimal? zoneScore,
        decimal? reactionScore,
        decimal? approachScore,
        decimal? totalScore,
        decimal minimumAcceptanceScore,
        IReadOnlyList<StrategyReasonCode> reasonCodes,
        int? rank,
        DecisionAuditEvidence evidence,
        DecisionScoringOptions options)
    {
        DecisionId = decisionId;
        SetupId = setupId;
        SetupDirection = setupDirection;
        Instrument = instrument;
        Provider = provider;
        SourceVersion = sourceVersion;
        EntryTimeframe = entryTimeframe;
        DecisionTimestamp = decisionTimestamp;
        Decision = decision;
        HardGateResults = hardGateResults;
        ZoneScore = zoneScore;
        ReactionScore = reactionScore;
        ApproachScore = approachScore;
        TotalScore = totalScore;
        MinimumAcceptanceScore = minimumAcceptanceScore;
        ReasonCodes = reasonCodes;
        Rank = rank;
        Evidence = evidence;
        Options = options;
    }

    public DecisionId DecisionId { get; }

    public SetupId SetupId { get; }

    public SetupDirection SetupDirection { get; }

    public Instrument Instrument { get; }

    public DataProviderId Provider { get; }

    public string? SourceVersion { get; }

    public Timeframe EntryTimeframe { get; }

    public DateTimeOffset DecisionTimestamp { get; }

    public StrategyDecisionType Decision { get; }

    public IReadOnlyList<DecisionGateResult> HardGateResults { get; }

    public decimal? ZoneScore { get; }

    public decimal? ReactionScore { get; }

    public decimal? ApproachScore { get; }

    public decimal? TotalScore { get; }

    public decimal MinimumAcceptanceScore { get; }

    public IReadOnlyList<StrategyReasonCode> ReasonCodes { get; }

    public int? Rank { get; }

    public DecisionAuditEvidence Evidence { get; }

    public DecisionScoringOptions Options { get; }

    public string DefinitionVersion => StrategyDecisionResult.CurrentDefinitionVersion;

    public string ConfigurationFingerprint => Options.ConfigurationFingerprint;

    internal StrategyDecision WithRank(int rank) => new(
        DecisionId,
        SetupId,
        SetupDirection,
        Instrument,
        Provider,
        SourceVersion,
        EntryTimeframe,
        DecisionTimestamp,
        Decision,
        HardGateResults,
        ZoneScore,
        ReactionScore,
        ApproachScore,
        TotalScore,
        MinimumAcceptanceScore,
        ReasonCodes,
        rank,
        Evidence,
        Options);
}

public sealed class StrategyDecisionResult
{
    internal StrategyDecisionResult(
        DecisionScoringOptions options,
        DateTimeOffset decisionTimestamp,
        IReadOnlyList<StrategyDecision> decisions)
    {
        Options = options;
        DecisionTimestamp = decisionTimestamp;
        Decisions = decisions;
    }

    public const string CurrentDefinitionVersion = "P13.DECISION_SCORING.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public DecisionScoringOptions Options { get; }

    public DateTimeOffset DecisionTimestamp { get; }

    public IReadOnlyList<StrategyDecision> Decisions { get; }
}
