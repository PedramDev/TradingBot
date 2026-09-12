using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record SpikeObservation(
    Candle Source,
    SpikeDirection Direction,
    FeatureValue RangeAtr,
    FeatureValue BodyAtr,
    FeatureValue BodyRange,
    FeatureValue DirectionalCloseLocation)
{
    public DateTimeOffset AvailableAtUtc => Source.CloseTimeUtc;
}

public sealed record DisplacementCandidate(
    long CandidateId,
    SpikeObservation Spike,
    FeatureValue SpeedAtr,
    decimal SourceAtr,
    decimal SourceBodyMidpoint,
    bool HasSameDirectionBos,
    bool HasSameDirectionChoch,
    bool CreatesSameDirectionGap)
{
    public Candle Source => Spike.Source;

    public SpikeDirection Direction => Spike.Direction;

    public DateTimeOffset CreatedAtUtc => Source.CloseTimeUtc;

    public DateTimeOffset AvailableAtUtc => Source.CloseTimeUtc;
}

public sealed record DisplacementSnapshot(
    DisplacementCandidate Candidate,
    DisplacementLifecycleState State,
    bool IsExhaustionCandidate,
    DateTimeOffset? TerminalAtUtc);

public sealed record DisplacementLifecycleEvent(
    DisplacementCandidate Candidate,
    DisplacementEventKind Kind,
    DisplacementLifecycleState State,
    Candle Trigger,
    bool IsExhaustionCandidate)
{
    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed class SpikeDisplacementResult
{
    internal SpikeDisplacementResult(
        SpikeDisplacementOptions options,
        IReadOnlyList<SpikeObservation> spikes,
        IReadOnlyList<DisplacementSnapshot> displacements,
        IReadOnlyList<DisplacementLifecycleEvent> events)
    {
        Options = options;
        Spikes = spikes;
        Displacements = displacements;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P8.SPIKE_DISPLACEMENT.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SwingDefinitionVersion => SwingStructureResult.CurrentDefinitionVersion;

    public string GapDefinitionVersion => GapImbalanceResult.CurrentDefinitionVersion;

    public SpikeDisplacementOptions Options { get; }

    public IReadOnlyList<SpikeObservation> Spikes { get; }

    public IReadOnlyList<DisplacementSnapshot> Displacements { get; }

    public IReadOnlyList<DisplacementLifecycleEvent> Events { get; }
}
