using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record PriceGap
{
    internal PriceGap(
        long gapId,
        GapDirection direction,
        Candle first,
        Candle middle,
        Candle third,
        decimal lowerBound,
        decimal upperBound,
        FeatureValue sizeAtr)
    {
        GapId = gapId;
        Direction = direction;
        First = first;
        Middle = middle;
        Third = third;
        LowerBound = lowerBound;
        UpperBound = upperBound;
        SizeAtr = sizeAtr;
    }

    public long GapId { get; }

    public GapDirection Direction { get; }

    public Candle First { get; }

    public Candle Middle { get; }

    public Candle Third { get; }

    public decimal LowerBound { get; }

    public decimal UpperBound { get; }

    public decimal Size => UpperBound - LowerBound;

    public FeatureValue SizeAtr { get; }

    public DateTimeOffset CreatedAtUtc => Third.CloseTimeUtc;

    public DateTimeOffset ConfirmedAtUtc => Third.CloseTimeUtc;

    public DateTimeOffset AvailableAtUtc => Third.CloseTimeUtc;
}

public sealed record GapSnapshot(
    PriceGap Gap,
    GapLifecycleState State,
    decimal FillFraction,
    DateTimeOffset? InvalidatedAtUtc)
{
    public decimal FillPercent => FillFraction * 100m;
}

public sealed record GapLifecycleEvent(
    PriceGap Gap,
    GapEventKind Kind,
    GapLifecycleState State,
    Candle Trigger,
    decimal FillFraction)
{
    public decimal FillPercent => FillFraction * 100m;

    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed class GapImbalanceResult
{
    internal GapImbalanceResult(
        GapImbalanceOptions options,
        IReadOnlyList<GapSnapshot> gaps,
        IReadOnlyList<GapLifecycleEvent> events)
    {
        Options = options;
        Gaps = gaps;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P5.GAP_IMBALANCE.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public GapImbalanceOptions Options { get; }

    public IReadOnlyList<GapSnapshot> Gaps { get; }

    public IReadOnlyList<GapLifecycleEvent> Events { get; }
}
