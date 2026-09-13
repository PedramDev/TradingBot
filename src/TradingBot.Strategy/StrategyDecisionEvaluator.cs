using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

public static class StrategyDecisionEvaluator
{
    public static StrategyDecisionResult Evaluate(
        SetupDetectionResult setups,
        ZoneFreshnessResult freshness,
        ZoneReactionResult reactions,
        ApproachQualityResult approaches,
        MultiTimeframeContextResult context,
        DecisionScoringOptions options,
        DateTimeOffset decisionTimestamp)
    {
        ArgumentNullException.ThrowIfNull(setups);
        ArgumentNullException.ThrowIfNull(freshness);
        ArgumentNullException.ThrowIfNull(reactions);
        ArgumentNullException.ThrowIfNull(approaches);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);
        if (decisionTimestamp.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Decision timestamp must have UTC offset zero.", nameof(decisionTimestamp));
        }

        ValidateSharedProvenance(
            setups,
            freshness,
            reactions,
            approaches,
            context,
            options,
            decisionTimestamp);

        var triggered = setups.Events
            .Where(value =>
                value.Kind == SetupEventKind.Triggered &&
                value.State == SetupState.Triggered &&
                value.AvailableAtUtc == decisionTimestamp)
            .OrderBy(value => value.Setup.SetupId.Value, StringComparer.Ordinal)
            .ToArray();
        if (triggered.Select(value => value.Setup.SetupId).Distinct().Count() != triggered.Length)
        {
            throw new ArgumentException("A setup may have only one Triggered event at the decision timestamp.", nameof(setups));
        }

