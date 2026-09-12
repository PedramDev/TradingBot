using Research.Domain.Pivots;

namespace Research.Contracts;

public sealed record PivotReplayEvidence(
    Guid RunId,
    string DatasetVersion,
    string FeatureVersion,
    PivotParameters Parameters,
    IReadOnlyList<PivotEvent> Pivots);

public interface IBacktestEvidenceReader
{
    Task<PivotReplayEvidence> LoadPivotReplayEvidenceAsync(
        Guid runId,
        CancellationToken cancellationToken);
}
