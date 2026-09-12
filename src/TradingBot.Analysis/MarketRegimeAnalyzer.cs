using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class MarketRegimeAnalyzer
{
    public static MarketRegimeSeries Analyze(
        IReadOnlyList<Candle> candles,
        MarketRegimeOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new MarketRegimeOptions();
        var features = CandleFeatureCalculator.Calculate(candles, options.FeatureOptions);
        var swings = SwingStructureAnalyzer.Analyze(candles, options.SwingOptions).Swings
            .Where(value => value.Degree == options.SwingOptions.StructureDegree)
            .OrderBy(value => value.ConfirmedAtUtc)
            .ThenBy(value => value.Side)
            .ToArray();
        var points = new List<MarketRegimePoint>(candles.Count);
        var swingIndex = 0;
        var highCount = 0;
        var lowCount = 0;
        SwingLabel? latestHigh = null;
        SwingLabel? latestLow = null;
        TrendRegime? stableTrend = null;
        TrendRegime? pendingTrend = null;
        var pendingCount = 0;
        VolatilityRegime? rememberedVolatility = null;

        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            while (swingIndex < swings.Length &&
                   swings[swingIndex].ConfirmedAtUtc <= candle.CloseTimeUtc)
            {
                var swing = swings[swingIndex++];
                if (swing.Side == SwingSide.High)
                {
                    highCount++;
                    latestHigh = swing.Label;
                }
                else
                {
                    lowCount++;
                    latestLow = swing.Label;
                }
            }

            var rawTrend = ClassifyRawTrend(highCount, lowCount, latestHigh, latestLow);
            var trend = ApplyTrendHysteresis(
                rawTrend,
                options.TrendConfirmationBars,
                ref stableTrend,
                ref pendingTrend,
                ref pendingCount);
            var percentile = features.Points[index].AtrPercentile;
            var volatility = ApplyVolatilityHysteresis(
                percentile,
                options,
                ref rememberedVolatility);

            points.Add(new MarketRegimePoint(
                candle,
                rawTrend,
                trend,
                volatility,
                percentile,
                latestHigh,
                latestLow,
                highCount,
                lowCount));
        }

        return new MarketRegimeSeries(
            options,
            Array.AsReadOnly(points.ToArray()));
    }

    private static TrendRegime ClassifyRawTrend(
        int highCount,
        int lowCount,
        SwingLabel? latestHigh,
        SwingLabel? latestLow)
    {
        if (highCount < 2 || lowCount < 2)
        {
            return TrendRegime.InsufficientHistory;
        }

        return (latestHigh, latestLow) switch
        {
            (SwingLabel.HigherHigh, SwingLabel.HigherLow) => TrendRegime.BullTrend,
            (SwingLabel.LowerHigh, SwingLabel.LowerLow) => TrendRegime.BearTrend,
            (SwingLabel.EqualHigh, SwingLabel.EqualLow) => TrendRegime.Range,
            _ => TrendRegime.Transition,
        };
    }

    private static TrendRegime ApplyTrendHysteresis(
        TrendRegime candidate,
        int confirmationBars,
        ref TrendRegime? stable,
        ref TrendRegime? pending,
        ref int pendingCount)
    {
        if (candidate is TrendRegime.InsufficientHistory or TrendRegime.Transition)
        {
            pending = null;
            pendingCount = 0;
            return candidate;
        }

        if (stable == candidate)
        {
            pending = null;
            pendingCount = 0;
            return candidate;
        }

        if (pending == candidate)
        {
            pendingCount++;
        }
        else
        {
            pending = candidate;
            pendingCount = 1;
        }

        if (pendingCount < confirmationBars)
        {
            return TrendRegime.Transition;
        }

        stable = candidate;
        pending = null;
        pendingCount = 0;
        return candidate;
    }

    private static VolatilityRegime ApplyVolatilityHysteresis(
        FeatureValue percentile,
        MarketRegimeOptions options,
        ref VolatilityRegime? remembered)
    {
        if (percentile is not { Status: FeatureValueStatus.Available, Value: not null })
        {
            return VolatilityRegime.InsufficientHistory;
        }

        var value = percentile.Value.Value;
        remembered = remembered switch
        {
            VolatilityRegime.High when value > options.HighVolatilityExit => VolatilityRegime.High,
            VolatilityRegime.High when value <= options.LowVolatilityEnter => VolatilityRegime.Low,
            VolatilityRegime.High => VolatilityRegime.Normal,
            VolatilityRegime.Low when value < options.LowVolatilityExit => VolatilityRegime.Low,
            VolatilityRegime.Low when value >= options.HighVolatilityEnter => VolatilityRegime.High,
            VolatilityRegime.Low => VolatilityRegime.Normal,
            _ when value >= options.HighVolatilityEnter => VolatilityRegime.High,
            _ when value <= options.LowVolatilityEnter => VolatilityRegime.Low,
            _ => VolatilityRegime.Normal,
        };

        return remembered.Value;
    }
}
