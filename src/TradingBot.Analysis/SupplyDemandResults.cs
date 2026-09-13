using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record DepartureQuality(
    decimal BodyAtr,
    decimal RangeAtr,
    decimal CloseBeyondBaseAtr);

public sealed record SupplyDemandZone
{
    internal SupplyDemandZone(
        long zoneId,
        SupplyDemandZoneType type,
        SupplyDemandPattern pattern,
        Candle arrival,
        IReadOnlyList<Candle> baseCandles,
        Candle departure,
        decimal proximal,
        decimal distal,
        DepartureQuality departureQuality,
        decimal zoneWidthAtr)
    {
        ZoneId = zoneId;
        Type = type;
        Pattern = pattern;
        Arrival = arrival;
        BaseCandles = baseCandles;
        Departure = departure;
        Proximal = proximal;
        Distal = distal;
        DepartureQuality = departureQuality;
        ZoneWidthAtr = zoneWidthAtr;
    }

    public long ZoneId { get; }

    public SupplyDemandZoneType Type { get; }

    public SupplyDemandPattern Pattern { get; }

    public Candle Arrival { get; }

    public IReadOnlyList<Candle> BaseCandles { get; }

    public Candle Departure { get; }

    public decimal Proximal { get; }

    public decimal Distal { get; }

    public decimal LowerBound => Math.Min(Proximal, Distal);

    public decimal UpperBound => Math.Max(Proximal, Distal);

    public decimal Width => UpperBound - LowerBound;

    public decimal ZoneWidthAtr { get; }

    public DepartureQuality DepartureQuality { get; }

    public DateTimeOffset CreatedAtUtc => BaseCandles[^1].CloseTimeUtc;

    public DateTimeOffset ConfirmedAtUtc => Departure.CloseTimeUtc;

    public DateTimeOffset AvailableAtUtc => ConfirmedAtUtc;
}

public sealed record ZoneLifecycleEvent(
    SupplyDemandZone Zone,
    ZoneLifecycleState State,
    Candle Trigger,
    ZoneInvalidationReason? InvalidationReason)
{
    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed record ZoneMergeSnapshot
{
    internal ZoneMergeSnapshot(
        long mergeId,
        SupplyDemandZoneType type,
        IReadOnlyList<long> memberZoneIds,
        decimal lowerBound,
        decimal upperBound,
        DateTimeOffset availableAtUtc)
    {
        MergeId = mergeId;
        Type = type;
        MemberZoneIds = memberZoneIds;
        LowerBound = lowerBound;
        UpperBound = upperBound;
        AvailableAtUtc = availableAtUtc;
    }

    public long MergeId { get; }

    public SupplyDemandZoneType Type { get; }

    public IReadOnlyList<long> MemberZoneIds { get; }

    public decimal LowerBound { get; }

    public decimal UpperBound { get; }

    public DateTimeOffset AvailableAtUtc { get; }
}

public sealed record NestedZoneRelationship(
    long OuterZoneId,
    long InnerZoneId,
    DateTimeOffset AvailableAtUtc);

public sealed class SupplyDemandResult
{
    internal SupplyDemandResult(
        SupplyDemandOptions options,
        IReadOnlyList<Candle> sourceCandles,
        IReadOnlyList<SupplyDemandZone> zones,
        IReadOnlyList<ZoneLifecycleEvent> lifecycleEvents,
        IReadOnlyList<ZoneMergeSnapshot> mergeSnapshots,
        IReadOnlyList<NestedZoneRelationship> nestedRelationships)
    {
        Options = options;
        SourceCandles = sourceCandles;
        Zones = zones;
        LifecycleEvents = lifecycleEvents;
        MergeSnapshots = mergeSnapshots;
        NestedRelationships = nestedRelationships;
    }

    public const string CurrentDefinitionVersion = "P3.SUPPLY_DEMAND.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public SupplyDemandOptions Options { get; }

    public IReadOnlyList<Candle> SourceCandles { get; }

    public IReadOnlyList<SupplyDemandZone> Zones { get; }

    public IReadOnlyList<ZoneLifecycleEvent> LifecycleEvents { get; }

    public IReadOnlyList<ZoneMergeSnapshot> MergeSnapshots { get; }

    public IReadOnlyList<NestedZoneRelationship> NestedRelationships { get; }
}
