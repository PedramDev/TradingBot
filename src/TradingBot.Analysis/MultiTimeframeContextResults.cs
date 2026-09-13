using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed class TimeframeContextSlice
{
    internal TimeframeContextSlice(
        TimeframeContextSource? source,
        Timeframe timeframe,
        DateTimeOffset asOfUtc,
        TimeframeContextSliceStatus status,
        TimeframeDirectionalState direction,
        DateTimeOffset? sourceStateAvailableAtUtc,
        Candle? latestClosedCandle,
        MarketRegimePoint? regime,
        SwingPoint? latestConfirmedHigh,
        SwingPoint? latestConfirmedLow,
        StructureStateTransition? structureState,
        StructureEvent? structureEvent,
        IReadOnlyList<LiquidityLifecycleEvent> liquidityStates)
    {
        MarketRegimeOptions = source?.Regime?.Options;
        SwingStructureOptions = source?.Structure?.Options;
        LiquiditySweepOptions = source?.Liquidity?.Options;
        Timeframe = timeframe;
        AsOfUtc = asOfUtc;
        Status = status;
        Direction = direction;
        SourceStateAvailableAtUtc = sourceStateAvailableAtUtc;
        LatestClosedCandle = latestClosedCandle;
        Regime = regime;
        LatestConfirmedHigh = latestConfirmedHigh;
        LatestConfirmedLow = latestConfirmedLow;
        StructureState = structureState;
        StructureEvent = structureEvent;
        LiquidityStates = liquidityStates;
    }

    public Timeframe Timeframe { get; }

    public string ContextDefinitionVersion => MultiTimeframeContextResult.CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SwingDefinitionVersion => SwingStructureResult.CurrentDefinitionVersion;

    public string LiquidityDefinitionVersion => LiquiditySweepResult.CurrentDefinitionVersion;

    public string MarketRegimeDefinitionVersion => MarketRegimeSeries.CurrentDefinitionVersion;

    public MarketRegimeOptions? MarketRegimeOptions { get; }

    public SwingStructureOptions? SwingStructureOptions { get; }

    public LiquiditySweepOptions? LiquiditySweepOptions { get; }

    public DateTimeOffset AsOfUtc { get; }

    public TimeframeContextSliceStatus Status { get; }

    public TimeframeDirectionalState Direction { get; }

    public DateTimeOffset? SourceStateAvailableAtUtc { get; }

    public Candle? LatestClosedCandle { get; }

    public MarketRegimePoint? Regime { get; }

    public SwingPoint? LatestConfirmedHigh { get; }

    public SwingPoint? LatestConfirmedLow { get; }

    public StructureStateTransition? StructureState { get; }

    public StructureEvent? StructureEvent { get; }

    public IReadOnlyList<LiquidityLifecycleEvent> LiquidityStates { get; }
}

public sealed class MultiTimeframeContextResult
{
    internal MultiTimeframeContextResult(
        MultiTimeframeContextOptions options,
        DateTimeOffset asOfUtc,
        MultiTimeframeRelationship relationship,
        IReadOnlyList<TimeframeContextSlice> slices)
    {
        Options = options;
        AsOfUtc = asOfUtc;
        Relationship = relationship;
        Slices = slices;
    }

    public const string CurrentDefinitionVersion = "P11.MULTI_TIMEFRAME_CONTEXT.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SwingDefinitionVersion => SwingStructureResult.CurrentDefinitionVersion;

    public string LiquidityDefinitionVersion => LiquiditySweepResult.CurrentDefinitionVersion;

    public string MarketRegimeDefinitionVersion => MarketRegimeSeries.CurrentDefinitionVersion;

    public MultiTimeframeContextOptions Options { get; }

    public DateTimeOffset AsOfUtc { get; }

    public MultiTimeframeRelationship Relationship { get; }

    public IReadOnlyList<TimeframeContextSlice> Slices { get; }
}
