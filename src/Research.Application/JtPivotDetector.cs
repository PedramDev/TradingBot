using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Research.Domain.MarketData;
using Research.Domain.Pivots;

namespace Research.Application.Pivots;

public sealed class JtPivotDetector
{
    public const string StrategyCode = JtPivotRuleset.StrategyCode;
    public const int RulesetVersion = JtPivotRuleset.RulesetVersion;

    public IReadOnlyList<PivotEvent> Detect(
        IReadOnlyList<ResearchCandle> candles,
        PivotParameters parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(parameters);

        cancellationToken.ThrowIfCancellationRequested();
        var minorPivots = DetectMinor(candles, parameters, cancellationToken);
        var histogram = MacdCalculator.CalculateHistogram(
            candles.Select(candle => candle.Close).ToArray(),
            parameters.MacdFast,
            parameters.MacdSlow,
            parameters.MacdSignal,
            cancellationToken);
        var positionBySequence = candles
            .Select((candle, position) => (candle.Sequence, Position: position))
            .ToDictionary(item => item.Sequence, item => item.Position);
        var minorById = minorPivots.ToDictionary(pivot => pivot.PivotId);
        var majorPivots = new List<PivotEvent>();

        foreach (var pivot in minorPivots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!pivot.PreviousOppositePivotId.HasValue ||
                !minorById.TryGetValue(pivot.PreviousOppositePivotId.Value, out var previousOpposite))
            {
                continue;
            }

            var occurrencePosition = positionBySequence[pivot.OccurrenceIndex];
            var previousPosition = positionBySequence[previousOpposite.OccurrenceIndex];
            var waveAmplitude = pivot.Kind == PivotKind.High
                ? pivot.Price - previousOpposite.Price
                : previousOpposite.Price - pivot.Price;
            if (waveAmplitude <= 0m || !HasWaveSign(histogram, previousPosition, occurrencePosition, pivot.Kind))
            {
                continue;
            }

            var retracementPosition = FindRetracement(candles, occurrencePosition, pivot, waveAmplitude, parameters);
            var signChangePosition = FindOppositeMacdSign(histogram, occurrencePosition, pivot.Kind);
            if (!retracementPosition.HasValue || !signChangePosition.HasValue)
            {
                continue;
            }

            var minorConfirmationPosition = positionBySequence[pivot.ConfirmationIndex];
            var confirmationPosition = Math.Max(
                minorConfirmationPosition,
                Math.Max(retracementPosition.Value, signChangePosition.Value));
            var occurrenceCandle = candles[occurrencePosition];
            var confirmationCandle = candles[confirmationPosition];
            majorPivots.Add(new PivotEvent(
                CreatePivotId(occurrenceCandle, pivot.Kind, PivotLevel.Major),
                StrategyCode,
                RulesetVersion,
                pivot.Symbol,
                pivot.Timeframe,
                pivot.Kind,
                PivotLevel.Major,
                pivot.OccurrenceIndex,
                confirmationCandle.Sequence,
                pivot.OccurrenceTimeUtc,
                confirmationCandle.CloseTimeUtc,
                pivot.Price,
                pivot.PivotId,
                pivot.PreviousOppositePivotId)
            {
                RetracementConfirmationTimeUtc = candles[retracementPosition.Value].CloseTimeUtc,
                MacdSignChangeTimeUtc = candles[signChangePosition.Value].CloseTimeUtc
            });
        }

