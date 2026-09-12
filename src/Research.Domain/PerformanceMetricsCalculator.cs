namespace Research.Domain.Metrics;

public sealed class PerformanceMetricsCalculator
{
    public PerformanceMetrics CalculateTrades(
        IReadOnlyList<BacktestTrade> trades,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        ArgumentNullException.ThrowIfNull(trades);
        EnsureObservationInterval(observationStartUtc, observationEndUtc);
        ValidateTrades(trades, observationStartUtc, observationEndUtc);

        var outcomes = trades.Select(trade => trade.ToOutcome()).ToArray();
        var baseline = Calculate(outcomes, observationStartUtc, observationEndUtc);
        if (trades.Count == 0)
        {
            return baseline;
        }

        var ordered = trades
            .OrderBy(trade => trade.ExitTimeUtc)
            .ThenBy(trade => trade.EntryTimeUtc)
            .ThenBy(trade => trade.TradeId)
            .ToArray();
        var winners = ordered.Where(trade => trade.NetPnl > 0m).ToArray();
        var losers = ordered.Where(trade => trade.NetPnl < 0m).ToArray();
        var positiveNetPnl = winners.Sum(trade => trade.NetPnl);
        var negativeNetPnl = Math.Abs(losers.Sum(trade => trade.NetPnl));
        var averagePositiveR = winners.Length == 0 ? 0m : winners.Average(trade => trade.ResultR);
        var averageNegativeR = losers.Length == 0 ? 0m : Math.Abs(losers.Average(trade => trade.ResultR));
        var orderedR = ordered.Select(trade => trade.ResultR).Order().ToArray();

        var equity = 0m;
        var peak = 0m;
        var maximumDrawdownPnl = 0m;
        foreach (var trade in ordered)
        {
            equity += trade.NetPnl;
            peak = Math.Max(peak, equity);
            maximumDrawdownPnl = Math.Max(maximumDrawdownPnl, peak - equity);
        }

        return baseline with
        {
            WinRate = Canonical((decimal)winners.Length / ordered.Length),
            ProfitFactor = Canonical(negativeNetPnl == 0m ? null : positiveNetPnl / negativeNetPnl),
            ExpectancyR = Canonical(ordered.Average(trade => trade.ResultR)),
            AverageMfeR = Canonical(ordered.Average(trade => trade.MfeR)),
            AverageMaeR = Canonical(ordered.Average(trade => trade.MaeR)),
            GrossPnl = Canonical(ordered.Sum(trade => trade.GrossPnl)),
            NetPnl = Canonical(ordered.Sum(trade => trade.NetPnl)),
            PayoffRatio = Canonical(averageNegativeR == 0m ? null : averagePositiveR / averageNegativeR),
            MaximumDrawdownPnl = Canonical(maximumDrawdownPnl),
            AverageR = Canonical(ordered.Average(trade => trade.ResultR)),
            MedianR = Canonical(CalculateMedian(orderedR)),
            SpreadCost = Canonical(ordered.Sum(trade => trade.SpreadCost)),
            CommissionCost = Canonical(ordered.Sum(trade => trade.CommissionCost)),
            SlippageCost = Canonical(ordered.Sum(trade => trade.SlippageCost)),
            SwapCost = Canonical(ordered.Sum(trade => trade.SwapCost))
        };
    }

    public PerformanceMetrics Calculate(
        IReadOnlyList<TradeOutcome> outcomes,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        ArgumentNullException.ThrowIfNull(outcomes);
        EnsureObservationInterval(observationStartUtc, observationEndUtc);

        ValidateOutcomes(outcomes, observationStartUtc, observationEndUtc);
        if (outcomes.Count == 0)
        {
            return new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);
        }

        var ordered = outcomes
            .OrderBy(outcome => outcome.ExitTimeUtc)
            .ThenBy(outcome => outcome.EntryTimeUtc)
            .ThenBy(outcome => outcome.TradeId)
            .ToArray();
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

    private static void ValidateTrades(
        IReadOnlyList<BacktestTrade> trades,
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        foreach (var trade in trades)
        {
            EnsureUtc(trade.EntryTimeUtc, nameof(trades));
            EnsureUtc(trade.ExitTimeUtc, nameof(trades));
            if (trade.EntryTimeUtc < observationStartUtc || trade.ExitTimeUtc > observationEndUtc)
            {
                throw new ArgumentException("Trade interval must be contained by the observation interval.", nameof(trades));
            }

            if (Math.Sign(trade.NetPnl) != Math.Sign(trade.ResultR))
            {
                throw new ArgumentException("Net PnL and R result must classify the trade consistently.", nameof(trades));
            }

            if (trade.SpreadCost < 0m ||
                trade.CommissionCost < 0m ||
                trade.SlippageCost < 0m ||
                trade.SwapCost < 0m ||
                trade.NetPnl != trade.GrossPnl - trade.TotalCost)
            {
                throw new ArgumentException("Trade costs and PnL decomposition are inconsistent.", nameof(trades));
            }
        }
    }

    private static decimal CalculateMedian(IReadOnlyList<decimal> orderedValues)
    {
        var middle = orderedValues.Count / 2;
        return orderedValues.Count % 2 == 0
            ? (orderedValues[middle - 1] + orderedValues[middle]) / 2m
            : orderedValues[middle];
    }

    private static decimal Canonical(decimal value) =>
        decimal.Round(value, 12, MidpointRounding.AwayFromZero);

    private static decimal? Canonical(decimal? value) =>
        value is null ? null : Canonical(value.Value);

    private static void EnsureObservationInterval(
        DateTimeOffset observationStartUtc,
        DateTimeOffset observationEndUtc)
    {
        EnsureUtc(observationStartUtc, nameof(observationStartUtc));
        EnsureUtc(observationEndUtc, nameof(observationEndUtc));
        if (observationEndUtc <= observationStartUtc)
        {
            throw new ArgumentOutOfRangeException(nameof(observationEndUtc));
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
