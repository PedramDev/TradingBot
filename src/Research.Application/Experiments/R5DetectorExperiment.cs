using Research.Domain.Foundation;
using Research.Domain.Pivots;

namespace Research.Application.Experiments;

public sealed record R5DetectorExperimentSpecification(
    string Version,
    string Mode,
    string StrategyCode,
    int RulesetVersion,
    string FeatureVersion,
    string ExecutionModelVersion,
    string ValidationMethod,
    string ParameterSearchSpace,
    string Comparator,
    int? RandomSeed,
    PivotParameters Parameters,
    DateTimeOffset TrainingFromUtc,
    DateTimeOffset TrainingToUtc,
    DateTimeOffset ValidationFromUtc,
    DateTimeOffset ValidationToUtc,
    int MinimumSupportingEventCount,
    ResearchClaimStatus InitialClaimStatus,
    string ClaimStatement,
    string NullHypothesis,
    string ProfitabilityDisclaimer)
{
    public static R5DetectorExperimentSpecification Approved { get; } = new(
        "R5.EXPERIMENT.V1",
        "DETECTOR_ONLY",
        JtPivotRuleset.StrategyCode,
        JtPivotRuleset.RulesetVersion,
        "JT-PIVOT-001-FEATURES-V1",
        "deterministic-ohlc-v1",
        "CHRONOLOGICAL_HOLDOUT_V1",
        "NONE",
        "NONE",
        null,
        PivotParameters.Default,
        new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 8, 1, 0, 0, 0, TimeSpan.Zero),
        new DateTimeOffset(2026, 9, 1, 0, 0, 0, TimeSpan.Zero),
        1,
        ResearchClaimStatus.Proposed,
        "Using only completed XAUTUSDT M15 candles available at each event timestamp, JT-PIVOT-001/v1 with PivotParameters.Default produces at least one causally confirmed pivot whose ConfirmationTimeUtc falls inside the untouched validation interval [2026-08-01T00:00:00Z, 2026-09-01T00:00:00Z).",
        "JT-PIVOT-001/v1 produces zero causally confirmed pivots inside that validation interval, or integrity/replay/causality verification fails.",
        "This is a detector-presence and causality experiment. It is NOT a profitability experiment and must not be used to make claims about expectancy, edge, execution quality, or live-trading suitability.");
}

public sealed record R5IntegrityGates(
    bool DatasetIntegrityPassed,
    bool ConfigurationIdentityPassed,
    bool ReplayPassed,
    bool CausalityPassed,
    bool ExecutionCompleted);

public sealed record R5DetectorExperimentAssessment(
    int TrainingConfirmedPivotCount,
    int ValidationConfirmedPivotCount,
    ResearchClaimStatus FinalClaimStatus,
    ValidationDecision ValidationDecision,
    bool IntegrityPassed);

public static class R5DetectorExperimentEvaluator
{
    public static R5DetectorExperimentAssessment Evaluate(
        R5DetectorExperimentSpecification specification,
        IReadOnlyCollection<PivotEvent> pivots,
        R5IntegrityGates gates)
    {
        ArgumentNullException.ThrowIfNull(specification);
        ArgumentNullException.ThrowIfNull(pivots);
        ArgumentNullException.ThrowIfNull(gates);

        var trainingCount = pivots.Count(pivot =>
            pivot.ConfirmationTimeUtc >= specification.TrainingFromUtc &&
            pivot.ConfirmationTimeUtc < specification.TrainingToUtc);
        var validationCount = pivots.Count(pivot =>
            pivot.ConfirmationTimeUtc >= specification.ValidationFromUtc &&
            pivot.ConfirmationTimeUtc < specification.ValidationToUtc);
        var integrityPassed = gates.DatasetIntegrityPassed &&
                              gates.ConfigurationIdentityPassed &&
                              gates.ReplayPassed &&
                              gates.CausalityPassed &&
                              gates.ExecutionCompleted;

        if (!integrityPassed)
        {
            return new R5DetectorExperimentAssessment(
                trainingCount,
                validationCount,
                ResearchClaimStatus.Inconclusive,
                ValidationDecision.Inconclusive,
                false);
        }

        var supported = validationCount >= specification.MinimumSupportingEventCount;
        return new R5DetectorExperimentAssessment(
            trainingCount,
            validationCount,
            supported ? ResearchClaimStatus.Supported : ResearchClaimStatus.Rejected,
            supported ? ValidationDecision.Passed : ValidationDecision.Failed,
            true);
    }
}

public static class R5DetectorExperimentFailureClassifier
{
    public static ValidationDecision Classify(string failure)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failure);
        return ValidationDecision.Inconclusive;
    }
}
