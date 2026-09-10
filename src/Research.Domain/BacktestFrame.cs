using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Domain.Backtesting;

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
