using System.Collections.ObjectModel;
using System.Text.Json;
using TradingBot.Strategy;

namespace TradingBot.CoreE2E;

public sealed record CoreE2EOutput(
    string Verdict,
    JsonElement ConfigurationManifest,
    string ConfigurationManifestSha256,
    ApprovedDatasetIdentity Dataset,
    IReadOnlyDictionary<string, int> TimeframeCandleCounts,
    IReadOnlyList<CoreE2EStageReport> Stages,
    string RunSummarySha256,
    bool ReplayPassed,
    bool PrefixInvariancePassed,
    IReadOnlyList<CoreE2EPrefixCheck> PrefixChecks,
    IReadOnlyDictionary<string, int> P13DecisionTypes,
    IReadOnlyDictionary<string, int> P13ReasonCategories,
    IReadOnlyDictionary<string, int> P14EvaluationStates,
    IReadOnlyDictionary<string, int> P14RejectionCategories)
{
    public static CoreE2EOutput Create(
        CoreE2EVerificationResult verification,
        CoreE2EManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(verification);
        ArgumentNullException.ThrowIfNull(manifest);
        using var manifestDocument = JsonDocument.Parse(manifest.CanonicalJson);
        var decisions = verification.Run.Decisions;
        var evaluations = verification.Run.TradePlanEvaluations;
        return new CoreE2EOutput(
            verification.ReplayPassed && verification.PrefixInvariancePassed
                ? "CORE_E2E_PASS"
                : "CORE_E2E_FAIL",
            manifestDocument.RootElement.Clone(),
            manifest.ManifestSha256,
            manifest.Dataset,
            verification.Run.TimeframeCandleCounts,
            verification.Run.Stages,
            verification.Run.SummarySha256,
            verification.ReplayPassed,
            verification.PrefixInvariancePassed,
            verification.PrefixChecks,
            CountBy(decisions.Select(value => value.Decision.ToString())),
            CountBy(decisions.SelectMany(value => value.ReasonCodes).Select(value => value.ToString())),
            CountBy(evaluations.Select(value => value.State.ToString())),
            CountBy(evaluations
                .Where(value => value.State == TradePlanEvaluationState.Rejected)
                .Select(value => value.Rejection!.Reason.ToString())));
    }

    private static IReadOnlyDictionary<string, int> CountBy(IEnumerable<string> values) =>
        new ReadOnlyDictionary<string, int>(values
            .GroupBy(value => value, StringComparer.Ordinal)
            .OrderBy(group => group.Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal));
}
