using TradingBot.Domain;

namespace TradingBot.MarketData;

public static class CandleQualityScanner
{
    public static CandleQualityReport Analyze(IReadOnlyList<Candle> candles)
    {
        ArgumentNullException.ThrowIfNull(candles);

        if (candles.Count == 0)
        {
            return new CandleQualityReport([], [], []);
        }

        EnsureSingleStream(candles);

        var duplicates = new List<DuplicateCandle>();
        var outOfOrder = new List<OutOfOrderCandle>();
        var seen = new HashSet<CandleIdentity>();

        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            var identity = ToIdentity(candle);
            if (!seen.Add(identity))
            {
                duplicates.Add(new DuplicateCandle(identity));
            }

            if (index > 0 && candle.OpenTimeUtc < candles[index - 1].OpenTimeUtc)
            {
                outOfOrder.Add(new OutOfOrderCandle(
                    candles[index - 1].OpenTimeUtc,
                    candle.OpenTimeUtc));
            }
        }

        var missing = FindMissingIntervals(candles);
        return new CandleQualityReport(duplicates, outOfOrder, missing);
    }

    private static IReadOnlyList<MissingCandleInterval> FindMissingIntervals(
        IReadOnlyList<Candle> candles)
    {
        var orderedUniqueOpenTimes = candles
            .Select(candle => candle.OpenTimeUtc)
            .Distinct()
            .Order()
            .ToArray();
        var duration = candles[0].Timeframe.Duration;
        var missing = new List<MissingCandleInterval>();

        for (var index = 1; index < orderedUniqueOpenTimes.Length; index++)
        {
            for (var expected = orderedUniqueOpenTimes[index - 1].Add(duration);
                 expected < orderedUniqueOpenTimes[index];
                 expected = expected.Add(duration))
            {
                missing.Add(new MissingCandleInterval(expected));
            }
        }

        return missing;
    }

    private static void EnsureSingleStream(IReadOnlyList<Candle> candles)
    {
        var first = candles[0];
        if (candles.Any(candle =>
                candle.Instrument != first.Instrument ||
                candle.Timeframe != first.Timeframe ||
                candle.Provider != first.Provider))
        {
            throw new ArgumentException(
                "Quality analysis requires one instrument, timeframe, and provider stream.",
                nameof(candles));
        }
    }

    private static CandleIdentity ToIdentity(Candle candle) =>
        new(candle.Instrument, candle.Timeframe, candle.OpenTimeUtc, candle.Provider);
}
