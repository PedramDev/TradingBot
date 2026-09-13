using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

internal static class SetupSourceValidator
{
    public static void Validate(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        SetupDetectionOptions options,
        DateTimeOffset asOfUtc)
    {
        if (!HasIdenticalCanonicalSource(candles, freshness.SupplyDemand.SourceCandles))
        {
            throw new ArgumentException(
                "P3/P4 source candles must be logically identical to the supplied canonical stream.",
                nameof(freshness));
        }

        if (candles.Count == 0)
        {
            if (freshness.SupplyDemand.Zones.Count != 0 ||
                freshness.SupplyDemand.LifecycleEvents.Count != 0 ||
                freshness.Zones.Count != 0 ||
                freshness.Events.Count != 0)
            {
                throw new ArgumentException(
                    "An empty candle stream requires an empty canonical P3/P4 result.",
                    nameof(freshness));
            }

            return;
        }

        ValidateCandleStream(candles, options);
        var first = candles[0];
        var candleSet = candles.ToHashSet();
        var zonesById = ValidateVisibleZones(freshness, options, asOfUtc, first, candleSet);
        var p3Events = ValidateVisibleP3Events(freshness, asOfUtc, first, options, candleSet, zonesById);
        var p4Events = ValidateVisibleP4Events(freshness, asOfUtc, first, options, candleSet, zonesById);

        foreach (var zone in zonesById.Values)
        {
            ValidateVisibleLifecycle(zone, p3Events, p4Events);
        }

        if (asOfUtc >= candles[^1].CloseTimeUtc)
        {
            ValidateFinalSummaries(candles, freshness, zonesById, p4Events);
        }
    }

    private static void ValidateCandleStream(
        IReadOnlyList<Candle> candles,
        SetupDetectionOptions options)
    {
        var first = candles[0];
        for (var index = 0; index < candles.Count; index++)
        {
            var candle = candles[index];
            if (candle.Timeframe != options.Timeframe ||
                candle.Instrument != first.Instrument ||
                candle.Provider != first.Provider ||
                !string.Equals(candle.SourceVersion, first.SourceVersion, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Canonical candles must share configured timeframe, instrument, provider, and source version.",
                    nameof(candles));
            }

            if (index > 0 && candles[index - 1].CloseTimeUtc != candle.OpenTimeUtc)
            {
                throw new ArgumentException(
                    "Canonical candles must be strictly ordered and contiguous.",
                    nameof(candles));
            }
        }
    }

    private static Dictionary<long, SupplyDemandZone> ValidateVisibleZones(
        ZoneFreshnessResult freshness,
        SetupDetectionOptions options,
        DateTimeOffset asOfUtc,
        Candle first,
        IReadOnlySet<Candle> candleSet)
    {
        var zonesById = new Dictionary<long, SupplyDemandZone>();
        foreach (var zone in freshness.SupplyDemand.Zones.Where(value => value.AvailableAtUtc <= asOfUtc))
        {
            if (!Enum.IsDefined(zone.Type) ||
                !Enum.IsDefined(zone.Pattern) ||
                !zonesById.TryAdd(zone.ZoneId, zone) ||
                !BelongsToStream(zone.Arrival, first, options.Timeframe, candleSet) ||
                !BelongsToStream(zone.Departure, first, options.Timeframe, candleSet) ||
                zone.BaseCandles.Count == 0 ||
                zone.BaseCandles.Any(value => !BelongsToStream(value, first, options.Timeframe, candleSet)))
            {
                throw new ArgumentException(
                    "P3 zone provenance must belong to the canonical candle stream.",
                    nameof(freshness));
            }
        }

        return zonesById;
    }

