using Research.Domain.MarketData;

namespace Research.Contracts;

public sealed record CandleRangeRequest(
    string Symbol,
    string Timeframe,
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    string DatasetVersion);

public interface IHistoricalCandleSource
{
    Task<IReadOnlyList<ResearchCandle>> LoadAsync(CandleRangeRequest request, CancellationToken cancellationToken);
}
