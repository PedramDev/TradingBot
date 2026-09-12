using TradingBot.Domain;

namespace TradingBot.Analysis;

public static class SpikeDisplacementAnalyzer
{
    public static SpikeDisplacementResult Analyze(
        IReadOnlyList<Candle> candles,
        SpikeDisplacementOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(candles);
        options ??= new SpikeDisplacementOptions();
        var features = CandleFeatureCalculator.Calculate(candles, options.FeatureOptions);
        if (candles.Count == 0)
        {
            return CreateResult(options, [], [], []);
        }

        var structureEvents = SwingStructureAnalyzer.Analyze(candles, options.SwingOptions).Events;
        var gapEvents = GapImbalanceAnalyzer.Analyze(
            candles,
            new GapImbalanceOptions(options.FeatureOptions)).Events;
        var spikes = new List<SpikeObservation>();
        var displacements = new List<DisplacementSnapshot>();
        var events = new List<DisplacementLifecycleEvent>();
        long candidateId = 0;

        for (var index = 0; index < candles.Count; index++)
        {
            var source = candles[index];
            var feature = features.Points[index];
            var direction = DirectionOf(source);
            var bodyRange = Divide(feature.Body, feature.Range);
            var closeLocation = DirectionalCloseLocation(source, direction, feature.Range);
            if (direction is null ||
                !Meets(feature.RangeAtr, options.MinimumRangeAtr) ||
                !Meets(feature.BodyAtr, options.MinimumBodyAtr) ||
                !Meets(bodyRange, options.MinimumBodyRange) ||
                !Meets(closeLocation, options.MinimumDirectionalCloseLocation))
            {
                continue;
            }

            var spike = new SpikeObservation(
                source,
                direction.Value,
                feature.RangeAtr,
                feature.BodyAtr,
                bodyRange,
                closeLocation);
            spikes.Add(spike);

            var speed = CalculateSpeed(candles, index, direction.Value, feature.Atr, options.SpeedLookbackBars);
            if (!Meets(speed, options.MinimumSpeedAtr) ||
                !BreaksPriorRange(candles, index, direction.Value, options.BreakoutLookbackBars))
            {
                continue;
            }

            var candidate = new DisplacementCandidate(
                ++candidateId,
                spike,
                speed,
                feature.Atr.Value!.Value,
                Math.Min(source.Open, source.Close) + (feature.Body / 2m),
                HasStructureEvent(structureEvents, source, direction.Value, StructureEventKind.Bos),
                HasStructureEvent(structureEvents, source, direction.Value, StructureEventKind.Choch),
                HasGap(gapEvents, source, direction.Value));
            events.Add(new DisplacementLifecycleEvent(
                candidate,
                DisplacementEventKind.Created,
                DisplacementLifecycleState.Pending,
                source,
                false));

            var state = DisplacementLifecycleState.Pending;
            var exhaustion = false;
            DateTimeOffset? terminalAt = null;
            var finalIndex = index + options.FollowThroughHorizonBars;
            for (var lifecycleIndex = index + 1;
                 lifecycleIndex < candles.Count && lifecycleIndex <= finalIndex;
                 lifecycleIndex++)
            {
                var trigger = candles[lifecycleIndex];
                if (Confirms(candidate, trigger, options.MinimumFollowThroughAtr))
                {
                    state = DisplacementLifecycleState.Confirmed;
                    terminalAt = trigger.CloseTimeUtc;
                    events.Add(new DisplacementLifecycleEvent(
                        candidate,
                        DisplacementEventKind.Confirmed,
                        state,
                        trigger,
                        false));
                    break;
                }

                if (lifecycleIndex == finalIndex)
                {
                    state = DisplacementLifecycleState.Failed;
                    terminalAt = trigger.CloseTimeUtc;
                    exhaustion = IsExhaustion(candidate, trigger.Close);
                    events.Add(new DisplacementLifecycleEvent(
                        candidate,
                        DisplacementEventKind.Failed,
                        state,
                        trigger,
                        exhaustion));
                }
            }

            displacements.Add(new DisplacementSnapshot(candidate, state, exhaustion, terminalAt));
        }

        return CreateResult(options, spikes, displacements, events);
    }

    private static SpikeDirection? DirectionOf(Candle candle) => candle.Close.CompareTo(candle.Open) switch
    {
        > 0 => SpikeDirection.Bullish,
        < 0 => SpikeDirection.Bearish,
        _ => null,
    };

