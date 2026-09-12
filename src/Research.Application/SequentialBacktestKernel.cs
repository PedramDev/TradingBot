using Research.Application.Pivots;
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
        => Replay(candles, pivots, PivotParameters.Default, cancellationToken);

    public IReadOnlyList<BacktestFrame> Replay(
        IReadOnlyList<ResearchCandle> candles,
        IReadOnlyList<PivotEvent> pivots,
        PivotParameters parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(pivots);
        ArgumentNullException.ThrowIfNull(parameters);
        ValidateInput(candles, pivots);
        var expectedPivots = new JtPivotDetector().Detect(candles, parameters, cancellationToken);
        if (!expectedPivots.SequenceEqual(pivots))
        {
            throw new ArgumentException(
                "Replay pivots must exactly match deterministic JT-PIVOT-001/v1 detection for the supplied parameters.",
                nameof(pivots));
        }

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
        CandleStreamValidator.Validate(candles, nameof(candles));

        if (candles.Count == 0 && pivots.Count > 0)
        {
            throw new ArgumentException("Pivots cannot be replayed without candles.", nameof(pivots));
        }

        if (candles.Count > 0 && pivots.Any(pivot =>
                !StringComparer.Ordinal.Equals(pivot.StrategyCode, JtPivotDetector.StrategyCode) ||
                pivot.RulesetVersion != JtPivotDetector.RulesetVersion ||
                !StringComparer.Ordinal.Equals(pivot.Symbol, candles[0].Symbol) ||
                !StringComparer.Ordinal.Equals(pivot.Timeframe, candles[0].Timeframe)))
        {
            throw new ArgumentException("Replay pivots must match the candle identity.", nameof(pivots));
        }

        var candlesBySequence = candles.ToDictionary(candle => candle.Sequence);
        if (pivots.Select(pivot => pivot.PivotId).Distinct().Count() != pivots.Count)
        {
            throw new ArgumentException("Replay pivot identifiers must be unique.", nameof(pivots));
        }

        foreach (var pivot in pivots)
        {
            if (!Enum.IsDefined(pivot.Kind) ||
                !Enum.IsDefined(pivot.Level) ||
                pivot.OccurrenceTimeUtc.Offset != TimeSpan.Zero ||
                pivot.ConfirmationTimeUtc.Offset != TimeSpan.Zero ||
                (pivot.RetracementConfirmationTimeUtc.HasValue &&
                 pivot.RetracementConfirmationTimeUtc.Value.Offset != TimeSpan.Zero) ||
                (pivot.MacdSignChangeTimeUtc.HasValue &&
                 pivot.MacdSignChangeTimeUtc.Value.Offset != TimeSpan.Zero) ||
                !candlesBySequence.TryGetValue(pivot.OccurrenceIndex, out var occurrence) ||
                !candlesBySequence.TryGetValue(pivot.ConfirmationIndex, out var confirmation) ||
                pivot.OccurrenceTimeUtc != occurrence.CloseTimeUtc ||
                pivot.ConfirmationTimeUtc != confirmation.CloseTimeUtc ||
                pivot.ConfirmationIndex < pivot.OccurrenceIndex ||
                pivot.ConfirmationTimeUtc < pivot.OccurrenceTimeUtc ||
                pivot.Price != (pivot.Kind == PivotKind.High ? occurrence.High : occurrence.Low) ||
                pivot.PivotId != JtPivotDetector.CreatePivotId(occurrence, pivot.Kind, pivot.Level))
            {
                throw new ArgumentException(
                    "Replay pivot occurrence and confirmation metadata must match closed candles.", nameof(pivots));
            }
        }

        var pivotsById = pivots.ToDictionary(pivot => pivot.PivotId);
        foreach (var pivot in pivots)
        {
            PivotEvent? previousOpposite = null;
            if (pivot.PreviousOppositePivotId.HasValue &&
                (!pivotsById.TryGetValue(pivot.PreviousOppositePivotId.Value, out previousOpposite) ||
                 previousOpposite.Level != PivotLevel.Minor ||
                 previousOpposite.Kind == pivot.Kind ||
                 previousOpposite.OccurrenceIndex >= pivot.OccurrenceIndex))
            {
                throw new ArgumentException("Previous opposite pivot reference is invalid.", nameof(pivots));
            }

            if (pivot.Level == PivotLevel.Minor)
            {
                if (pivot.BasePivotId.HasValue ||
                    pivot.RetracementConfirmationTimeUtc.HasValue ||
                    pivot.MacdSignChangeTimeUtc.HasValue)
                {
                    throw new ArgumentException("Minor pivot graph metadata is invalid.", nameof(pivots));
                }

                continue;
            }

            if (!pivot.BasePivotId.HasValue ||
                !pivotsById.TryGetValue(pivot.BasePivotId.Value, out var basePivot) ||
                basePivot.Level != PivotLevel.Minor ||
                basePivot.Kind != pivot.Kind ||
                basePivot.OccurrenceIndex != pivot.OccurrenceIndex ||
                basePivot.OccurrenceTimeUtc != pivot.OccurrenceTimeUtc ||
                basePivot.Price != pivot.Price ||
                basePivot.PreviousOppositePivotId != pivot.PreviousOppositePivotId ||
                !pivot.RetracementConfirmationTimeUtc.HasValue ||
                !pivot.MacdSignChangeTimeUtc.HasValue ||
                !candles.Any(candle => candle.CloseTimeUtc == pivot.RetracementConfirmationTimeUtc.Value) ||
                !candles.Any(candle => candle.CloseTimeUtc == pivot.MacdSignChangeTimeUtc.Value) ||
                pivot.RetracementConfirmationTimeUtc <= pivot.OccurrenceTimeUtc ||
                pivot.MacdSignChangeTimeUtc <= pivot.OccurrenceTimeUtc ||
                pivot.ConfirmationTimeUtc != new[]
                {
                    basePivot.ConfirmationTimeUtc,
                    pivot.RetracementConfirmationTimeUtc.Value,
                    pivot.MacdSignChangeTimeUtc.Value
                }.Max())
            {
                throw new ArgumentException("Major pivot graph metadata is invalid.", nameof(pivots));
            }
        }
    }
}
