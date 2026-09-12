using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class GapImbalanceAnalyzer
{
    public static GapImbalanceResult Analyze(
        IReadOnlyList<Candle> candles,
        GapImbalanceOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new GapImbalanceOptions();
        var features = CandleFeatureCalculator.Calculate(candles, options.FeatureOptions);
        var gaps = new List<GapSnapshot>();
        var events = new List<GapLifecycleEvent>();
        long gapId = 0;

        for (var index = 2; index < candles.Count; index++)
        {
            var first = candles[index - 2];
            var third = candles[index];
            GapDirection direction;
            decimal lowerBound;
            decimal upperBound;

            if (third.Low > first.High)
            {
                direction = GapDirection.Bullish;
                lowerBound = first.High;
                upperBound = third.Low;
            }
            else if (third.High < first.Low)
            {
                direction = GapDirection.Bearish;
                lowerBound = third.High;
                upperBound = first.Low;
            }
            else
            {
                continue;
            }

            var sizeAtr = NormalizeSize(upperBound - lowerBound, features.Points[index].Atr);
            if (options.MinimumSizeAtr > 0m &&
                (sizeAtr.Status != FeatureValueStatus.Available ||
                 sizeAtr.Value < options.MinimumSizeAtr))
            {
                continue;
            }

            var gap = new PriceGap(
                ++gapId,
                direction,
                first,
                candles[index - 1],
                third,
                lowerBound,
                upperBound,
                sizeAtr);
            events.Add(new GapLifecycleEvent(
                gap,
                GapEventKind.Created,
                GapLifecycleState.Untouched,
                third,
                0m));

            var state = GapLifecycleState.Untouched;
            var fillFraction = 0m;
            DateTimeOffset? invalidatedAtUtc = null;
            for (var lifecycleIndex = index + 1; lifecycleIndex < candles.Count; lifecycleIndex++)
            {
                var candle = candles[lifecycleIndex];
                var observedFill = CalculateFillFraction(gap, candle);
                if (observedFill > fillFraction)
                {
                    fillFraction = observedFill;
                    state = StateFromFill(fillFraction);
                    events.Add(new GapLifecycleEvent(
                        gap,
                        GapEventKind.FillIncreased,
                        state,
                        candle,
                        fillFraction));
                }

                if (IsInvalidated(gap, candle.Close))
                {
                    state = GapLifecycleState.Invalidated;
                    invalidatedAtUtc = candle.CloseTimeUtc;
                    events.Add(new GapLifecycleEvent(
                        gap,
                        GapEventKind.Invalidated,
                        state,
                        candle,
                        fillFraction));
                    break;
                }

                if (state == GapLifecycleState.FullyFilled)
                {
                    break;
                }
            }

            gaps.Add(new GapSnapshot(gap, state, fillFraction, invalidatedAtUtc));
        }

        return new GapImbalanceResult(
            options,
            Array.AsReadOnly(gaps.ToArray()),
            Array.AsReadOnly(events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Gap.GapId)
                .ThenBy(value => value.Kind)
                .ToArray()));
    }

    private static FeatureValue NormalizeSize(decimal size, FeatureValue atr)
    {
        if (atr.Status != FeatureValueStatus.Available)
        {
            return FeatureValue.InsufficientHistory;
        }

        if (atr.Value == 0m)
        {
            return FeatureValue.ZeroDenominator;
        }

        return FeatureValue.FromValue(size / atr.Value!.Value);
    }

    private static decimal CalculateFillFraction(PriceGap gap, Candle candle)
    {
        var depth = gap.Direction == GapDirection.Bullish
            ? gap.UpperBound - candle.Low
            : candle.High - gap.LowerBound;
        return Math.Clamp(depth, 0m, gap.Size) / gap.Size;
    }

    private static GapLifecycleState StateFromFill(decimal fillFraction) => fillFraction switch
    {
        0m => GapLifecycleState.Untouched,
        < 0.5m => GapLifecycleState.PartiallyFilled,
        < 1m => GapLifecycleState.HalfFilled,
        _ => GapLifecycleState.FullyFilled,
    };

    private static bool IsInvalidated(PriceGap gap, decimal close) =>
        gap.Direction == GapDirection.Bullish
            ? close < gap.LowerBound
            : close > gap.UpperBound;
}
