namespace TradingBot.Analysis;

public sealed record LiquidityLevel(
    long LiquidityLevelId,
    LiquidityLevelKind Kind,
    LiquiditySide Side,
    decimal LowerBound,
    decimal UpperBound,
    DateTimeOffset CreatedAtUtc,
    IReadOnlyList<SwingPoint> SourceSwings)
{
    public DateTimeOffset AvailableAtUtc => CreatedAtUtc;

    public DateTimeOffset? SourceDayStartUtc { get; init; }

    public DateTimeOffset? SourceDayEndUtc { get; init; }

    public int SourceCandleCount { get; init; }
}

public sealed record LiquidityLevelSnapshot(
    LiquidityLevel Level,
    LiquidityLevelState State,
    DateTimeOffset? TerminalAtUtc);

public sealed record LiquidityLifecycleEvent(
    long LiquidityLevelId,
    LiquidityEventKind Kind,
    LiquidityLevelState State,
    DateTimeOffset AvailableAtUtc,
    decimal LowerBound,
    decimal UpperBound,
    int SourceCount);

public sealed class LiquiditySweepResult
{
    internal LiquiditySweepResult(
        LiquiditySweepOptions options,
        IReadOnlyList<LiquidityLevelSnapshot> levels,
        IReadOnlyList<LiquidityLifecycleEvent> events)
    {
        Options = options;
        Levels = levels;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P6.LIQUIDITY_SWEEP.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string SwingDefinitionVersion => SwingStructureResult.CurrentDefinitionVersion;

    public LiquiditySweepOptions Options { get; }

    public IReadOnlyList<LiquidityLevelSnapshot> Levels { get; }

    public IReadOnlyList<LiquidityLifecycleEvent> Events { get; }
}
