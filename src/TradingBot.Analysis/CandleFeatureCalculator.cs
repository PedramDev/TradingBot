using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class CandleFeatureCalculator
{
    public static CandleFeatureSeries Calculate(
        IReadOnlyList<Candle> candles,
        CandleFeatureOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new CandleFeatureOptions();

        if (candles.Count == 0)
        {
            return new CandleFeatureSeries(options, Array.AsReadOnly(Array.Empty<CandleFeaturePoint>()));
        }

        ValidateSeries(candles);

        var points = new List<CandleFeaturePoint>(candles.Count);
        var priorAtrWindow = new Queue<decimal>(options.AtrPercentileLookback);
        decimal? atr = null;
        var seedMean = 0m;

        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            var range = candle.High - candle.Low;
            var body = Math.Abs(candle.Close - candle.Open);
            var upperWick = candle.High - Math.Max(candle.Open, candle.Close);
            var lowerWick = Math.Min(candle.Open, candle.Close) - candle.Low;
            var trueRange = index == 0
                ? range
                : CalculateTrueRange(candle, candles[index - 1].Close, range);

            FeatureValue atrValue;
            if (index < options.AtrPeriod)
            {
                seedMean += (trueRange - seedMean) / (index + 1);
            }

            if (index < options.AtrPeriod - 1)
            {
                atrValue = FeatureValue.InsufficientHistory;
            }
            else
            {
                atr = atr is null
                    ? seedMean
                    : atr.Value + ((trueRange - atr.Value) / options.AtrPeriod);
                atrValue = FeatureValue.FromValue(atr.Value);
            }

            var upperWickRange = DivideOrUnavailable(upperWick, range);
            var lowerWickRange = DivideOrUnavailable(lowerWick, range);
            var rangeAtr = NormalizeByAtr(range, atrValue);
            var bodyAtr = NormalizeByAtr(body, atrValue);
            var atrPercentile = CalculateAtrPercentile(
                atrValue,
                priorAtrWindow,
                options.AtrPercentileLookback);

            if (atrValue.Status == FeatureValueStatus.Available)
            {
                priorAtrWindow.Enqueue(atrValue.Value!.Value);
                if (priorAtrWindow.Count > options.AtrPercentileLookback)
                {
                    priorAtrWindow.Dequeue();
                }
            }

            points.Add(new CandleFeaturePoint(
                candle,
                range,
                body,
                upperWick,
                lowerWick,
                trueRange,
                atrValue,
                upperWickRange,
                lowerWickRange,
                rangeAtr,
                bodyAtr,
                atrPercentile));
        }

        return new CandleFeatureSeries(options, Array.AsReadOnly(points.ToArray()));
    }

    private static decimal CalculateTrueRange(Candle candle, decimal previousClose, decimal range) =>
        Math.Max(
            range,
            Math.Max(
                Math.Abs(candle.High - previousClose),
                Math.Abs(candle.Low - previousClose)));

    private static FeatureValue NormalizeByAtr(decimal numerator, FeatureValue atr)
    {
        if (atr.Status != FeatureValueStatus.Available)
        {
            return FeatureValue.InsufficientHistory;
        }

        return DivideOrUnavailable(numerator, atr.Value!.Value);
    }

    private static FeatureValue DivideOrUnavailable(decimal numerator, decimal denominator) =>
        denominator == 0m
            ? FeatureValue.ZeroDenominator
            : FeatureValue.FromValue(numerator / denominator);

    private static FeatureValue CalculateAtrPercentile(
        FeatureValue atr,
        IReadOnlyCollection<decimal> priorAtrWindow,
        int lookback)
    {
        if (atr.Status != FeatureValueStatus.Available || priorAtrWindow.Count < lookback)
        {
            return FeatureValue.InsufficientHistory;
        }

        var currentAtr = atr.Value!.Value;
        var less = 0;
        var equal = 0;
        foreach (var priorAtr in priorAtrWindow)
        {
            if (priorAtr < currentAtr)
            {
                less++;
            }
            else if (priorAtr == currentAtr)
            {
                equal++;
            }
        }

        return FeatureValue.FromValue((less + (0.5m * equal)) / lookback);
    }

    private static void ValidateSeries(IReadOnlyList<Candle> candles)
    {
        var first = candles[0] ??
            throw new ArgumentException("A candle series cannot contain null values.", nameof(candles));

        for (var index = 1; index < candles.Count; index++)
        {
            var previous = candles[index - 1];
            var current = candles[index] ??
                throw new ArgumentException("A candle series cannot contain null values.", nameof(candles));

            if (current.Instrument != first.Instrument ||
                current.Timeframe != first.Timeframe ||
                current.Provider != first.Provider)
            {
                throw new ArgumentException(
                    "Feature calculation requires one instrument, timeframe, and provider stream.",
                    nameof(candles));
            }

            if (current.OpenTimeUtc != previous.CloseTimeUtc)
            {
                throw new ArgumentException(
                    "Feature calculation requires strictly ordered, contiguous candles.",
                    nameof(candles));
            }
        }
    }
}