    private static IReadOnlyList<ZoneLifecycleEvent> ValidateVisibleP3Events(
        ZoneFreshnessResult freshness,
        DateTimeOffset asOfUtc,
        Candle first,
        SetupDetectionOptions options,
        IReadOnlySet<Candle> candleSet,
        IReadOnlyDictionary<long, SupplyDemandZone> zonesById)
    {
        var visible = freshness.SupplyDemand.LifecycleEvents
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .ToArray();
        foreach (var lifecycleEvent in visible)
        {
            if (!zonesById.TryGetValue(lifecycleEvent.Zone.ZoneId, out var zone) ||
                !ReferenceEquals(zone, lifecycleEvent.Zone) ||
                !BelongsToStream(lifecycleEvent.Trigger, first, options.Timeframe, candleSet) ||
                !Enum.IsDefined(lifecycleEvent.State) ||
                (lifecycleEvent.State == ZoneLifecycleState.Active &&
                    (lifecycleEvent.Trigger != zone.Departure || lifecycleEvent.InvalidationReason is not null)) ||
                (lifecycleEvent.State == ZoneLifecycleState.Invalidated &&
                    (lifecycleEvent.AvailableAtUtc <= zone.ConfirmedAtUtc ||
                     lifecycleEvent.InvalidationReason != ZoneInvalidationReason.CloseBeyondDistal)))
            {
                throw new ArgumentException("P3 lifecycle provenance is not canonical.", nameof(freshness));
            }
        }

        return visible;
    }

    private static IReadOnlyList<ZoneFreshnessEvent> ValidateVisibleP4Events(
        ZoneFreshnessResult freshness,
        DateTimeOffset asOfUtc,
        Candle first,
        SetupDetectionOptions options,
        IReadOnlySet<Candle> candleSet,
        IReadOnlyDictionary<long, SupplyDemandZone> zonesById)
    {
        var visible = freshness.Events
            .Where(value => value.AvailableAtUtc <= asOfUtc)
            .ToArray();
        var identities = new HashSet<(long ZoneId, ZoneFreshnessEventKind Kind, DateTimeOffset AvailableAtUtc)>();
        foreach (var freshnessEvent in visible)
        {
            if (!zonesById.TryGetValue(freshnessEvent.Zone.ZoneId, out var zone) ||
                !ReferenceEquals(zone, freshnessEvent.Zone) ||
                !BelongsToStream(freshnessEvent.Trigger, first, options.Timeframe, candleSet) ||
                !identities.Add((zone.ZoneId, freshnessEvent.Kind, freshnessEvent.AvailableAtUtc)))
            {
                throw new ArgumentException("P4 event provenance or identity is not canonical.", nameof(freshness));
            }

            ValidateFreshnessEvent(freshnessEvent);
        }

        return visible;
    }

