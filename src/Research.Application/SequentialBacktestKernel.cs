using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Backtesting;

public sealed class BacktestFrame : IEquatable<BacktestFrame>
{
    public BacktestFrame(ResearchCandle candle, IReadOnlyList<PivotEvent> availablePivots)
    {
        Candle = candle;
        AvailablePivots = availablePivots;
    }

    public ResearchCandle Candle { get; }
    public IReadOnlyList<PivotEvent> AvailablePivots { get; }

    public bool Equals(BacktestFrame? other) =>
        other is not null && Candle == other.Candle && AvailablePivots.SequenceEqual(other.AvailablePivots);

    public override bool Equals(object? obj) => Equals(obj as BacktestFrame);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Candle);
        foreach (var pivot in AvailablePivots)
        {
            hash.Add(pivot);
        }

        return hash.ToHashCode();
    }
}

public sealed class SequentialBacktestKernel
{
    public IReadOnlyList<BacktestFrame> Replay(
        IReadOnlyList<ResearchCandle> candles,
        IReadOnlyList<PivotEvent> pivots)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(pivots);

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
}
