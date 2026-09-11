using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record SwingPoint
{
    internal SwingPoint(
        Candle source,
        SwingSide side,
        SwingDegree degree,
        decimal price,
        DateTimeOffset confirmedAtUtc,
        SwingLabel label)
    {
        Source = source;
        Side = side;
        Degree = degree;
        Price = price;
        ConfirmedAtUtc = confirmedAtUtc;
        Label = label;
    }

    public Candle Source { get; }

    public SwingSide Side { get; }

    public SwingDegree Degree { get; }

    public decimal Price { get; }

    public DateTimeOffset OccurredAtUtc => Source.CloseTimeUtc;

    public DateTimeOffset ConfirmedAtUtc { get; }

    public DateTimeOffset AvailableAtUtc => ConfirmedAtUtc;

    public SwingLabel Label { get; }
}

public sealed record StructureStateTransition(
    StructureTrend State,
    DateTimeOffset AvailableAtUtc);

public sealed record StructureEvent(
    StructureEventKind Kind,
    StructureDirection Direction,
    SwingPoint Target,
    Candle Trigger)
{
    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed class SwingStructureResult
{
    internal SwingStructureResult(
        SwingStructureOptions options,
        IReadOnlyList<SwingPoint> swings,
        IReadOnlyList<StructureStateTransition> stateTransitions,
        IReadOnlyList<StructureEvent> events)
    {
        Options = options;
        Swings = swings;
        StateTransitions = stateTransitions;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P2.SWING_STRUCTURE.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public SwingStructureOptions Options { get; }

    public IReadOnlyList<SwingPoint> Swings { get; }

    public IReadOnlyList<StructureStateTransition> StateTransitions { get; }

    public IReadOnlyList<StructureEvent> Events { get; }
}
