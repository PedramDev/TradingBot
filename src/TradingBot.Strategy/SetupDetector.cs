using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

public static class SetupDetector
{
    public static SetupDetectionResult Detect(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        SetupDetectionOptions options,
        DateTimeOffset asOfUtc)
    {
        ArgumentNullException.ThrowIfNull(candles);
        ArgumentNullException.ThrowIfNull(freshness);
        ArgumentNullException.ThrowIfNull(options);
        if (asOfUtc.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("As-of timestamp must have UTC offset zero.", nameof(asOfUtc));
        }

        SetupSourceValidator.Validate(candles, freshness, options, asOfUtc);

        var setups = new List<SetupSnapshot>();
        var events = new List<SetupLifecycleEvent>();
        var setupIds = new HashSet<SetupId>();
        foreach (var zone in freshness.SupplyDemand.Zones
                     .Where(value => value.AvailableAtUtc <= asOfUtc))
        {
            var family = zone.Type == SupplyDemandZoneType.Demand
                ? SetupFamily.DemandFtb
                : SetupFamily.SupplyFtb;
            var direction = zone.Type == SupplyDemandZoneType.Demand
                ? SetupDirection.Buy
                : SetupDirection.Sell;
            var setup = new SetupCandidate(
                CanonicalSetupIdentity.SetupId(
                    zone,
                    freshness.SupplyDemand,
                    family,
                    direction,
                    options,
                    freshness.DefinitionVersion),
                family,
                direction,
                zone,
                options.Timeframe,
                zone.ConfirmedAtUtc);
            if (!setupIds.Add(setup.SetupId))
            {
                throw new ArgumentException(
                    "Canonical P3 zones produced a duplicate natural setup identity.",
                    nameof(freshness));
            }
            var createdEvidence = new SetupEvidence(
                zone,
                null,
                zone.Departure,
                zone.AvailableAtUtc,
                freshness.SupplyDemand,
                options);
            var watchingEvidence = new SetupEvidence(
                zone,
                null,
                zone.Departure,
                zone.AvailableAtUtc,
                freshness.SupplyDemand,
                options);
            events.Add(new SetupLifecycleEvent(
                setup,
                SetupEventKind.Created,
                SetupState.Created,
                createdEvidence));
            events.Add(new SetupLifecycleEvent(
                setup,
                SetupEventKind.Watching,
                SetupState.Watching,
                watchingEvidence));
            var laterCandles = candles
                .Where(value =>
                    value.CloseTimeUtc > zone.ConfirmedAtUtc &&
                    value.CloseTimeUtc <= asOfUtc)
                .OrderBy(value => value.CloseTimeUtc)
                .ToArray();
            var expiryCandle = laterCandles.Length >= options.MaxWatchingBars
                ? laterCandles[options.MaxWatchingBars - 1]
                : null;
            var terminalEvent = freshness.Events
                .Where(value =>
                    value.Zone.ZoneId == zone.ZoneId &&
                    value.Kind is (ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Invalidated) &&
                    value.AvailableAtUtc <= asOfUtc)
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Kind)
                .FirstOrDefault();
            if (terminalEvent is not null &&
                (expiryCandle is null || terminalEvent.AvailableAtUtc <= expiryCandle.CloseTimeUtc))
            {
                var terminalState = terminalEvent.Kind == ZoneFreshnessEventKind.FirstTouch
                    ? SetupState.Triggered
                    : SetupState.Rejected;
                var eventKind = terminalEvent.Kind == ZoneFreshnessEventKind.FirstTouch
                    ? SetupEventKind.Triggered
                    : SetupEventKind.Rejected;
                var terminalEvidence = new SetupEvidence(
                    zone,
                    terminalEvent,
                    terminalEvent.Trigger,
                    terminalEvent.AvailableAtUtc,
                    freshness.SupplyDemand,
                    options);
                events.Add(new SetupLifecycleEvent(
                    setup,
                    eventKind,
                    terminalState,
                    terminalEvidence));
                setups.Add(new SetupSnapshot(
                    setup,
                    terminalState,
                    CountLaterClosedCandles(candles, zone.ConfirmedAtUtc, terminalEvent.AvailableAtUtc),
                    terminalEvent.AvailableAtUtc));
                continue;
            }

            if (expiryCandle is not null)
            {
                var expiryEvidence = new SetupEvidence(
                    zone,
                    null,
                    expiryCandle,
                    expiryCandle.CloseTimeUtc,
                    freshness.SupplyDemand,
                    options);
                events.Add(new SetupLifecycleEvent(
                    setup,
                    SetupEventKind.Expired,
                    SetupState.Expired,
                    expiryEvidence));
                setups.Add(new SetupSnapshot(
                    setup,
                    SetupState.Expired,
                    options.MaxWatchingBars,
                    expiryCandle.CloseTimeUtc));
                continue;
            }

            setups.Add(new SetupSnapshot(setup, SetupState.Watching, laterCandles.Length, null));
        }

        return new SetupDetectionResult(
            options,
            freshness.SupplyDemand.Options,
            Array.AsReadOnly(setups
                .OrderBy(value => value.Setup.SetupId.Value, StringComparer.Ordinal)
                .ToArray()),
            Array.AsReadOnly(events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Setup.SetupId.Value, StringComparer.Ordinal)
                .ThenBy(value => value.Kind)
                .ToArray()));
    }

    private static int CountLaterClosedCandles(
        IReadOnlyList<Candle> candles,
        DateTimeOffset confirmationUtc,
        DateTimeOffset throughUtc) =>
        candles.Count(value =>
            value.CloseTimeUtc > confirmationUtc &&
            value.CloseTimeUtc <= throughUtc);
}
