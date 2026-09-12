using Research.Domain.Backtesting;
using Research.Domain.Metrics;

namespace Research.Contracts;

/// <summary>
/// Evaluates exactly one confirmation-safe replay frame. Implementations are not given future frames.
/// </summary>
public interface ITradeIntentStrategy
{
    string StrategyCode { get; }

    int RulesetVersion { get; }

    IReadOnlyList<TradeIntent> Evaluate(
        ResearchBacktestRequest request,
        BacktestFrame frame,
        CancellationToken cancellationToken);
}
