namespace Research.Application.Pivots;

public static class MacdCalculator
{
    public static IReadOnlyList<decimal?> CalculateHistogram(
        IReadOnlyList<decimal> values,
        int fastPeriod,
        int slowPeriod,
        int signalPeriod)
    {
        ArgumentNullException.ThrowIfNull(values);
        if (fastPeriod <= 0 || slowPeriod <= 0 || fastPeriod >= slowPeriod)
        {
            throw new ArgumentOutOfRangeException(nameof(fastPeriod));
        }

        if (signalPeriod <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(signalPeriod));
        }

        var fast = CalculateEma(values, fastPeriod);
        var slow = CalculateEma(values, slowPeriod);
        var macd = new decimal?[values.Count];
        var validMacd = new List<decimal>();
        var validIndexes = new List<int>();
        for (var index = 0; index < values.Count; index++)
        {
            if (fast[index].HasValue && slow[index].HasValue)
            {
                macd[index] = fast[index]!.Value - slow[index]!.Value;
                validMacd.Add(macd[index]!.Value);
                validIndexes.Add(index);
            }
        }

        var histogram = new decimal?[values.Count];
        var signal = CalculateEma(validMacd, signalPeriod);
        for (var validIndex = 0; validIndex < validMacd.Count; validIndex++)
        {
            if (signal[validIndex].HasValue)
            {
                histogram[validIndexes[validIndex]] = validMacd[validIndex] - signal[validIndex]!.Value;
            }
        }

        return histogram;
    }

    private static decimal?[] CalculateEma(IReadOnlyList<decimal> values, int period)
    {
        var result = new decimal?[values.Count];
        if (values.Count < period)
        {
            return result;
        }

        var seed = 0m;
        for (var index = 0; index < period; index++)
        {
            seed += values[index];
        }

        seed /= period;
        result[period - 1] = seed;
        var alpha = 2m / (period + 1m);
        for (var index = period; index < values.Count; index++)
        {
            result[index] = (alpha * values[index]) + ((1m - alpha) * result[index - 1]!.Value);
        }

        return result;
    }
}
