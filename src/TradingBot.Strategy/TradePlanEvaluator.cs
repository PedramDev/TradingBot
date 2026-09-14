using TradingBot.Analysis;

namespace TradingBot.Strategy;

public static class TradePlanEvaluator
{
    public static TradePlanEvaluationResult Evaluate(
        StrategyDecision decision,
        TradePlanOptions options,
        TradePlanSizingInput sizingInput)
    {
        ArgumentNullException.ThrowIfNull(decision);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(sizingInput);

        if (decision.DecisionTimestamp.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Plan timestamp must have UTC offset zero.", nameof(decision));
        }

        if (!Enum.IsDefined(decision.Decision) ||
            !Enum.IsDefined(decision.SetupDirection))
        {
            throw new ArgumentOutOfRangeException(nameof(decision));
        }

        if (!string.Equals(
                options.ConfigurationFingerprint,
                CanonicalTradePlanIdentity.ConfigurationFingerprint(options),
                StringComparison.Ordinal) ||
            !string.Equals(
                sizingInput.InputFingerprint,
                CanonicalTradePlanIdentity.SizingInputFingerprint(sizingInput),
                StringComparison.Ordinal))
        {
            throw new ArgumentException("P14 fingerprints must match their effective values.");
        }

        var canonicalDecisionId = CanonicalDecisionIdentity.DecisionId(
            decision.SetupId,
            decision.DecisionTimestamp,
            decision.ConfigurationFingerprint,
            decision.Evidence);
        if (decision.DecisionId != canonicalDecisionId)
        {
            throw new ArgumentException(
                "P13 DecisionId must match its retained canonical audit evidence.",
                nameof(decision));
        }

        var trigger = decision.Evidence.Trigger;
        var retainedTouch = trigger.Evidence.FreshnessEvent;
        if (trigger.Kind != SetupEventKind.Triggered ||
            trigger.State != SetupState.Triggered ||
            retainedTouch is null ||
            retainedTouch.Kind != ZoneFreshnessEventKind.FirstTouch ||
            retainedTouch.TouchOrdinal != 1 ||
            !retainedTouch.IsFtb ||
            !ReferenceEquals(trigger.Evidence.Zone, trigger.Setup.Zone) ||
            !ReferenceEquals(retainedTouch.Zone, trigger.Setup.Zone) ||
            !ReferenceEquals(trigger.Evidence.SourceCandle, retainedTouch.Trigger) ||
            decision.DecisionTimestamp != trigger.AvailableAtUtc ||
            decision.DecisionTimestamp != trigger.Evidence.AvailableAtUtc ||
            decision.DecisionTimestamp != retainedTouch.AvailableAtUtc ||
            decision.DecisionTimestamp != retainedTouch.Trigger.CloseTimeUtc ||
            decision.Evidence.Reaction.AvailableAtUtc != decision.DecisionTimestamp ||
            decision.Evidence.Approach.AvailableAtUtc != decision.DecisionTimestamp ||
            trigger.Setup.CreatedAtUtc > decision.DecisionTimestamp ||
            trigger.Setup.Zone.AvailableAtUtc > decision.DecisionTimestamp ||
            decision.Evidence.Approach.WindowAvailableAtUtc > decision.DecisionTimestamp ||
            decision.Evidence.Approach.Window.Any(
                value => value.CloseTimeUtc > decision.DecisionTimestamp) ||
            decision.Evidence.Context.AsOfUtc != decision.DecisionTimestamp ||
            HasFutureContextEvidence(decision.Evidence.Context, decision.DecisionTimestamp))
        {
            throw new ArgumentException(
                "P13 must retain one coherent P3/P4/P12 Triggered FirstTouch chain.",
                nameof(decision));
        }

        if (decision.SetupId != trigger.Setup.SetupId ||
            decision.SetupDirection != trigger.Setup.Direction ||
            decision.Decision == StrategyDecisionType.Buy &&
            decision.SetupDirection != SetupDirection.Buy ||
            decision.Decision == StrategyDecisionType.Sell &&
            decision.SetupDirection != SetupDirection.Sell ||
            !ReferenceEquals(decision.Evidence.Reaction.Interaction.Touch, retainedTouch) ||
            !ReferenceEquals(decision.Evidence.Approach.Touch, retainedTouch) ||
            !ReferenceEquals(decision.Evidence.Reaction.Interaction.Zone, trigger.Setup.Zone) ||
            !ReferenceEquals(decision.Evidence.Approach.Zone, trigger.Setup.Zone) ||
            !ReferenceEquals(decision.Options, decision.Evidence.Options) ||
            decision.EntryTimeframe != decision.Options.EntryTimeframe ||
            trigger.Evidence.SetupDetectionOptions.Timeframe != trigger.Setup.Timeframe ||
            trigger.Evidence.SupplyDemandOptions != decision.Evidence.SupplyDemandOptions ||
            decision.Evidence.Reaction.Options != decision.Evidence.ReactionOptions ||
            decision.Evidence.ReactionOptions.SupplyDemandOptions !=
                decision.Evidence.SupplyDemandOptions ||
            decision.Evidence.ApproachOptions.SupplyDemandOptions !=
                decision.Evidence.SupplyDemandOptions ||
            !string.Equals(
                decision.ConfigurationFingerprint,
                CanonicalDecisionIdentity.ConfigurationFingerprint(decision.Options),
                StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "P13 SetupId and direction must match its retained P12 setup.",
                nameof(decision));
        }

        var triggerCandle = retainedTouch.Trigger;
        if (decision.Instrument != triggerCandle.Instrument ||
            decision.Provider != triggerCandle.Provider ||
            !string.Equals(
                decision.SourceVersion,
                triggerCandle.SourceVersion,
                StringComparison.Ordinal) ||
            decision.EntryTimeframe != triggerCandle.Timeframe ||
            decision.EntryTimeframe != trigger.Setup.Timeframe)
        {
            throw new ArgumentException(
                "P13 source identity and timeframe must match the retained P4/P12 trigger.",
                nameof(decision));
        }

        var contextIdentity = decision.Evidence.Context.SourceIdentity;
        if (contextIdentity is null ||
            contextIdentity.Instrument != decision.Instrument ||
            contextIdentity.Provider != decision.Provider ||
            !string.Equals(
                contextIdentity.SourceVersion,
                decision.SourceVersion,
                StringComparison.Ordinal) ||
            decision.Evidence.Context.Slices.Any(
                value => value.SourceIdentity != contextIdentity))
        {
            throw new ArgumentException(
                "P13 manifested context must match the retained source identity.",
                nameof(decision));
        }

        var isCanonicalBuy = decision.SetupDirection == SetupDirection.Buy &&
            trigger.Setup.Family == SetupFamily.DemandFtb &&
            trigger.Setup.Zone.Type == SupplyDemandZoneType.Demand;
        var isCanonicalSell = decision.SetupDirection == SetupDirection.Sell &&
            trigger.Setup.Family == SetupFamily.SupplyFtb &&
            trigger.Setup.Zone.Type == SupplyDemandZoneType.Supply;
        if (!isCanonicalBuy && !isCanonicalSell)
        {
            throw new ArgumentException(
                "P13 direction, setup family, and P3 zone type must be coherent.",
                nameof(decision));
        }

        if (decision.Decision == StrategyDecisionType.NoTrade)
        {
            return new TradePlanEvaluationResult(
                decision,
                TradePlanEvaluationState.Ineligible,
                null,
                null);
        }

        if (decision.Decision is not (StrategyDecisionType.Buy or StrategyDecisionType.Sell))
        {
            throw new ArgumentOutOfRangeException(nameof(decision));
        }

        var zone = trigger.Evidence.Zone;
        var entryPrice = triggerCandle.Close;
        var distal = zone.Distal;
        var stopPrice = decision.SetupDirection == SetupDirection.Buy
            ? checked(distal - options.StopBufferPrice)
            : checked(distal + options.StopBufferPrice);
        var riskDistance = decision.SetupDirection == SetupDirection.Buy
            ? checked(entryPrice - stopPrice)
            : checked(stopPrice - entryPrice);
        if (riskDistance <= 0m)
        {
            return Reject(
                decision,
                options,
                sizingInput,
                TradePlanRejectionReason.P14InvalidRiskGeometry,
                entryPrice,
                distal,
                stopPrice,
                riskDistance);
        }

        var targetOffset = checked(riskDistance * options.TargetRMultiple);
        var targetPrice = decision.SetupDirection == SetupDirection.Buy
            ? checked(entryPrice + targetOffset)
            : checked(entryPrice - targetOffset);
        var rewardDistance = decision.SetupDirection == SetupDirection.Buy
            ? checked(targetPrice - entryPrice)
            : checked(entryPrice - targetPrice);
        var grossRR = rewardDistance / riskDistance;
        if (grossRR < options.MinimumGrossRR)
        {
            return Reject(
                decision,
                options,
                sizingInput,
                TradePlanRejectionReason.P14RrTooLow,
                entryPrice,
                distal,
                stopPrice,
                riskDistance,
                targetPrice,
                rewardDistance,
                grossRR);
        }

        var perUnitRisk = checked(
            riskDistance * sizingInput.RiskValuePerPriceUnitPerQuantity);
        var rawQuantity = sizingInput.RiskCapital / perUnitRisk;
        var quantity = sizingInput.QuantityStep is { } step
            ? checked(rawQuantity - rawQuantity % step)
            : rawQuantity;
        if (quantity == 0m)
        {
            return Reject(
                decision,
                options,
                sizingInput,
                TradePlanRejectionReason.P14QuantityZero,
                entryPrice,
                distal,
                stopPrice,
                riskDistance,
                targetPrice,
                rewardDistance,
                grossRR,
                perUnitRisk,
                rawQuantity,
                quantity);
        }

        var effectiveFingerprint = CanonicalTradePlanIdentity.EffectiveFingerprint(options, sizingInput);
        var planId = CanonicalTradePlanIdentity.PlanId(
            decision,
            options,
            sizingInput,
            effectiveFingerprint,
            entryPrice,
            distal,
            stopPrice,
            riskDistance,
            targetPrice,
            rewardDistance,
            grossRR,
            perUnitRisk,
            rawQuantity,
            quantity);
        var plan = new TradePlan(
            planId,
            decision,
            decision.DecisionTimestamp,
            entryPrice,
            distal,
            stopPrice,
            riskDistance,
            targetPrice,
            rewardDistance,
            grossRR,
            perUnitRisk,
            rawQuantity,
            quantity,
            effectiveFingerprint,
            options,
            sizingInput);
        return new TradePlanEvaluationResult(
            decision,
            TradePlanEvaluationState.Planned,
            plan,
            null);
    }