        var decisions = triggered
            .Select(trigger => EvaluateOne(
                setups,
                trigger,
                freshness,
                reactions,
                approaches,
                context,
                options,
                decisionTimestamp))
            .ToArray();
        var ranked = ApplyRanks(decisions);
        return new StrategyDecisionResult(
            options,
            decisionTimestamp,
            Array.AsReadOnly(ranked));
    }

    private static StrategyDecision EvaluateOne(
        SetupDetectionResult setups,
        SetupLifecycleEvent trigger,
        ZoneFreshnessResult freshness,
        ZoneReactionResult reactions,
        ApproachQualityResult approaches,
        MultiTimeframeContextResult context,
        DecisionScoringOptions options,
        DateTimeOffset decisionTimestamp)
    {
        if (!ReferenceEquals(trigger.Evidence.Zone, trigger.Setup.Zone) ||
            trigger.Setup.Timeframe != setups.Options.Timeframe ||
            trigger.Evidence.SetupDetectionOptions != setups.Options ||
            trigger.Evidence.SupplyDemandOptions != setups.SupplyDemandOptions)
        {
            throw new ArgumentException(
                "P12 Triggered setup, zone, timeframe, and effective option provenance must be coherent.",
                nameof(trigger));
        }

        var touch = trigger.Evidence.FreshnessEvent;
        if (touch is null ||
            touch.Kind != ZoneFreshnessEventKind.FirstTouch ||
            touch.TouchOrdinal != 1 ||
            !touch.IsFtb ||
            !freshness.Events.Any(value => ReferenceEquals(value, touch)) ||
            !ReferenceEquals(trigger.Setup.Zone, touch.Zone) ||
            trigger.AvailableAtUtc != touch.AvailableAtUtc ||
            trigger.Evidence.SourceCandle != touch.Trigger)
        {
            throw new ArgumentException("P12 Triggered evidence must reference the exact canonical P4 FirstTouch.", nameof(trigger));
        }

        var reaction = SingleMatching(
            reactions.TouchObservations,
            value => ReferenceEquals(value.Interaction.Touch, touch),
            "P9 must contain exactly one touch-time observation for the P12 trigger.");
        var approach = SingleMatching(
            approaches.Observations,
            value => ReferenceEquals(value.Touch, touch),
            "P10 must contain exactly one observation for the P12 trigger.");
        ValidateLogicalTouch(touch, reaction.Interaction.Touch, approach.Touch);
        ValidateReactionObservation(reaction, reactions.Options);

        var zoneEvidence = ZoneEvidence(trigger.Setup.Zone, options.ZoneMetric);
        var reactionEvidence = ReactionEvidence(reaction, options.ReactionMetric);
        var approachEvidence = ApproachEvidence(approach, options.ApproachMetric);
        var evidence = new DecisionAuditEvidence(
            trigger,
            reaction,
            approach,
            context,
            zoneEvidence,
            reactionEvidence,
            approachEvidence,
            reactions.Options,
            approaches.Options,
            freshness.SupplyDemand.Options,
            options);
        var gates = new List<DecisionGateResult>();
        var contextReason = ContextFailure(context.Relationship, trigger.Setup.Direction);
        gates.Add(new DecisionGateResult(
            DecisionGateKind.Context,
            contextReason is null,
            contextReason));
        if (contextReason is not null)
        {
            return CreateDecision(
                trigger,
                touch,
                StrategyDecisionType.NoTrade,
                gates,
                null,
                null,
                null,
                null,
                [contextReason.Value],
                evidence,
                options,
                decisionTimestamp);
        }

        var reasons = new List<StrategyReasonCode>();
        AddEvidenceGate(
            gates,
            DecisionGateKind.ReactionEvidence,
            reactionEvidence,
            StrategyReasonCode.P13ReactionMissing,
            reasons);
        AddEvidenceGate(
            gates,
            DecisionGateKind.ApproachEvidence,
            approachEvidence,
            StrategyReasonCode.P13ApproachMissing,
            reasons);
        AddEvidenceGate(
            gates,
            DecisionGateKind.ZoneEvidence,
            zoneEvidence,
            StrategyReasonCode.P13ScoreComponentMissing,
            reasons);
        if (reasons.Count != 0)
        {
            return CreateDecision(
                trigger,
                touch,
                StrategyDecisionType.NoTrade,
                gates,
                null,
                null,
                null,
                null,
                reasons,
                evidence,
                options,
                decisionTimestamp);
        }

        var zoneScore = options.ZoneMapping.Map(zoneEvidence.Value!.Value);
        var reactionScore = options.ReactionMapping.Map(reactionEvidence.Value!.Value);
        var approachScore = options.ApproachMapping.Map(approachEvidence.Value!.Value);
        var total = checked(
            (zoneScore * options.ZoneWeight +
             reactionScore * options.ReactionWeight +
             approachScore * options.ApproachWeight) / 100m);
        var accepted = total >= options.MinimumAcceptanceScore;
        gates.Add(new DecisionGateResult(
            DecisionGateKind.ScoreThreshold,
            accepted,
            accepted ? null : StrategyReasonCode.P13ScoreBelowThreshold));
        var decision = accepted
            ? trigger.Setup.Direction == SetupDirection.Buy
                ? StrategyDecisionType.Buy
                : StrategyDecisionType.Sell
            : StrategyDecisionType.NoTrade;
        return CreateDecision(
            trigger,
            touch,
            decision,
            gates,
            zoneScore,
            reactionScore,
            approachScore,
            total,
            [accepted ? StrategyReasonCode.P13Accepted : StrategyReasonCode.P13ScoreBelowThreshold],
            evidence,
            options,
            decisionTimestamp);
    }

    private static StrategyDecision CreateDecision(
        SetupLifecycleEvent trigger,
        ZoneFreshnessEvent touch,
        StrategyDecisionType decision,
        IReadOnlyList<DecisionGateResult> gates,
        decimal? zoneScore,
        decimal? reactionScore,
        decimal? approachScore,
        decimal? totalScore,
        IReadOnlyList<StrategyReasonCode> reasons,
        DecisionAuditEvidence evidence,
        DecisionScoringOptions options,
        DateTimeOffset decisionTimestamp) => new(
            CanonicalDecisionIdentity.DecisionId(
                trigger.Setup.SetupId,
                decisionTimestamp,
                options.ConfigurationFingerprint,
                evidence),
            trigger.Setup.SetupId,
            trigger.Setup.Direction,
            touch.Trigger.Instrument,
            touch.Trigger.Provider,
            touch.Trigger.SourceVersion,
            options.EntryTimeframe,
            decisionTimestamp,
            decision,
            Array.AsReadOnly(gates.ToArray()),
            zoneScore,
            reactionScore,
            approachScore,
            totalScore,
            options.MinimumAcceptanceScore,
            Array.AsReadOnly(reasons.OrderBy(value => value).ToArray()),
            null,
            evidence,
            options);

    private static void AddEvidenceGate(
        ICollection<DecisionGateResult> gates,
        DecisionGateKind kind,
        ScoringMetricEvidence evidence,
        StrategyReasonCode failureReason,
        ICollection<StrategyReasonCode> reasons)
    {
        var passed = evidence.Status == ScoringEvidenceStatus.Available;
        gates.Add(new DecisionGateResult(kind, passed, passed ? null : failureReason));
        if (!passed)
        {
            reasons.Add(failureReason);
        }
    }

    private static StrategyReasonCode? ContextFailure(
        MultiTimeframeRelationship relationship,
        SetupDirection direction) => relationship switch
        {
            MultiTimeframeRelationship.AlignedBullish when direction == SetupDirection.Buy => null,
            MultiTimeframeRelationship.AlignedBearish when direction == SetupDirection.Sell => null,
            MultiTimeframeRelationship.AlignedBullish or MultiTimeframeRelationship.AlignedBearish =>
                StrategyReasonCode.P13ContextOpposed,
            MultiTimeframeRelationship.Mixed => StrategyReasonCode.P13ContextConflict,
            MultiTimeframeRelationship.Neutral => StrategyReasonCode.P13ContextNeutral,
            MultiTimeframeRelationship.InsufficientData => StrategyReasonCode.P13ContextMissing,
            _ => throw new ArgumentOutOfRangeException(nameof(relationship)),
        };

    private static ScoringMetricEvidence ZoneEvidence(
        SupplyDemandZone zone,
        ZoneMetricSelector selector)
    {
        var value = selector switch
        {
            ZoneMetricSelector.DepartureBodyAtr => zone.DepartureQuality.BodyAtr,
            ZoneMetricSelector.DepartureRangeAtr => zone.DepartureQuality.RangeAtr,
            ZoneMetricSelector.DepartureCloseBeyondBaseAtr => zone.DepartureQuality.CloseBeyondBaseAtr,
            ZoneMetricSelector.ZoneWidthAtr => zone.ZoneWidthAtr,
            _ => throw new ArgumentOutOfRangeException(nameof(selector)),
        };
        return Available(ScoreFamily.Zone, selector.ToString(), value);
    }

    private static ScoringMetricEvidence ReactionEvidence(
        ZoneReactionTouchObservation observation,
        ReactionMetricSelector selector) => selector switch
        {
            ReactionMetricSelector.DirectionalWickRange => FromFeature(
                ScoreFamily.Reaction,
                selector.ToString(),
                observation.DirectionalWickRange),
            ReactionMetricSelector.DirectionalCloseLocation => FromFeature(
                ScoreFamily.Reaction,
                selector.ToString(),
                observation.DirectionalCloseLocation),
            ReactionMetricSelector.PenetrationFraction => FromZoneMetric(
                ScoreFamily.Reaction,
                selector.ToString(),
                observation.PenetrationFraction),
            ReactionMetricSelector.InsideCloseStreak => Available(
                ScoreFamily.Reaction,
                selector.ToString(),
                observation.InsideCloseStreak),
            _ => throw new ArgumentOutOfRangeException(nameof(selector)),
        };

    private static ScoringMetricEvidence ApproachEvidence(
        ApproachQualityObservation observation,
        ApproachMetricSelector selector) => FromFeature(
            ScoreFamily.Approach,
            selector.ToString(),
            selector switch
            {
                ApproachMetricSelector.NetMovementAtr => observation.NetMovementAtr,
                ApproachMetricSelector.AverageSpeedAtrPerBar => observation.AverageSpeedAtrPerBar,
                ApproachMetricSelector.DirectionalBarFraction => observation.DirectionalBarFraction,
                ApproachMetricSelector.AverageRangeAtr => observation.AverageRangeAtr,
                ApproachMetricSelector.RangeChangeRatio => observation.RangeChangeRatio,
                ApproachMetricSelector.RangeContractionFraction => observation.RangeContractionFraction,
                ApproachMetricSelector.DistanceToZoneAtr => observation.DistanceToZoneAtr,
                _ => throw new ArgumentOutOfRangeException(nameof(selector)),
            });

    private static ScoringMetricEvidence FromFeature(
        ScoreFamily family,
        string metric,
        FeatureValue value) => value.Status switch
        {
            FeatureValueStatus.Available => Available(family, metric, value.Value!.Value),
            FeatureValueStatus.InsufficientHistory => Unavailable(
                family, metric, ScoringEvidenceStatus.InsufficientHistory, value.Status.ToString()),
            FeatureValueStatus.ZeroDenominator => Unavailable(
                family, metric, ScoringEvidenceStatus.ZeroDenominator, value.Status.ToString()),
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };

    private static ScoringMetricEvidence FromZoneMetric(
        ScoreFamily family,
        string metric,
        ZoneMetric value) => value.Status switch
        {
            ZoneMetricStatus.Available => Available(family, metric, value.Value!.Value),
            ZoneMetricStatus.ZeroDenominator => Unavailable(
                family, metric, ScoringEvidenceStatus.ZeroDenominator, value.Status.ToString()),
            ZoneMetricStatus.NotObserved => Unavailable(
                family, metric, ScoringEvidenceStatus.NotObserved, value.Status.ToString()),
            _ => throw new ArgumentOutOfRangeException(nameof(value)),
        };

    private static ScoringMetricEvidence Available(
        ScoreFamily family,
        string metric,
        decimal value) => new(
            family,
            metric,
            ScoringEvidenceStatus.Available,
            value,
            ScoringEvidenceStatus.Available.ToString());

    private static ScoringMetricEvidence Unavailable(
        ScoreFamily family,
        string metric,
        ScoringEvidenceStatus status,
        string upstreamStatus) => new(family, metric, status, null, upstreamStatus);

    private static T SingleMatching<T>(
        IEnumerable<T> values,
        Func<T, bool> predicate,
        string message)
    {
        var matches = values.Where(predicate).ToArray();
        return matches.Length == 1
            ? matches[0]
            : throw new ArgumentException(message);
    }

    private static void ValidateLogicalTouch(
        ZoneFreshnessEvent expected,
        ZoneFreshnessEvent reaction,
        ZoneFreshnessEvent approach)
    {
        if (reaction != expected || approach != expected)
        {
            throw new ArgumentException("P9/P10 touch provenance must logically equal the P12/P4 FirstTouch.");
        }
    }

    private static void ValidateReactionObservation(
        ZoneReactionTouchObservation observation,
        ZoneReactionOptions resultOptions)
    {
        if (observation.Options is null ||
            !ZoneReactionOptionsEqual(observation.Options, resultOptions) ||
            observation.InsideCloseStreak is < 0 or > 1 ||
            !Enum.IsDefined(observation.Classification))
        {
            throw new ArgumentException("P9 touch-time observation provenance is inconsistent.");
        }

        var touch = observation.Interaction.Touch;
        var candle = touch.Trigger;
        var zone = touch.Zone;
        var range = candle.High - candle.Low;
        var expectedWick = range == 0m
            ? FeatureValue.ZeroDenominator
            : FeatureValue.FromValue(
                (zone.Type == SupplyDemandZoneType.Demand
                    ? Math.Min(candle.Open, candle.Close) - candle.Low
                    : candle.High - Math.Max(candle.Open, candle.Close)) / range);
        var expectedCloseLocation = range == 0m
            ? FeatureValue.ZeroDenominator
            : FeatureValue.FromValue(
                (zone.Type == SupplyDemandZoneType.Demand
                    ? candle.Close - candle.Low
                    : candle.High - candle.Close) / range);
        var expectedStreak = candle.Close >= zone.LowerBound && candle.Close <= zone.UpperBound
            ? 1
            : 0;
        var closesBack = zone.Type == SupplyDemandZoneType.Demand
            ? candle.Close > zone.UpperBound
            : candle.Close < zone.LowerBound;
        var rejects = closesBack &&
                      Meets(expectedWick, resultOptions.MinimumRejectionWickRange) &&
                      Meets(expectedCloseLocation, resultOptions.MinimumRejectionCloseLocation) &&
                      touch.PenetrationFraction is
                      {
                          Status: ZoneMetricStatus.Available,
                          Value: not null,
                      } penetration &&
                      penetration.Value >= resultOptions.MinimumRejectionPenetrationFraction;
        var expectedClassification = rejects
            ? ZoneReactionState.Rejected
            : expectedStreak >= resultOptions.AcceptanceConsecutiveCloses
                ? ZoneReactionState.Accepted
                : ZoneReactionState.Pending;

        if (observation.DirectionalWickRange != expectedWick ||
            observation.DirectionalCloseLocation != expectedCloseLocation ||
            observation.InsideCloseStreak != expectedStreak ||
            observation.Classification != expectedClassification)
        {
            throw new ArgumentException("P9 touch-time observation does not match its authoritative touch.");
        }
    }

    private static bool Meets(FeatureValue value, decimal threshold) =>
        value is { Status: FeatureValueStatus.Available, Value: not null } &&
        value.Value >= threshold;

    private static bool ZoneReactionOptionsEqual(
        ZoneReactionOptions left,
        ZoneReactionOptions right) =>
        SupplyDemandOptionsEqual(left.SupplyDemandOptions, right.SupplyDemandOptions) &&
        left.MinimumRejectionWickRange == right.MinimumRejectionWickRange &&
        left.MinimumRejectionCloseLocation == right.MinimumRejectionCloseLocation &&
        left.MinimumRejectionPenetrationFraction == right.MinimumRejectionPenetrationFraction &&
        left.AcceptanceConsecutiveCloses == right.AcceptanceConsecutiveCloses;

    private static void ValidateSharedProvenance(
        SetupDetectionResult setups,
        ZoneFreshnessResult freshness,
        ZoneReactionResult reactions,
        ApproachQualityResult approaches,
        MultiTimeframeContextResult context,
        DecisionScoringOptions options,
        DateTimeOffset decisionTimestamp)
    {
        if (!ReferenceEquals(reactions.Freshness, freshness) ||
            !ReferenceEquals(approaches.Freshness, freshness))
        {
            throw new ArgumentException("P9 and P10 must originate from the exact supplied P4 result.");
        }

        if (!SupplyDemandOptionsEqual(setups.SupplyDemandOptions, freshness.SupplyDemand.Options) ||
            !SupplyDemandOptionsEqual(reactions.Options.SupplyDemandOptions, freshness.SupplyDemand.Options) ||
            !SupplyDemandOptionsEqual(approaches.Options.SupplyDemandOptions, freshness.SupplyDemand.Options))
        {
            throw new ArgumentException("The complete effective P1/P3 option graph must match across inputs.");
        }

        if (context.SourceIdentity is null)
        {
            throw new ArgumentException("P13 requires P11 context built with an explicit source manifest.", nameof(context));
        }

        if (context.AsOfUtc != decisionTimestamp)
        {
            throw new ArgumentException("P11 context must be reconstructed exactly at DecisionTimestamp.", nameof(context));
        }

        if (!context.Options.Timeframes.Contains(options.EntryTimeframe) ||
            context.Slices.Count(value => value.Timeframe == options.EntryTimeframe) != 1 ||
            context.Slices.Any(value => value.SourceIdentity != context.SourceIdentity))
        {
            throw new ArgumentException("P11 must contain the manifested configured entry timeframe.", nameof(context));
        }

        var source = freshness.SupplyDemand.SourceCandles;
        if (source.Count != 0)
        {
            var first = source[0];
            if (context.SourceIdentity.Instrument != first.Instrument ||
                context.SourceIdentity.Provider != first.Provider ||
                !string.Equals(
                    context.SourceIdentity.SourceVersion,
                    first.SourceVersion,
                    StringComparison.Ordinal) ||
                options.EntryTimeframe != setups.Options.Timeframe)
            {
                throw new ArgumentException("P11 and P12/P4 source identity or entry timeframe do not match.");
            }
        }
    }

    private static bool SupplyDemandOptionsEqual(
        SupplyDemandOptions left,
        SupplyDemandOptions right) =>
        left.MaximumBaseCandles == right.MaximumBaseCandles &&
        left.BaseMaxRangeAtr == right.BaseMaxRangeAtr &&
        left.BaseMaxBodyRange == right.BaseMaxBodyRange &&
        left.LegMinBodyAtr == right.LegMinBodyAtr &&
        left.FeatureOptions.AtrPeriod == right.FeatureOptions.AtrPeriod &&
        left.FeatureOptions.AtrPercentileLookback == right.FeatureOptions.AtrPercentileLookback;

    internal static StrategyDecision[] ApplyRanks(IReadOnlyList<StrategyDecision> decisions)
    {
        var rankedById = new Dictionary<DecisionId, StrategyDecision>();
        var acceptedGroups = decisions
            .Where(value => value.Decision is StrategyDecisionType.Buy or StrategyDecisionType.Sell)
            .GroupBy(value => new
            {
                value.Instrument,
                value.Provider,
                value.SourceVersion,
                value.EntryTimeframe,
                value.DecisionTimestamp,
                value.ConfigurationFingerprint,
            });
        foreach (var group in acceptedGroups)
        {
            var ordered = group
                .OrderByDescending(value => value.TotalScore)
                .ThenByDescending(value => value.ZoneScore)
                .ThenByDescending(value => value.ReactionScore)
                .ThenByDescending(value => value.ApproachScore)
                .ThenBy(value => value.SetupId.Value, StringComparer.Ordinal)
                .ToArray();
            for (var index = 0; index < ordered.Length; index++)
            {
                rankedById.Add(ordered[index].DecisionId, ordered[index].WithRank(index + 1));
            }
        }

        return decisions
            .Select(value => rankedById.GetValueOrDefault(value.DecisionId, value))
            .OrderBy(value => value.Instrument.Venue, StringComparer.Ordinal)
            .ThenBy(value => value.Instrument.Symbol, StringComparer.Ordinal)
            .ThenBy(value => value.EntryTimeframe.Minutes)
            .ThenBy(value => value.DecisionTimestamp)
            .ThenBy(value => value.Rank ?? int.MaxValue)
            .ThenBy(value => value.SetupId.Value, StringComparer.Ordinal)
            .ToArray();
    }
}
