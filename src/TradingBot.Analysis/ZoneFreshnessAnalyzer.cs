using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class ZoneFreshnessAnalyzer
{
    public static ZoneFreshnessResult Analyze(
        IReadOnlyList<Candle> candles,
        SupplyDemandOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        var supplyDemand = SupplyDemandZoneAnalyzer.Analyze(candles, options);
        var summaries = new List<ZoneFreshnessSummary>();
        var events = new List<ZoneFreshnessEvent>();

        foreach (var zone in supplyDemand.Zones)
        {
            var confirmationIndex = FindCandleIndex(candles, zone.ConfirmedAtUtc);
            events.Add(new ZoneFreshnessEvent(
                zone,
                ZoneFreshnessEventKind.Activated,
                ZoneFreshnessState.Active,
                zone.Departure,
                0,
                null,
                null,
                ZoneMetric.NotObserved,
                false));

            var armed = true;
            var touchCount = 0;
            var state = ZoneFreshnessState.Active;
            var maxPenetration = ZoneMetric.NotObserved;
            DateTimeOffset? invalidatedAtUtc = null;
            var ageBars = Math.Max(0, candles.Count - 1 - confirmationIndex);
            for (var index = confirmationIndex + 1; index < candles.Count; index++)
            {
                var candle = candles[index];
                var gapThrough = armed &&
                    IsGapThrough(zone, candles[index - 1].Close, candle.Open);
                if (gapThrough)
                {
                    events.Add(new ZoneFreshnessEvent(
                        zone,
                        ZoneFreshnessEventKind.GapThrough,
                        state,
                        candle,
                        index - confirmationIndex,
                        null,
                        null,
                        ZoneMetric.NotObserved,
                        false));
                }

                if (IsInvalidated(zone, candle.Close))
                {
                    state = ZoneFreshnessState.Invalidated;
                    invalidatedAtUtc = candle.CloseTimeUtc;
                    ageBars = index - confirmationIndex;
                    events.Add(new ZoneFreshnessEvent(
                        zone,
                        ZoneFreshnessEventKind.Invalidated,
                        state,
                        candle,
                        ageBars,
                        null,
                        null,
                        ZoneMetric.NotObserved,
                        false));
                    break;
                }

                if (!armed)
                {
                    if (IsFavorableClose(zone, candle.Close))
                    {
                        armed = true;
                    }

                    continue;
                }

                if (gapThrough)
                {
                    armed = IsFavorableClose(zone, candle.Close);
                    continue;
                }

                if (!Intersects(candle.Low, candle.High, zone.LowerBound, zone.UpperBound))
                {
                    continue;
                }

                var contactMode = Intersects(
                    Math.Min(candle.Open, candle.Close),
                    Math.Max(candle.Open, candle.Close),
                    zone.LowerBound,
                    zone.UpperBound)
                    ? ZoneContactMode.Body
                    : ZoneContactMode.WickOnly;
                var penetration = CalculatePenetration(zone, candle);
                touchCount++;
                state = touchCount == 1
                    ? ZoneFreshnessState.FirstTouch
                    : ZoneFreshnessState.Retested;
                events.Add(new ZoneFreshnessEvent(
                    zone,
                    touchCount == 1
                        ? ZoneFreshnessEventKind.FirstTouch
                        : ZoneFreshnessEventKind.Retested,
                    state,
                    candle,
                    index - confirmationIndex,
                    touchCount,
                    contactMode,
                    penetration,
                    touchCount == 1));
                maxPenetration = Max(maxPenetration, penetration);
                armed = false;
            }

            summaries.Add(new ZoneFreshnessSummary(
                zone,
                state,
                touchCount,
                maxPenetration,
                touchCount == 0,
                ageBars,
                invalidatedAtUtc));
        }

        return new ZoneFreshnessResult(
            supplyDemand,
            Array.AsReadOnly(summaries.ToArray()),
            Array.AsReadOnly(events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Zone.ZoneId)
                .ThenBy(value => value.Kind)
                .ToArray()));
    }

    private static int FindCandleIndex(IReadOnlyList<Candle> candles, DateTimeOffset closeTimeUtc)
    {
        for (var index = 0; index < candles.Count; index++)
        {
            if (candles[index].CloseTimeUtc == closeTimeUtc)
            {
                return index;
            }
        }

        throw new InvalidOperationException("A zone confirmation candle must belong to the input stream.");
    }

    private static bool Intersects(
        decimal lowerA,
        decimal upperA,
        decimal lowerB,
        decimal upperB) =>
        upperA >= lowerB && lowerA <= upperB;

    private static bool IsFavorableClose(SupplyDemandZone zone, decimal close) =>
        zone.Type == SupplyDemandZoneType.Demand
            ? close > zone.UpperBound
            : close < zone.LowerBound;

    private static bool IsInvalidated(SupplyDemandZone zone, decimal close) =>
        zone.Type == SupplyDemandZoneType.Demand
            ? close < zone.Distal
            : close > zone.Distal;

    private static bool IsGapThrough(
        SupplyDemandZone zone,
        decimal previousClose,
        decimal currentOpen) =>
        zone.Type == SupplyDemandZoneType.Demand
            ? previousClose > zone.UpperBound && currentOpen < zone.LowerBound
            : previousClose < zone.LowerBound && currentOpen > zone.UpperBound;

    private static ZoneMetric Max(ZoneMetric current, ZoneMetric candidate)
    {
        if (candidate.Status == ZoneMetricStatus.ZeroDenominator)
        {
            return current.Status == ZoneMetricStatus.NotObserved
                ? ZoneMetric.ZeroDenominator
                : current;
        }

        if (current.Status != ZoneMetricStatus.Available || candidate.Value > current.Value)
        {
            return candidate;
        }

        return current;
    }

    private static ZoneMetric CalculatePenetration(SupplyDemandZone zone, Candle candle)
    {
        if (zone.Width == 0m)
        {
            return ZoneMetric.ZeroDenominator;
        }

        var depth = zone.Type == SupplyDemandZoneType.Demand
            ? zone.UpperBound - candle.Low
            : candle.High - zone.LowerBound;
        var clamped = Math.Clamp(depth, 0m, zone.Width);
        return ZoneMetric.FromValue(clamped / zone.Width);
    }
}
