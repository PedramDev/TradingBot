using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Strategy;

public sealed class TradePlan
{
    internal TradePlan(
        PlanId planId,
        StrategyDecision decision,
        DateTimeOffset planTimestamp,
        decimal entryPrice,
        decimal zoneDistalPrice,
        decimal stopPrice,
        decimal riskDistance,
        decimal targetPrice,
        decimal rewardDistance,
        decimal grossRR,
        decimal perUnitRisk,
        decimal rawQuantity,
        decimal quantity,
        string effectiveFingerprint,
        TradePlanOptions options,
        TradePlanSizingInput sizingInput)
    {
        PlanId = planId;
        Decision = decision;
        PlanTimestamp = planTimestamp;
        EntryPrice = entryPrice;
        ZoneDistalPrice = zoneDistalPrice;
        StopPrice = stopPrice;
        RiskDistance = riskDistance;
        TargetPrice = targetPrice;
        RewardDistance = rewardDistance;
        GrossRR = grossRR;
        PerUnitRisk = perUnitRisk;
        RawQuantity = rawQuantity;
        Quantity = quantity;
        EffectiveFingerprint = effectiveFingerprint;
        Options = options;
        SizingInput = sizingInput;
    }

    public PlanId PlanId { get; }

    public StrategyDecision Decision { get; }

    public DecisionId DecisionId => Decision.DecisionId;

    public SetupId SetupId => Decision.SetupId;

    public SetupDirection Direction => Decision.SetupDirection;

    public Instrument Instrument => Decision.Instrument;

    public DataProviderId Provider => Decision.Provider;

    public string? SourceVersion => Decision.SourceVersion;

    public Timeframe EntryTimeframe => Decision.EntryTimeframe;

    public DateTimeOffset PlanTimestamp { get; }

    public TradeEntryModel EntryModel => TradeEntryModel.DecisionClose;

    public decimal EntryPrice { get; }

    public Candle TriggerCandle => Decision.Evidence.Trigger.Evidence.SourceCandle;

    public SupplyDemandZone Zone => Decision.Evidence.Trigger.Evidence.Zone;

    public TradeStopModel StopModel => TradeStopModel.ZoneDistalWithAbsoluteBuffer;

    public decimal ZoneDistalPrice { get; }

    public decimal StopBufferPrice => Options.StopBufferPrice;

    public decimal StopPrice { get; }

    public decimal RiskDistance { get; }

    public TradeTargetModel TargetModel => TradeTargetModel.FixedR;

    public decimal TargetRMultiple => Options.TargetRMultiple;

    public decimal TargetPrice { get; }

    public decimal RewardDistance { get; }

    public decimal GrossRR { get; }

    public decimal MinimumGrossRR => Options.MinimumGrossRR;

    public decimal RiskCapital => SizingInput.RiskCapital;

    public decimal RiskValuePerPriceUnitPerQuantity =>
        SizingInput.RiskValuePerPriceUnitPerQuantity;

    public decimal PerUnitRisk { get; }

    public decimal RawQuantity { get; }

    public decimal? QuantityStep => SizingInput.QuantityStep;

    public decimal Quantity { get; }

    public int? P13Rank => Decision.Rank;

    public TradePlanOptions Options { get; }

    public TradePlanSizingInput SizingInput { get; }

    public string ConfigurationFingerprint => Options.ConfigurationFingerprint;

    public string SizingInputFingerprint => SizingInput.InputFingerprint;

    public string EffectiveFingerprint { get; }

    public string DefinitionVersion => TradePlanEvaluationResult.CurrentDefinitionVersion;
}

public sealed class TradePlanRejection
{
    internal TradePlanRejection(
        StrategyDecision decision,
        TradePlanRejectionReason reason,
        TradePlanOptions options,
        TradePlanSizingInput sizingInput,
        string effectiveFingerprint,
        decimal? entryPrice,
        decimal? zoneDistalPrice,
        decimal? stopPrice,
        decimal? riskDistance,
        decimal? targetPrice,
        decimal? rewardDistance,
        decimal? grossRR,
        decimal? perUnitRisk,
        decimal? rawQuantity,
        decimal? quantity)
    {
        Decision = decision;
        Reason = reason;
        Options = options;
        SizingInput = sizingInput;
        EffectiveFingerprint = effectiveFingerprint;
        EntryPrice = entryPrice;
        ZoneDistalPrice = zoneDistalPrice;
        StopPrice = stopPrice;
        RiskDistance = riskDistance;
        TargetPrice = targetPrice;
        RewardDistance = rewardDistance;
        GrossRR = grossRR;
        PerUnitRisk = perUnitRisk;
        RawQuantity = rawQuantity;
        Quantity = quantity;
    }

    public StrategyDecision Decision { get; }

    public DateTimeOffset PlanTimestamp => Decision.DecisionTimestamp;

    public TradePlanRejectionReason Reason { get; }

    public TradePlanOptions Options { get; }

    public TradePlanSizingInput SizingInput { get; }

    public string ConfigurationFingerprint => Options.ConfigurationFingerprint;

    public string SizingInputFingerprint => SizingInput.InputFingerprint;

    public string EffectiveFingerprint { get; }

    public decimal? EntryPrice { get; }

    public decimal? ZoneDistalPrice { get; }

    public decimal? StopPrice { get; }

    public decimal? RiskDistance { get; }

    public decimal? TargetPrice { get; }

    public decimal? RewardDistance { get; }

    public decimal? GrossRR { get; }

    public decimal? PerUnitRisk { get; }

    public decimal? RawQuantity { get; }

    public decimal? Quantity { get; }

    public string DefinitionVersion => TradePlanEvaluationResult.CurrentDefinitionVersion;
}

public sealed class TradePlanEvaluationResult
{
    internal TradePlanEvaluationResult(
        StrategyDecision decision,
        TradePlanEvaluationState state,
        TradePlan? plan,
        TradePlanRejection? rejection)
    {
        ArgumentNullException.ThrowIfNull(decision);
        if (!Enum.IsDefined(state) ||
            state == TradePlanEvaluationState.Ineligible && (plan is not null || rejection is not null) ||
            state == TradePlanEvaluationState.Planned && (plan is null || rejection is not null) ||
            state == TradePlanEvaluationState.Rejected && (plan is not null || rejection is null))
        {
            throw new ArgumentException("Trade-plan evaluation state is contradictory.", nameof(state));
        }

        Decision = decision;
        State = state;
        Plan = plan;
        Rejection = rejection;
    }

    public const string CurrentDefinitionVersion = "P14.TRADE_PLAN.V1";

    public StrategyDecision Decision { get; }

    public TradePlanEvaluationState State { get; }

    public TradePlan? Plan { get; }

    public TradePlanRejection? Rejection { get; }

    public string DefinitionVersion => CurrentDefinitionVersion;
}
