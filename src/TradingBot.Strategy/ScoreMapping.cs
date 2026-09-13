namespace TradingBot.Strategy;

public enum ScoreRangeMode
{
    Constant = 0,
    LinearInterpolation = 1,
}

public sealed record ScoreRange
{
    public ScoreRange(
        decimal? lowerBound,
        bool includesLowerBound,
        decimal? upperBound,
        bool includesUpperBound,
        ScoreRangeMode mode,
        decimal lowerScore,
        decimal upperScore)
    {
        LowerBound = lowerBound;
        IncludesLowerBound = includesLowerBound;
        UpperBound = upperBound;
        IncludesUpperBound = includesUpperBound;
        Mode = mode;
        LowerScore = lowerScore;
        UpperScore = upperScore;
    }

    public decimal? LowerBound { get; }

    public bool IncludesLowerBound { get; }

    public decimal? UpperBound { get; }

    public bool IncludesUpperBound { get; }

    public ScoreRangeMode Mode { get; }

    public decimal LowerScore { get; }

    public decimal UpperScore { get; }

    public static ScoreRange Constant(
        decimal? lowerBound,
        bool includesLowerBound,
        decimal? upperBound,
        bool includesUpperBound,
        decimal score) => new(
            lowerBound,
            includesLowerBound,
            upperBound,
            includesUpperBound,
            ScoreRangeMode.Constant,
            score,
            score);

    public static ScoreRange Interpolate(
        decimal lowerBound,
        bool includesLowerBound,
        decimal upperBound,
        bool includesUpperBound,
        decimal lowerScore,
        decimal upperScore) => new(
            lowerBound,
            includesLowerBound,
            upperBound,
            includesUpperBound,
            ScoreRangeMode.LinearInterpolation,
            lowerScore,
            upperScore);

    internal bool Contains(decimal value) =>
        (LowerBound is null || value > LowerBound || value == LowerBound && IncludesLowerBound) &&
        (UpperBound is null || value < UpperBound || value == UpperBound && IncludesUpperBound);

    internal decimal Map(decimal value) => Mode switch
    {
        ScoreRangeMode.Constant => LowerScore,
        ScoreRangeMode.LinearInterpolation => checked(
            LowerScore +
            ((value - LowerBound!.Value) / (UpperBound!.Value - LowerBound.Value)) *
            (UpperScore - LowerScore)),
        _ => throw new InvalidOperationException("Unsupported score-range mode."),
    };
}

public sealed class ScoreMapping
{
    public ScoreMapping(IReadOnlyList<ScoreRange> ranges)
    {
        ArgumentNullException.ThrowIfNull(ranges);
        if (ranges.Count == 0 || ranges.Any(value => value is null))
        {
            throw new ArgumentException("A score mapping requires non-null ranges.", nameof(ranges));
        }

        var snapshot = ranges.ToArray();
        Validate(snapshot);
        Ranges = Array.AsReadOnly(snapshot);
    }

    public IReadOnlyList<ScoreRange> Ranges { get; }

    public decimal Map(decimal value)
    {
        var matches = Ranges.Where(range => range.Contains(value)).ToArray();
        if (matches.Length != 1)
        {
            throw new InvalidOperationException("A valid mapping must resolve every value exactly once.");
        }

        return matches[0].Map(value);
    }

    private static void Validate(IReadOnlyList<ScoreRange> ranges)
    {
        if (ranges[0].LowerBound is not null || ranges[^1].UpperBound is not null)
        {
            throw new ArgumentException("A score mapping must cover the complete decimal domain.", nameof(ranges));
        }

        for (var index = 0; index < ranges.Count; index++)
        {
            var range = ranges[index];
            if (range.LowerBound is null && range.IncludesLowerBound ||
                range.UpperBound is null && range.IncludesUpperBound ||
                range.LowerBound is not null && range.UpperBound is not null &&
                range.LowerBound.Value >= range.UpperBound.Value ||
                range.LowerScore is < 0m or > 100m ||
                range.UpperScore is < 0m or > 100m ||
                !Enum.IsDefined(range.Mode) ||
                range.Mode == ScoreRangeMode.Constant && range.LowerScore != range.UpperScore ||
                range.Mode == ScoreRangeMode.LinearInterpolation &&
                (range.LowerBound is null ||
                 range.UpperBound is null ||
                 !HasRepresentableWidth(range.LowerBound.Value, range.UpperBound.Value)))
            {
                throw new ArgumentException("A score range is invalid or unsupported.", nameof(ranges));
            }

            if (index == 0)
            {
                continue;
            }

            var previous = ranges[index - 1];
            if (previous.UpperBound is null ||
                range.LowerBound is null ||
                previous.UpperBound.Value != range.LowerBound.Value ||
                previous.IncludesUpperBound == range.IncludesLowerBound)
            {
                throw new ArgumentException(
                    "Adjacent score ranges must meet without gaps or overlaps and exactly one must own the boundary.",
                    nameof(ranges));
            }
        }
    }

    private static bool HasRepresentableWidth(decimal lowerBound, decimal upperBound)
    {
        try
        {
            _ = checked(upperBound - lowerBound);
            return true;
        }
        catch (OverflowException)
        {
            return false;
        }
    }
}