    private static void ValidateVisibleLifecycle(
        SupplyDemandZone zone,
        IReadOnlyList<ZoneLifecycleEvent> p3Events,
        IReadOnlyList<ZoneFreshnessEvent> p4Events)
    {
        var zoneP3Events = p3Events
            .Where(value => ReferenceEquals(value.Zone, zone))
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.State)
            .ToArray();
        var zoneP4Events = p4Events
            .Where(value => ReferenceEquals(value.Zone, zone))
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Kind)
            .ToArray();
        var touches = zoneP4Events
            .Where(value => value.Kind is ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested)
            .ToArray();
        var p3Invalidations = zoneP3Events
            .Where(value => value.State == ZoneLifecycleState.Invalidated)
            .ToArray();
        var p4Invalidations = zoneP4Events
            .Where(value => value.Kind == ZoneFreshnessEventKind.Invalidated)
            .ToArray();
        var terminalAtUtc = p4Invalidations.Length == 1
            ? p4Invalidations[0].AvailableAtUtc
            : (DateTimeOffset?)null;

        if (zoneP3Events.Count(value => value.State == ZoneLifecycleState.Active) != 1 ||
            p3Invalidations.Length > 1 ||
            zoneP4Events.Count(value => value.Kind == ZoneFreshnessEventKind.Activated) != 1 ||
            zoneP4Events.Count(value => value.Kind == ZoneFreshnessEventKind.FirstTouch) > 1 ||
            p4Invalidations.Length > 1 ||
            p3Invalidations.Length != p4Invalidations.Length ||
            (p3Invalidations.Length == 1 &&
                (p3Invalidations[0].AvailableAtUtc != p4Invalidations[0].AvailableAtUtc ||
                 p3Invalidations[0].Trigger != p4Invalidations[0].Trigger)) ||
            zoneP4Events.Any(left =>
                left.Kind == ZoneFreshnessEventKind.FirstTouch &&
                zoneP4Events.Any(right =>
                    right.Kind == ZoneFreshnessEventKind.Invalidated &&
                    right.AvailableAtUtc == left.AvailableAtUtc)) ||
            touches.Where((value, index) => value.TouchOrdinal != index + 1).Any() ||
            (terminalAtUtc is not null &&
                zoneP4Events.Any(value => value.AvailableAtUtc > terminalAtUtc.Value)) ||
            (p3Invalidations.Length == 1 &&
                zoneP3Events.Any(value => value.AvailableAtUtc > p3Invalidations[0].AvailableAtUtc)))
        {
            throw new ArgumentException("P3/P4 lifecycle is incoherent for setup detection.");
        }
    }

    private static void ValidateFinalSummaries(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        IReadOnlyDictionary<long, SupplyDemandZone> zonesById,
        IReadOnlyList<ZoneFreshnessEvent> p4Events)
    {
        if (freshness.Zones.Count != zonesById.Count ||
            freshness.Zones.Any(value =>
                !zonesById.TryGetValue(value.Zone.ZoneId, out var zone) ||
                !ReferenceEquals(zone, value.Zone)))
        {
            throw new ArgumentException("P4 summaries must map one-to-one to canonical P3 zones.", nameof(freshness));
        }

        foreach (var zone in zonesById.Values)
        {
            var zoneEvents = p4Events.Where(value => ReferenceEquals(value.Zone, zone)).ToArray();
            var summary = freshness.Zones.Single(value => ReferenceEquals(value.Zone, zone));
            var touches = zoneEvents
                .Where(value => value.Kind is ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested)
                .OrderBy(value => value.AvailableAtUtc)
                .ToArray();
            var invalidation = zoneEvents.SingleOrDefault(value => value.Kind == ZoneFreshnessEventKind.Invalidated);
            var expectedState = invalidation is not null
                ? ZoneFreshnessState.Invalidated
                : touches.LastOrDefault()?.State ?? ZoneFreshnessState.Active;
            var expectedAge = invalidation?.AgeBars ??
                candles.Count(value => value.CloseTimeUtc > zone.ConfirmedAtUtc);
            var expectedInvalidatedAt = invalidation?.AvailableAtUtc;
            if (summary.State != expectedState ||
                summary.TouchCount != touches.Length ||
                summary.IsFresh != (touches.Length == 0) ||
                summary.AgeBars != expectedAge ||
                summary.InvalidatedAtUtc != expectedInvalidatedAt ||
                summary.MaxPenetrationFraction != MaximumPenetration(touches))
            {
                throw new ArgumentException("P4 summary contradicts its canonical event lifecycle.", nameof(freshness));
            }
        }
    }

    private static ZoneMetric MaximumPenetration(IReadOnlyList<ZoneFreshnessEvent> touches)
    {
        var maximum = ZoneMetric.NotObserved;
        foreach (var touch in touches)
        {
            var candidate = touch.PenetrationFraction;
            if (candidate.Status == ZoneMetricStatus.ZeroDenominator)
            {
                if (maximum.Status == ZoneMetricStatus.NotObserved)
                {
                    maximum = ZoneMetric.ZeroDenominator;
                }

                continue;
            }

            if (maximum.Status != ZoneMetricStatus.Available || candidate.Value > maximum.Value)
            {
                maximum = candidate;
            }
        }

        return maximum;
    }

    private static void ValidateFreshnessEvent(ZoneFreshnessEvent value)
    {
        var afterConfirmation = value.AvailableAtUtc > value.Zone.ConfirmedAtUtc;
        var coherent = value.Kind switch
        {
            ZoneFreshnessEventKind.Activated =>
                value.State == ZoneFreshnessState.Active &&
                value.Trigger == value.Zone.Departure &&
                value.AgeBars == 0 &&
                value.TouchOrdinal is null &&
                value.ContactMode is null &&
                value.PenetrationFraction.Status == ZoneMetricStatus.NotObserved &&
                !value.IsFtb,
            ZoneFreshnessEventKind.FirstTouch =>
                afterConfirmation &&
                value.State == ZoneFreshnessState.FirstTouch &&
                value.AgeBars > 0 &&
                value.TouchOrdinal == 1 &&
                value.ContactMode is not null &&
                value.PenetrationFraction.Status != ZoneMetricStatus.NotObserved &&
                value.IsFtb,
            ZoneFreshnessEventKind.Retested =>
                afterConfirmation &&
                value.State == ZoneFreshnessState.Retested &&
                value.AgeBars > 0 &&
                value.TouchOrdinal is >= 2 &&
                value.ContactMode is not null &&
                value.PenetrationFraction.Status != ZoneMetricStatus.NotObserved &&
                !value.IsFtb,
            ZoneFreshnessEventKind.GapThrough =>
                afterConfirmation &&
                value.AgeBars > 0 &&
                value.TouchOrdinal is null &&
                value.ContactMode is null &&
                value.PenetrationFraction.Status == ZoneMetricStatus.NotObserved &&
                !value.IsFtb,
            ZoneFreshnessEventKind.Invalidated =>
                afterConfirmation &&
                value.State == ZoneFreshnessState.Invalidated &&
                value.AgeBars > 0 &&
                value.TouchOrdinal is null &&
                value.ContactMode is null &&
                value.PenetrationFraction.Status == ZoneMetricStatus.NotObserved &&
                !value.IsFtb,
            _ => false,
        };

        if (!coherent)
        {
            throw new ArgumentException("P4 lifecycle event fields are incoherent.", nameof(value));
        }
    }

    private static bool BelongsToStream(
        Candle candle,
        Candle first,
        Timeframe timeframe,
        IReadOnlySet<Candle> candleSet) =>
        candle.Timeframe == timeframe &&
        candle.Instrument == first.Instrument &&
        candle.Provider == first.Provider &&
        string.Equals(candle.SourceVersion, first.SourceVersion, StringComparison.Ordinal) &&
        candleSet.Contains(candle);

    private static bool HasIdenticalCanonicalSource(
        IReadOnlyList<Candle> supplied,
        IReadOnlyList<Candle> retained)
    {
        if (supplied.Count != retained.Count)
        {
            return false;
        }

        for (var index = 0; index < supplied.Count; index++)
        {
            if (!AreLogicallyIdentical(supplied[index], retained[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool AreLogicallyIdentical(Candle left, Candle right) =>
        left.Instrument.Venue == right.Instrument.Venue &&
        left.Instrument.Symbol == right.Instrument.Symbol &&
        left.Instrument.BaseAsset == right.Instrument.BaseAsset &&
        left.Instrument.QuoteAsset == right.Instrument.QuoteAsset &&
        left.Instrument.InstrumentType == right.Instrument.InstrumentType &&
        left.Timeframe == right.Timeframe &&
        left.OpenTimeUtc == right.OpenTimeUtc &&
        left.CloseTimeUtc == right.CloseTimeUtc &&
        left.Open == right.Open &&
        left.High == right.High &&
        left.Low == right.Low &&
        left.Close == right.Close &&
        left.Volume == right.Volume &&
        left.Provider == right.Provider &&
        string.Equals(left.SourceVersion, right.SourceVersion, StringComparison.Ordinal);
}