    private static TradePlanEvaluationResult Reject(
        StrategyDecision decision,
        TradePlanOptions options,
        TradePlanSizingInput sizingInput,
        TradePlanRejectionReason reason,
        decimal? entryPrice = null,
        decimal? zoneDistalPrice = null,
        decimal? stopPrice = null,
        decimal? riskDistance = null,
        decimal? targetPrice = null,
        decimal? rewardDistance = null,
        decimal? grossRR = null,
        decimal? perUnitRisk = null,
        decimal? rawQuantity = null,
        decimal? quantity = null)
    {
        var effectiveFingerprint = CanonicalTradePlanIdentity.EffectiveFingerprint(options, sizingInput);
        return new(
            decision,
            TradePlanEvaluationState.Rejected,
            null,
            new TradePlanRejection(
                decision,
                reason,
                options,
                sizingInput,
                effectiveFingerprint,
                entryPrice,
                zoneDistalPrice,
                stopPrice,
                riskDistance,
                targetPrice,
                rewardDistance,
                grossRR,
                perUnitRisk,
                rawQuantity,
                quantity));
    }

    private static bool HasFutureContextEvidence(
        MultiTimeframeContextResult context,
        DateTimeOffset planTimestamp) =>
        context.Slices.Any(slice =>
            slice.AsOfUtc != planTimestamp ||
            slice.SourceStateAvailableAtUtc > planTimestamp ||
            slice.LatestClosedCandle?.CloseTimeUtc > planTimestamp ||
            slice.Regime?.AvailableAtUtc > planTimestamp ||
            slice.LatestConfirmedHigh?.AvailableAtUtc > planTimestamp ||
            slice.LatestConfirmedLow?.AvailableAtUtc > planTimestamp ||
            slice.StructureState?.AvailableAtUtc > planTimestamp ||
            slice.StructureEvent?.AvailableAtUtc > planTimestamp ||
            slice.LiquidityStates.Any(value => value.AvailableAtUtc > planTimestamp));
}