    private static FeatureValue DirectionalCloseLocation(
        Candle candle,
        SpikeDirection? direction,
        decimal range)
    {
        if (range == 0m)
        {
            return FeatureValue.ZeroDenominator;
        }

        return direction switch
        {
            SpikeDirection.Bullish => FeatureValue.FromValue((candle.Close - candle.Low) / range),
            SpikeDirection.Bearish => FeatureValue.FromValue((candle.High - candle.Close) / range),
            _ => FeatureValue.FromValue(0m),
        };
    }

    private static FeatureValue Divide(decimal numerator, decimal denominator) => denominator == 0m
        ? FeatureValue.ZeroDenominator
        : FeatureValue.FromValue(numerator / denominator);

    private static bool Meets(FeatureValue value, decimal threshold) =>
        value is { Status: FeatureValueStatus.Available, Value: not null } && value.Value >= threshold;

    private static FeatureValue CalculateSpeed(
        IReadOnlyList<Candle> candles,
        int index,
        SpikeDirection direction,
        FeatureValue atr,
        int lookback)
    {
        if (index < lookback)
        {
            return FeatureValue.InsufficientHistory;
        }

        if (atr.Status != FeatureValueStatus.Available)
        {
            return FeatureValue.InsufficientHistory;
        }

        if (atr.Value == 0m)
        {
            return FeatureValue.ZeroDenominator;
        }

        var distance = direction == SpikeDirection.Bullish
            ? candles[index].Close - candles[index - lookback].Close
            : candles[index - lookback].Close - candles[index].Close;
        return FeatureValue.FromValue(distance / atr.Value!.Value);
    }

    private static bool BreaksPriorRange(
        IReadOnlyList<Candle> candles,
        int index,
        SpikeDirection direction,
        int lookback)
    {
        if (index < lookback)
        {
            return false;
        }

        for (var priorIndex = index - lookback; priorIndex < index; priorIndex++)
        {
            if (direction == SpikeDirection.Bullish
                    ? candles[index].Close <= candles[priorIndex].High
                    : candles[index].Close >= candles[priorIndex].Low)
            {
                return false;
            }
        }

        return true;
    }

    private static bool HasStructureEvent(
        IEnumerable<StructureEvent> structureEvents,
        Candle source,
        SpikeDirection direction,
        StructureEventKind kind) => structureEvents.Any(value =>
            value.Trigger == source &&
            value.Kind == kind &&
            DirectionMatches(direction, value.Direction));

    private static bool HasGap(
        IEnumerable<GapLifecycleEvent> gapEvents,
        Candle source,
        SpikeDirection direction) => gapEvents.Any(value =>
            value.Kind == GapEventKind.Created &&
            value.Gap.Third == source &&
            ((direction == SpikeDirection.Bullish && value.Gap.Direction == GapDirection.Bullish) ||
             (direction == SpikeDirection.Bearish && value.Gap.Direction == GapDirection.Bearish)));

    private static bool DirectionMatches(SpikeDirection direction, StructureDirection structureDirection) =>
        (direction == SpikeDirection.Bullish && structureDirection == StructureDirection.Bullish) ||
        (direction == SpikeDirection.Bearish && structureDirection == StructureDirection.Bearish);

    private static bool Confirms(
        DisplacementCandidate candidate,
        Candle later,
        decimal minimumFollowThroughAtr)
    {
        var distance = candidate.Direction == SpikeDirection.Bullish
            ? later.Close - candidate.Source.Close
            : candidate.Source.Close - later.Close;
        return distance >= 0m && distance / candidate.SourceAtr >= minimumFollowThroughAtr;
    }

    private static bool IsExhaustion(DisplacementCandidate candidate, decimal finalClose) =>
        candidate.Direction == SpikeDirection.Bullish
            ? finalClose < candidate.SourceBodyMidpoint
            : finalClose > candidate.SourceBodyMidpoint;

    private static SpikeDisplacementResult CreateResult(
        SpikeDisplacementOptions options,
        IEnumerable<SpikeObservation> spikes,
        IEnumerable<DisplacementSnapshot> displacements,
        IEnumerable<DisplacementLifecycleEvent> events) => new(
            options,
            Array.AsReadOnly(spikes.ToArray()),
            Array.AsReadOnly(displacements.ToArray()),
            Array.AsReadOnly(events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Candidate.CandidateId)
                .ThenBy(value => value.Kind)
                .ToArray()));
}
