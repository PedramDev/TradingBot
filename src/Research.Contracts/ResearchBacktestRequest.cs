using Research.Domain.Pivots;

namespace Research.Contracts;

public sealed record ResearchBacktestRequest(
    Guid RunId,
    string Symbol,
    string Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    string DatasetVersion,
    string FeatureVersion,
    PivotParameters Parameters,
    int? RandomSeed);

public interface IResearchClock
{
    DateTimeOffset UtcNow { get; }
}
