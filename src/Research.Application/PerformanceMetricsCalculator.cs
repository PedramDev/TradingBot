using Research.Domain.Metrics;

namespace Research.Application.Metrics;

public sealed class PerformanceMetricsCalculator
{
    public PerformanceMetrics Calculate(
        IReadOnlyList<TradeOutcome> outcomes,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        EnsureUtc(observationStartUtc, nameof(observationStartUtc));
        EnsureUtc(observationEndUtc, nameof(observationEndUtc));
        if (observationEndUtc <= observationStartUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(observationEndUtc));
        }

        ValidateOutcomes(outcomes, observationStartUtc, observationEndUtc);
        if (outcomes.Count == 0)
        {
            return new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);
        }

        var ordered = outcomes.OrderBy(outcome => outcome.ExitTimeUtc).ThenBy(outcome => outcome.EntryTimeUtc).ToArray();
        var wins = ordered.Where(outcome => outcome.ResultR > 0m).ToArray();
        var losses = ordered.Where(outcome => outcome.ResultR < 0m).ToArray();
        var grossProfit = wins.Sum(outcome => outcome.ResultR);
        var grossLoss = Math.Abs(losses.Sum(outcome => outcome.ResultR));
        decimal? profitFactor = grossLoss == 0m ? null : grossProfit / grossLoss;

        var equity = 0m;
        var peak = 0m;
        var maximumDrawdown = 0m;
        var currentLosingStreak = 0;
        var longestLosingStreak = 0;
        foreach (var outcome in ordered)
        {
            equity += outcome.ResultR;
            peak = Math.Max(peak, equity);
            maximumDrawdown = Math.Max(maximumDrawdown, peak - equity);

            currentLosingStreak = outcome.ResultR < 0m ? currentLosingStreak + 1 : 0;
            longestLosingStreak = Math.Max(longestLosingStreak, currentLosingStreak);
        }

        var netResult = ordered.Sum(outcome => outcome.ResultR);
        var averageDurationTicks = (long)ordered.Average(outcome => (decimal)(outcome.ExitTimeUtc - outcome.EntryTimeUtc).Ticks);

        return new PerformanceMetrics(
            ordered.Length,
            (decimal)wins.Length / ordered.Length,
            wins.Length == 0 ? 0m : wins.Average(outcome => outcome.ResultR),
            losses.Length == 0 ? 0m : losses.Average(outcome => outcome.ResultR),
            netResult / ordered.Length,
            profitFactor,
            maximumDrawdown,
            longestLosingStreak,
            CalculateExposure(ordered, observationStartUtc, observationEndUtc),
            maximumDrawdown == 0m ? null : netResult / maximumDrawdown,
            ordered.Average(outcome => outcome.MfeR),
            ordered.Average(outcome => outcome.MaeR),
            TimeSpan.FromTicks(averageDurationTicks));
    }

    private static decimal CalculateExposure(
        IReadOnlyList<TradeOutcome> outcomes,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        var intervals = outcomes
            .OrderBy(outcome => outcome.EntryTimeUtc)
            .Select(outcome => (Start: outcome.EntryTimeUtc, End: outcome.ExitTimeUtc))
            .ToArray();
        var coveredTicks = 0L;
        var currentStart = intervals[0].Start;
        var currentEnd = intervals[0].End;

        foreach (var interval in intervals.Skip(1))
        {
            if (interval.Start <= currentEnd)
            {
                currentEnd = interval.End > currentEnd ? interval.End : currentEnd;
                continue;
            }

            coveredTicks += (currentEnd - currentStart).Ticks;
            currentStart = interval.Start;
            currentEnd = interval.End;
        }

        coveredTicks += (currentEnd - currentStart).Ticks;
        return (decimal)coveredTicks / (observationEndUtc - observationStartUtc).Ticks;
    }

    private static void ValidateOutcomes(
        IReadOnlyList<TradeOutcome> outcomes,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        foreach (var outcome in outcomes)
        {
            EnsureUtc(outcome.EntryTimeUtc, nameof(outcomes));
            EnsureUtc(outcome.ExitTimeUtc, nameof(outcomes));
            if (outcome.ExitTimeUtc <= outcome.EntryTimeUtc)
            {
                throw new ArgumentException("Trade exit must follow entry.", nameof(outcomes));
            }

            if (outcome.EntryTimeUtc < observationStartUtc || outcome.ExitTimeUtc > observationEndUtc)
            {
                throw new ArgumentException("Trade interval must be contained by the observation interval.", nameof(outcomes));
            }

            if (outcome.MfeR < 0m || outcome.MaeR < 0m)
            {
                throw new ArgumentException("MFE and MAE are non-negative R magnitudes.", nameof(outcomes));
            }
        }
    }

    private static void EnsureUtc(DateTimeOffset timestamp, string parameterName)
    {
        if (timestamp.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Timestamp must have a UTC offset.", parameterName);
        }
    }
}
