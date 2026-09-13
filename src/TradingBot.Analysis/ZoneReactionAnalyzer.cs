using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class ZoneReactionAnalyzer
{
    public static ZoneReactionResult Analyze(
        IReadOnlyList<Candle> candles,
        ZoneReactionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new ZoneReactionOptions();
        var freshness = ZoneFreshnessAnalyzer.Analyze(candles, options.SupplyDemandOptions);
        return AnalyzeCore(candles, freshness, options);
    }

    public static ZoneReactionResult Analyze(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        ZoneReactionOptions options)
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

    private static ZoneReactionResult AnalyzeCore(
        IReadOnlyList<Candle> candles,
        ZoneFreshnessResult freshness,
        ZoneReactionOptions options)
    {
        var features = CandleFeatureCalculator.Calculate(
            candles,
            options.SupplyDemandOptions.FeatureOptions);
        var touchEvents = freshness.Events
            .Where(IsTouch)
            .OrderBy(value => value.AvailableAtUtc)
            .ThenBy(value => value.Zone.ZoneId)
            .ThenBy(value => value.TouchOrdinal)
            .ToArray();
        var reactions = new List<ZoneReactionSnapshot>(touchEvents.Length);
        var touchObservations = new List<ZoneReactionTouchObservation>(touchEvents.Length);
        var events = new List<ZoneReactionEvent>();

        for (var touchIndex = 0; touchIndex < touchEvents.Length; touchIndex++)
        {
            var touch = touchEvents[touchIndex];
            var interaction = new ZoneInteraction(touchIndex + 1L, touch);
            var sourceIndex = FindCandleIndex(candles, touch.AvailableAtUtc);
            var feature = features.Points[sourceIndex];
            var wickRange = touch.Zone.Type == SupplyDemandZoneType.Demand
                ? feature.LowerWickRange
                : feature.UpperWickRange;
            var closeLocation = DirectionalCloseLocation(touch.Zone, touch.Trigger);
            var touchStreak = IsInside(touch.Zone, touch.Trigger.Close) ? 1 : 0;
            var immediateClassification = IsRejection(interaction, wickRange, closeLocation, options)
                ? ZoneReactionState.Rejected
                : touchStreak >= options.AcceptanceConsecutiveCloses
                    ? ZoneReactionState.Accepted
                    : ZoneReactionState.Pending;
            touchObservations.Add(new ZoneReactionTouchObservation(
                options,
                interaction,
                wickRange,
                closeLocation,
                touchStreak,
                immediateClassification));
            events.Add(new ZoneReactionEvent(
                interaction,
                ZoneReactionEventKind.Created,
                ZoneReactionState.Pending,
                touch.Trigger,
                0));

            if (IsRejection(interaction, wickRange, closeLocation, options))
            {
                reactions.Add(new ZoneReactionSnapshot(
                    interaction,
                    ZoneReactionState.Rejected,
                    wickRange,
                    closeLocation,
                    0,
                    touch.AvailableAtUtc));
                events.Add(new ZoneReactionEvent(
                    interaction,
                    ZoneReactionEventKind.Rejected,
                    ZoneReactionState.Rejected,
                    touch.Trigger,
                    0));
                continue;
            }

            var state = ZoneReactionState.Pending;
            var streak = touchStreak;
            DateTimeOffset? terminalAt = null;
            if (streak >= options.AcceptanceConsecutiveCloses)
            {
                state = ZoneReactionState.Accepted;
                terminalAt = touch.AvailableAtUtc;
                events.Add(new ZoneReactionEvent(
                    interaction,
                    ZoneReactionEventKind.Accepted,
                    state,
                    touch.Trigger,
                    streak));
            }
            else
            {
                var nextTouchAt = FindNextTouchAt(touchEvents, touchIndex, touch.Zone.ZoneId);
                var invalidatedAt = freshness.Events
                    .Where(value =>
                        value.Zone.ZoneId == touch.Zone.ZoneId &&
                        value.Kind == ZoneFreshnessEventKind.Invalidated &&
                        value.AvailableAtUtc > touch.AvailableAtUtc)
                    .Select(value => (DateTimeOffset?)value.AvailableAtUtc)
                    .FirstOrDefault();

                for (var index = sourceIndex + 1; index < candles.Count; index++)
                {
                    var candle = candles[index];
                    if (invalidatedAt == candle.CloseTimeUtc)
                    {
                        state = ZoneReactionState.Invalidated;
                        terminalAt = candle.CloseTimeUtc;
                        events.Add(new ZoneReactionEvent(
                            interaction,
                            ZoneReactionEventKind.Invalidated,
                            state,
                            candle,
                            streak));
                        break;
                    }

                    if (nextTouchAt == candle.CloseTimeUtc)
                    {
                        state = ZoneReactionState.Inconclusive;
                        terminalAt = candle.CloseTimeUtc;
                        events.Add(new ZoneReactionEvent(
                            interaction,
                            ZoneReactionEventKind.Inconclusive,
                            state,
                            candle,
                            streak));
                        break;
                    }

                    streak = IsInside(touch.Zone, candle.Close) ? streak + 1 : 0;
                    if (streak < options.AcceptanceConsecutiveCloses)
                    {
                        continue;
                    }

                    state = ZoneReactionState.Accepted;
                    terminalAt = candle.CloseTimeUtc;
                    events.Add(new ZoneReactionEvent(
                        interaction,
                        ZoneReactionEventKind.Accepted,
                        state,
                        candle,
                        streak));
                    break;
                }
            }

            reactions.Add(new ZoneReactionSnapshot(
                interaction,
                state,
                wickRange,
                closeLocation,
                streak,
                terminalAt));
        }

        return new ZoneReactionResult(
            options,
            freshness,
            Array.AsReadOnly(touchObservations.ToArray()),
            Array.AsReadOnly(reactions.ToArray()),
            Array.AsReadOnly(events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Interaction.Zone.ZoneId)
                .ThenBy(value => value.Interaction.TouchOrdinal)
                .ThenBy(value => value.Kind)
                .ToArray()));
    }

    private static bool IsTouch(ZoneFreshnessEvent value) => value.Kind is
        ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested;

    private static int FindCandleIndex(IReadOnlyList<Candle> candles, DateTimeOffset closeTimeUtc)
    {
        for (var index = 0; index < candles.Count; index++)
        {
            if (candles[index].CloseTimeUtc == closeTimeUtc)
            {
                return index;
            }
        }

        throw new InvalidOperationException("A P4 touch must belong to the input candle stream.");
    }

    private static DateTimeOffset? FindNextTouchAt(
        IReadOnlyList<ZoneFreshnessEvent> touches,
        int currentIndex,
        long zoneId)
    {
        for (var index = currentIndex + 1; index < touches.Count; index++)
        {
            if (touches[index].Zone.ZoneId == zoneId)
            {
                return touches[index].AvailableAtUtc;
            }
        }

        return null;
    }

    private static FeatureValue DirectionalCloseLocation(SupplyDemandZone zone, Candle candle)
    {
        var range = candle.High - candle.Low;
        if (range == 0m)
        {
            return FeatureValue.ZeroDenominator;
        }

        var distance = zone.Type == SupplyDemandZoneType.Demand
            ? candle.Close - candle.Low
            : candle.High - candle.Close;
        return FeatureValue.FromValue(distance / range);
    }

    private static bool IsRejection(
        ZoneInteraction interaction,
        FeatureValue wickRange,
        FeatureValue closeLocation,
        ZoneReactionOptions options)
    {
        var closesBack = interaction.Zone.Type == SupplyDemandZoneType.Demand
            ? interaction.Trigger.Close > interaction.Zone.UpperBound
            : interaction.Trigger.Close < interaction.Zone.LowerBound;
        return closesBack &&
               Meets(wickRange, options.MinimumRejectionWickRange) &&
               Meets(closeLocation, options.MinimumRejectionCloseLocation) &&
               interaction.PenetrationFraction is
               {
                   Status: ZoneMetricStatus.Available,
                   Value: not null,
               } penetration &&
               penetration.Value >= options.MinimumRejectionPenetrationFraction;
    }

    private static bool Meets(FeatureValue value, decimal threshold) =>
        value is { Status: FeatureValueStatus.Available, Value: not null } &&
        value.Value >= threshold;

    private static bool IsInside(SupplyDemandZone zone, decimal close) =>
        close >= zone.LowerBound && close <= zone.UpperBound;
}
