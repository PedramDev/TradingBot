using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class SupplyDemandZoneAnalyzer
{
    public static SupplyDemandResult Analyze(
        IReadOnlyList<Candle> candles,
        SupplyDemandOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new SupplyDemandOptions();

        var featureSeries = CandleFeatureCalculator.Calculate(candles, options.FeatureOptions);
        if (candles.Count == 0)
        {
            return CreateResult(candles, options, [], [], [], []);
        }

        var zones = DetectZones(candles, featureSeries.Points, options);
        var lifecycleEvents = new List<ZoneLifecycleEvent>();
        var mergeSnapshots = new List<ZoneMergeSnapshot>();
        var nestedRelationships = new List<NestedZoneRelationship>();
        var activeZones = new List<SupplyDemandZone>();
        var zonesByConfirmation = zones
            .GroupBy(zone => zone.ConfirmedAtUtc)
            .ToDictionary(group => group.Key, group => group.ToArray());
        long mergeId = 0;

        foreach (var candle in candles)
        {
            var invalidatedZones = activeZones
                .Where(zone =>
                    candle.CloseTimeUtc > zone.ConfirmedAtUtc &&
                    IsInvalidated(zone, candle.Close))
                .OrderBy(zone => zone.ZoneId)
                .ToArray();

            foreach (var zone in invalidatedZones)
            {
                lifecycleEvents.Add(new ZoneLifecycleEvent(
                    zone,
                    ZoneLifecycleState.Invalidated,
                    candle,
                    ZoneInvalidationReason.CloseBeyondDistal));
                activeZones.Remove(zone);
            }

            if (!zonesByConfirmation.TryGetValue(candle.CloseTimeUtc, out var confirmedZones))
            {
                continue;
            }

            foreach (var zone in confirmedZones)
            {
                lifecycleEvents.Add(new ZoneLifecycleEvent(
                    zone,
                    ZoneLifecycleState.Active,
                    zone.Departure,
                    null));

                AddNestedRelationships(zone, activeZones, nestedRelationships);
                activeZones.Add(zone);

                var component = FindOverlapComponent(zone, activeZones);
                if (component.Count >= 2)
                {
                    mergeSnapshots.Add(new ZoneMergeSnapshot(
                        ++mergeId,
                        zone.Type,
                        Array.AsReadOnly(component.Select(member => member.ZoneId).Order().ToArray()),
                        component.Min(member => member.LowerBound),
                        component.Max(member => member.UpperBound),
                        zone.ConfirmedAtUtc));
                }
            }
        }

        return CreateResult(
            candles,
            options,
            zones,
            lifecycleEvents,
            mergeSnapshots,
            nestedRelationships);
    }

    private static List<SupplyDemandZone> DetectZones(
        IReadOnlyList<Candle> candles,
        IReadOnlyList<CandleFeaturePoint> features,
        SupplyDemandOptions options)
    {
        var isBase = features.Select(point => IsBase(point, options)).ToArray();
        var zones = new List<SupplyDemandZone>();
        var index = 0;

        while (index < candles.Count)
        {
            if (!isBase[index])
            {
                index++;
                continue;
            }

            var baseStart = index;
            while (index < candles.Count && isBase[index])
            {
                index++;
            }

            var baseEndExclusive = index;
            var baseCount = baseEndExclusive - baseStart;
            var arrivalIndex = baseStart - 1;
            var departureIndex = baseEndExclusive;
            if (baseCount > options.MaximumBaseCandles ||
                arrivalIndex < 0 ||
                departureIndex >= candles.Count)
            {
                continue;
            }

            var arrivalDirection = GetLegDirection(
                candles[arrivalIndex],
                features[arrivalIndex],
                options.LegMinBodyAtr);
            var departureDirection = GetLegDirection(
                candles[departureIndex],
                features[departureIndex],
                options.LegMinBodyAtr);
            if (arrivalDirection is null || departureDirection is null)
            {
                continue;
            }

            var baseCandles = candles.Skip(baseStart).Take(baseCount).ToArray();
            var baseHigh = baseCandles.Max(candle => candle.High);
            var baseLow = baseCandles.Min(candle => candle.Low);
            var departure = candles[departureIndex];
            if (departureDirection == LegDirection.Rally && departure.Close <= baseHigh ||
                departureDirection == LegDirection.Drop && departure.Close >= baseLow)
            {
                continue;
            }

            var type = departureDirection == LegDirection.Rally
                ? SupplyDemandZoneType.Demand
                : SupplyDemandZoneType.Supply;
            var pattern = GetPattern(arrivalDirection.Value, departureDirection.Value);
            var proximal = type == SupplyDemandZoneType.Demand
                ? baseCandles.Max(candle => Math.Max(candle.Open, candle.Close))
                : baseCandles.Min(candle => Math.Min(candle.Open, candle.Close));
            var distal = type == SupplyDemandZoneType.Demand ? baseLow : baseHigh;
            var departureAtr = features[departureIndex].Atr.Value!.Value;
            var closeBeyondBase = type == SupplyDemandZoneType.Demand
                ? departure.Close - baseHigh
                : baseLow - departure.Close;
            var lowerBound = Math.Min(proximal, distal);
            var upperBound = Math.Max(proximal, distal);

            zones.Add(new SupplyDemandZone(
                zones.Count + 1L,
                type,
                pattern,
                candles[arrivalIndex],
                Array.AsReadOnly(baseCandles),
                departure,
                proximal,
                distal,
                new DepartureQuality(
                    features[departureIndex].BodyAtr.Value!.Value,
                    features[departureIndex].RangeAtr.Value!.Value,
                    closeBeyondBase / departureAtr),
                (upperBound - lowerBound) / departureAtr));
        }

        return zones;
    }

    private static bool IsBase(CandleFeaturePoint point, SupplyDemandOptions options)
    {
        if (point.Atr is not { Status: FeatureValueStatus.Available, Value: > 0m } ||
            point.RangeAtr is not { Status: FeatureValueStatus.Available, Value: not null } ||
            point.Range <= 0m)
        {
            return false;
        }

        return point.RangeAtr.Value.Value <= options.BaseMaxRangeAtr &&
            point.Body / point.Range <= options.BaseMaxBodyRange;
    }

    private static LegDirection? GetLegDirection(
        Candle candle,
        CandleFeaturePoint point,
        decimal minimumBodyAtr)
    {
        if (point.BodyAtr is not { Status: FeatureValueStatus.Available, Value: not null } ||
            point.BodyAtr.Value.Value < minimumBodyAtr ||
            candle.Close == candle.Open)
        {
            return null;
        }

        return candle.Close > candle.Open ? LegDirection.Rally : LegDirection.Drop;
    }

    private static SupplyDemandPattern GetPattern(LegDirection arrival, LegDirection departure) =>
        (arrival, departure) switch
        {
            (LegDirection.Rally, LegDirection.Rally) => SupplyDemandPattern.Rbr,
            (LegDirection.Drop, LegDirection.Rally) => SupplyDemandPattern.Dbr,
            (LegDirection.Drop, LegDirection.Drop) => SupplyDemandPattern.Dbd,
            (LegDirection.Rally, LegDirection.Drop) => SupplyDemandPattern.Rbd,
            _ => throw new InvalidOperationException("Unsupported leg combination."),
        };

    private static bool IsInvalidated(SupplyDemandZone zone, decimal close) =>
        zone.Type == SupplyDemandZoneType.Demand
            ? close < zone.Distal
            : close > zone.Distal;

    private static void AddNestedRelationships(
        SupplyDemandZone newZone,
        IEnumerable<SupplyDemandZone> existingZones,
        ICollection<NestedZoneRelationship> relationships)
    {
        foreach (var existing in existingZones.Where(zone => zone.Type == newZone.Type))
        {
            if (ProperlyContains(existing, newZone))
            {
                relationships.Add(new NestedZoneRelationship(
                    existing.ZoneId,
                    newZone.ZoneId,
                    newZone.ConfirmedAtUtc));
            }
            else if (ProperlyContains(newZone, existing))
            {
                relationships.Add(new NestedZoneRelationship(
                    newZone.ZoneId,
                    existing.ZoneId,
                    newZone.ConfirmedAtUtc));
            }
        }
    }

    private static bool ProperlyContains(SupplyDemandZone outer, SupplyDemandZone inner) =>
        outer.LowerBound <= inner.LowerBound &&
        outer.UpperBound >= inner.UpperBound &&
        (outer.LowerBound < inner.LowerBound || outer.UpperBound > inner.UpperBound);

    private static List<SupplyDemandZone> FindOverlapComponent(
        SupplyDemandZone seed,
        IReadOnlyCollection<SupplyDemandZone> activeZones)
    {
        var eligible = activeZones.Where(zone => zone.Type == seed.Type).ToArray();
        var component = new List<SupplyDemandZone> { seed };
        var pending = new Queue<SupplyDemandZone>();
        pending.Enqueue(seed);

        while (pending.Count > 0)
        {
            var current = pending.Dequeue();
            foreach (var candidate in eligible)
            {
                if (component.Contains(candidate) || !Overlaps(current, candidate))
                {
                    continue;
                }

                component.Add(candidate);
                pending.Enqueue(candidate);
            }
        }

        return component;
    }

    private static bool Overlaps(SupplyDemandZone left, SupplyDemandZone right) =>
        left.LowerBound <= right.UpperBound && right.LowerBound <= left.UpperBound;

    private static SupplyDemandResult CreateResult(
        IReadOnlyList<Candle> sourceCandles,
        SupplyDemandOptions options,
        IEnumerable<SupplyDemandZone> zones,
        IEnumerable<ZoneLifecycleEvent> lifecycleEvents,
        IEnumerable<ZoneMergeSnapshot> mergeSnapshots,
        IEnumerable<NestedZoneRelationship> nestedRelationships) =>
        new(
            options,
            Array.AsReadOnly(sourceCandles.ToArray()),
            Array.AsReadOnly(zones.ToArray()),
            Array.AsReadOnly(lifecycleEvents.ToArray()),
            Array.AsReadOnly(mergeSnapshots.ToArray()),
            Array.AsReadOnly(nestedRelationships.ToArray()));
}
