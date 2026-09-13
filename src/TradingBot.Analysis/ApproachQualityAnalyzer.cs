using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class ApproachQualityAnalyzer
{
    public static ApproachQualityResult Analyze(
        IReadOnlyList<Candle> candles,
        ApproachQualityOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new ApproachQualityOptions();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);
        return AnalyzeCore(candles, freshness, options);
    }

    public static ApproachQualityResult Analyze(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        ApproachQualityOptions options)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(freshness);
        ArgumentNullException.ThrowIfNull(options);
        AnalysisProvenanceValidator.ValidateFreshness(
            candles,
            freshness,
            options.SupplyDemandOptions,
            nameof(freshness));
        return AnalyzeCore(candles, freshness, options);
    }

    private static ApproachQualityResult AnalyzeCore(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        ApproachQualityOptions options)
    {
        var features = CandleFeatureCalculator.Calculate(
            candles,
            options.SupplyDemandOptions.FeatureOptions);
        var touches = freshness.Events
            .Where(value => value.Kind is
                ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested)
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Zone.ZoneId)
            .ThenBy(value => value.TouchOrdinal)
            .ToArray();
        var observations = new List<ApproachQualityObservation>(touches.Length);

        foreach (var touch in touches)
        {
            var touchIndex = FindCandleIndex(candles, touch.AvailableAtUtc);
            var confirmationIndex = FindCandleIndex(candles, touch.Zone.ConfirmedAtUtc);
            var windowStart = touchIndex - options.LookbackBars;
            if (windowStart <= confirmationIndex)
            {
                observations.Add(Insufficient(touch));
                continue;
            }

            var window = candles
                .Skip(windowStart)
                .Take(options.LookbackBars)
                .ToArray();
            var readOnlyWindow = Array.AsReadOnly(window);
            var referenceAtr = features.Points[touchIndex - 1].Atr;
            var first = window[0];
            var last = window[^1];
            var netMovement = touch.Zone.Type == SupplyDemandZoneType.Demand
                ? first.Open - last.Close
                : last.Close - first.Open;
            var distanceToZone = touch.Zone.Type == SupplyDemandZoneType.Demand
                ? last.Close - touch.Zone.UpperBound
                : touch.Zone.LowerBound - last.Close;
            var netMovementAtr = Normalize(netMovement, referenceAtr);
            var averageSpeed = netMovementAtr.Status == FeatureValueStatus.Available
                ? FeatureValue.FromValue(netMovementAtr.Value!.Value / options.LookbackBars)
                : netMovementAtr;
            var directionalCount = window.Count(candle =>
                touch.Zone.Type == SupplyDemandZoneType.Demand
                    ? candle.Close < candle.Open
                    : candle.Close > candle.Open);
            var directionalFraction = FeatureValue.FromValue(
                (decimal)directionalCount / options.LookbackBars);
            var averageRangeAtr = AverageRangeAtr(features, windowStart, touchIndex);
            var firstRange = first.High - first.Low;
            var lastRange = last.High - last.Low;
            var rangeChange = firstRange == 0m
                ? FeatureValue.ZeroDenominator
                : FeatureValue.FromValue(lastRange / firstRange);
            var contraction = CalculateContraction(window);

            observations.Add(new ApproachQualityObservation(
                touch,
                readOnlyWindow,
                last.CloseTimeUtc,
                netMovementAtr,
                averageSpeed,
                directionalFraction,
                averageRangeAtr,
                rangeChange,
                contraction,
                Normalize(distanceToZone, referenceAtr)));
        }

        return new ApproachQualityResult(
            options,
            freshness,
            Array.AsReadOnly(observations.ToArray()));
    }

    private static ApproachQualityObservation Insufficient(ZoneFreshnessEvent touch) => new(
        touch,
        Array.AsReadOnly(Array.Empty<Candle>()),
        null,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory,
        FeatureValue.InsufficientHistory);

    private static int FindCandleIndex(IReadOnlyList<Candle> candles, DateTimeOffset closeTimeUtc)
    {
        for (var index = 0; index < candles.Count; index++)
        {
            if (candles[index].CloseTimeUtc == closeTimeUtc)
            {
                return index;
            }
        }

        throw new InvalidOperationException("P4 provenance must belong to the input candle stream.");
    }

    private static FeatureValue Normalize(decimal numerator, FeatureValue atr)
    {
        if (atr.Status == FeatureValueStatus.InsufficientHistory)
        {
            return FeatureValue.InsufficientHistory;
        }

        if (atr.Status == FeatureValueStatus.ZeroDenominator || atr.Value == 0m)
        {
            return FeatureValue.ZeroDenominator;
        }

        return atr.Value is null
            ? FeatureValue.ZeroDenominator
            : FeatureValue.FromValue(numerator / atr.Value!.Value);
    }

    private static FeatureValue AverageRangeAtr(
        CandleFeatureSeries features,
        int start,
        int endExclusive)
    {
        var sum = 0m;
        for (var index = start; index < endExclusive; index++)
        {
            var value = features.Points[index].RangeAtr;
            if (value.Status == FeatureValueStatus.InsufficientHistory)
            {
                return FeatureValue.InsufficientHistory;
            }

            if (value.Status == FeatureValueStatus.ZeroDenominator)
            {
                return FeatureValue.ZeroDenominator;
            }

            sum += value.Value!.Value;
        }

        return FeatureValue.FromValue(sum / (endExclusive - start));
    }

    private static FeatureValue CalculateContraction(IReadOnlyList<Candle> window)
    {
        if (window.Count < 2)
        {
            return FeatureValue.InsufficientHistory;
        }

        var contractions = 0;
        for (var index = 1; index < window.Count; index++)
        {
            if (window[index].High - window[index].Low <
                window[index - 1].High - window[index - 1].Low)
            {
                contractions++;
            }
        }

        return FeatureValue.FromValue((decimal)contractions / (window.Count - 1));
    }
}
