using Research.Domain.Backtesting;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Backtesting;

public sealed class SequentialBacktestKernel
{
    public IReadOnlyList<BacktestFrame> Replay(
        IReadOnlyList<ResearchCandle> candles,
        IReadOnlyList<PivotEvent> pivots,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(pivots);
        ValidateInput(candles, pivots);

        var orderedPivots = pivots
            .OrderBy(pivot => pivot.ConfirmationTimeUtc)
            .ThenBy(pivot => pivot.Level)
            .ThenBy(pivot => pivot.OccurrenceIndex)
            .ToArray();
        var visible = new List<PivotEvent>();
        var frames = new List<BacktestFrame>(candles.Count);
        var nextPivot = 0;

        foreach (var candle in candles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            while (nextPivot < orderedPivots.Length &&
                   orderedPivots[nextPivot].ConfirmationTimeUtc <= candle.CloseTimeUtc)
            {
                visible.Add(orderedPivots[nextPivot]);
                nextPivot++;
            }

            frames.Add(new BacktestFrame(candle, visible.ToArray()));
        }

        return frames;
    }

    private static void ValidateInput(
        IReadOnlyList<ResearchCandle> candles,
        IReadOnlyList<PivotEvent> pivots)
    {
        for (var index = 1; index < candles.Count; index++)
        {
            var previous = candles[index - 1];
            var current = candles[index];
            if (current.Sequence <= previous.Sequence ||
                current.CloseTimeUtc <= previous.CloseTimeUtc ||
                !StringComparer.Ordinal.Equals(current.Symbol, previous.Symbol) ||
                !StringComparer.Ordinal.Equals(current.Timeframe, previous.Timeframe))
            {
                throw new ArgumentException("Replay candles must have one identity and strictly increasing sequence and close time.", nameof(candles));
            }
        }

        if (candles.Count == 0 && pivots.Count > 0)
        {
            throw new ArgumentException("Pivots cannot be replayed without candles.", nameof(pivots));
        }

        if (candles.Count > 0 && pivots.Any(pivot =>
                !StringComparer.Ordinal.Equals(pivot.Symbol, candles[0].Symbol) ||
                !StringComparer.Ordinal.Equals(pivot.Timeframe, candles[0].Timeframe)))
        {
            throw new ArgumentException("Replay pivots must match the candle identity.", nameof(pivots));
        }
    }
}
