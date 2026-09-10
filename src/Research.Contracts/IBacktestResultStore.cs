using Research.Domain.Backtesting;
using Research.Domain.Metrics;
using Research.Domain.Pivots;
using Research.Domain.Runs;

namespace Research.Contracts;

public sealed record BacktestResult(
    BacktestRun Run,
    IReadOnlyList<PivotEvent> Pivots,
    IReadOnlyList<BacktestFrame> Frames,
    IReadOnlyList<TradeOutcome> Outcomes,
    PerformanceMetrics Metrics);

public interface IBacktestResultStore
{
    Task SaveAsync(BacktestResult result, CancellationToken cancellationToken);
}
