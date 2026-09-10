using TradingBot.Domain;

namespace TradingBot.MarketData;

public static class CandleResampler
{
    public static IReadOnlyList<Candle> Resample(
        IReadOnlyList<Candle> source,
        Timeframe targetTimeframe)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.Count == 0)
        {
            return [];
        }

        var sourceTimeframe = source[0].Timeframe;
        ValidateTimeframes(sourceTimeframe, targetTimeframe);

        var quality = CandleQualityScanner.Analyze(source);
        if (quality.HasIssues)
        {
            throw new InvalidOperationException(
                "Cannot resample a stream containing duplicates, out-of-order candles, or missing intervals.");
        }

        if (source.Any(candle => !IsAligned(candle.OpenTimeUtc, sourceTimeframe)))
        {
            throw new InvalidOperationException("Source candle open times must align to the source timeframe.");
        }

        var sourceVersion = source[0].SourceVersion;
        if (source.Any(candle => !string.Equals(candle.SourceVersion, sourceVersion, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("Cannot aggregate candles with different source versions.");
        }

        var requiredCount = targetTimeframe.Minutes / sourceTimeframe.Minutes;
        var result = new List<Candle>();

        foreach (var bucket in source.GroupBy(candle => GetBucketStart(candle.OpenTimeUtc, targetTimeframe)))
        {
            var candles = bucket.ToArray();
            var bucketStart = bucket.Key;
            var bucketClose = bucketStart.Add(targetTimeframe.Duration);

            if (candles.Length != requiredCount ||
                candles[0].OpenTimeUtc != bucketStart ||
                candles[^1].CloseTimeUtc != bucketClose)
            {
                continue;
            }

            result.Add(new Candle(
                candles[0].Instrument,
                targetTimeframe,
                bucketStart,
                bucketClose,
                candles[0].Open,
                candles.Max(candle => candle.High),
                candles.Min(candle => candle.Low),
                candles[^1].Close,
                candles.Sum(candle => candle.Volume),
                candles[0].Provider,
                sourceVersion));
        }

        return result;
    }

    private static void ValidateTimeframes(Timeframe source, Timeframe target)
    {
        if (source.Minutes <= 0 ||
            target.Minutes <= source.Minutes ||
            target.Minutes % source.Minutes != 0)
        {
            throw new ArgumentException(
                "Target timeframe must be a greater integer multiple of the source timeframe.",
                nameof(target));
        }
    }

    private static bool IsAligned(DateTimeOffset timestamp, Timeframe timeframe) =>
        TicksSinceUnixEpoch(timestamp) % timeframe.Duration.Ticks == 0;

    private static DateTimeOffset GetBucketStart(DateTimeOffset timestamp, Timeframe timeframe)
    {
        var durationTicks = timeframe.Duration.Ticks;
        var elapsedTicks = TicksSinceUnixEpoch(timestamp);
        var remainder = elapsedTicks % durationTicks;
        if (remainder < 0)
        {
            remainder += durationTicks;
        }

        return timestamp.AddTicks(-remainder);
    }

    private static long TicksSinceUnixEpoch(DateTimeOffset timestamp) =>
        (timestamp - DateTimeOffset.UnixEpoch).Ticks;
}