        return minorPivots
            .Concat(majorPivots)
            .OrderBy(pivot => pivot.ConfirmationTimeUtc)
            .ThenBy(pivot => pivot.Level)
            .ThenBy(pivot => pivot.OccurrenceIndex)
            .ToArray();
    }

    public IReadOnlyList<PivotEvent> DetectMinor(
        IReadOnlyList<ResearchCandle> candles,
        PivotParameters parameters,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(parameters);

        var stream = new JtPivotStream(parameters);
        var results = new List<PivotEvent>();
        foreach (var candle in candles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            results.AddRange(stream.Push(candle));
        }

        return results;
    }

    internal static PivotEvent? EvaluateCandidate(
        IReadOnlyList<ResearchCandle> candles,
        int index,
        PivotParameters parameters,
        Guid? previousOppositePivotId)
    {
        var candidate = candles[index];
        var first = index - parameters.LeftWindow;
        var last = index + parameters.RightWindow;

        var isHigh = true;
        var isLow = true;
        for (var otherIndex = first; otherIndex <= last; otherIndex++)
        {
            if (otherIndex == index)
            {
                continue;
            }

            var other = candles[otherIndex];
            isHigh &= candidate.High > other.High;
            isLow &= candidate.Low < other.Low;
        }

        if (isHigh == isLow)
        {
            return null;
        }

        var kind = isHigh ? PivotKind.High : PivotKind.Low;
        var confirmation = candles[last];
        return new PivotEvent(
            CreatePivotId(candidate, kind, PivotLevel.Minor),
            StrategyCode,
            RulesetVersion,
            candidate.Symbol,
            candidate.Timeframe,
            kind,
            PivotLevel.Minor,
            candidate.Sequence,
            confirmation.Sequence,
            candidate.CloseTimeUtc,
            confirmation.CloseTimeUtc,
            isHigh ? candidate.High : candidate.Low,
            null,
            previousOppositePivotId);
    }

    internal static Guid CreatePivotId(ResearchCandle candle, PivotKind kind, PivotLevel level)
    {
        var identity = string.Create(
            CultureInfo.InvariantCulture,
            $"{StrategyCode}|{RulesetVersion}|{candle.Symbol}|{candle.Timeframe}|{candle.CloseTimeUtc:O}|{kind}|{level}");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(identity));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[7] = (byte)((guidBytes[7] & 0x0f) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3f) | 0x80);
        return new Guid(guidBytes);
    }

    private static bool HasWaveSign(
        IReadOnlyList<decimal?> histogram,
        int waveStart,
        int waveEnd,
        PivotKind kind)
    {
        for (var index = waveStart; index <= waveEnd; index++)
        {
            if (kind == PivotKind.High && histogram[index] > 0m)
            {
                return true;
            }

            if (kind == PivotKind.Low && histogram[index] < 0m)
            {
                return true;
            }
        }

        return false;
    }

    private static int? FindRetracement(
        IReadOnlyList<ResearchCandle> candles,
        int occurrencePosition,
        PivotEvent pivot,
        decimal waveAmplitude,
        PivotParameters parameters)
    {
        var threshold = pivot.Kind == PivotKind.High
            ? pivot.Price - (parameters.MinimumRetracement * waveAmplitude)
            : pivot.Price + (parameters.MinimumRetracement * waveAmplitude);

        for (var index = occurrencePosition + 1; index < candles.Count; index++)
        {
            if (pivot.Kind == PivotKind.High && candles[index].Low <= threshold)
            {
                return index;
            }

            if (pivot.Kind == PivotKind.Low && candles[index].High >= threshold)
            {
                return index;
            }
        }

        return null;
    }

    private static int? FindOppositeMacdSign(
        IReadOnlyList<decimal?> histogram,
        int occurrencePosition,
        PivotKind kind)
    {
        for (var index = occurrencePosition + 1; index < histogram.Count; index++)
        {
            if (kind == PivotKind.High && histogram[index] < 0m)
            {
                return index;
            }

            if (kind == PivotKind.Low && histogram[index] > 0m)
            {
                return index;
            }
        }

        return null;
    }
}

public sealed class JtPivotStream
{
    private readonly PivotParameters _parameters;
    private readonly List<ResearchCandle> _candles = [];
    private readonly Dictionary<PivotKind, Guid> _lastByKind = [];

    public JtPivotStream(PivotParameters parameters)
    {
        _parameters = parameters ?? throw new ArgumentNullException(nameof(parameters));
    }

    public int PendingCandidateCount => Math.Min(
        _parameters.RightWindow,
        Math.Max(0, _candles.Count - _parameters.LeftWindow));

    public IReadOnlyList<PivotEvent> Push(ResearchCandle candle)
    {
        ArgumentNullException.ThrowIfNull(candle);
        ValidateNext(candle);
        _candles.Add(candle);

        var candidateIndex = _candles.Count - 1 - _parameters.RightWindow;
        if (candidateIndex < _parameters.LeftWindow)
        {
            return [];
        }

        var candidate = _candles[candidateIndex];
        var high = IsUniqueExtreme(candidateIndex, PivotKind.High);
        var low = IsUniqueExtreme(candidateIndex, PivotKind.Low);
        if (high == low)
        {
            return [];
        }

        var kind = high ? PivotKind.High : PivotKind.Low;
        var oppositeKind = kind == PivotKind.High ? PivotKind.Low : PivotKind.High;
        _lastByKind.TryGetValue(oppositeKind, out var previousOpposite);
        var pivot = JtPivotDetector.EvaluateCandidate(
            _candles,
            candidateIndex,
            _parameters,
            previousOpposite == Guid.Empty ? null : previousOpposite);

        if (pivot is null)
        {
            return [];
        }

        _lastByKind[kind] = pivot.PivotId;
        return [pivot];
    }

    private bool IsUniqueExtreme(int index, PivotKind kind)
    {
        var candidate = _candles[index];
        var first = index - _parameters.LeftWindow;
        var last = index + _parameters.RightWindow;
        for (var otherIndex = first; otherIndex <= last; otherIndex++)
        {
            if (otherIndex == index)
            {
                continue;
            }

            if (kind == PivotKind.High && candidate.High <= _candles[otherIndex].High)
            {
                return false;
            }

            if (kind == PivotKind.Low && candidate.Low >= _candles[otherIndex].Low)
            {
                return false;
            }
        }

        return true;
    }

    private void ValidateNext(ResearchCandle candle)
    {
        if (_candles.Count == 0)
        {
            return;
        }

        var previous = _candles[^1];
        if (!StringComparer.Ordinal.Equals(previous.Symbol, candle.Symbol) ||
            !StringComparer.Ordinal.Equals(previous.Timeframe, candle.Timeframe))
        {
            throw new ArgumentException("All candles must have the same symbol and timeframe.", nameof(candle));
        }

        if (candle.Sequence <= previous.Sequence || candle.CloseTimeUtc <= previous.CloseTimeUtc)
        {
            throw new ArgumentException("Candles must have strictly increasing sequences and close times.", nameof(candle));
        }
    }
}
