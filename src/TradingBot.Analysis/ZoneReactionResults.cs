using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record ZoneInteraction
{
    internal ZoneInteraction(long interactionId, ZoneFreshnessEvent touch)
    {
        ArgumentNullException.ThrowIfNull(touch);
        if (touch.Kind is not (ZoneFreshnessEventKind.FirstTouch or ZoneFreshnessEventKind.Retested) ||
            touch.TouchOrdinal is null ||
            touch.ContactMode is null)
        {
            throw new ArgumentException("A zone interaction requires P4 touch provenance.", nameof(touch));
        }

        InteractionId = interactionId;
        Touch = touch;
        TouchOrdinal = touch.TouchOrdinal.Value;
        ContactMode = touch.ContactMode.Value;
    }

    public long InteractionId { get; }

    public ZoneFreshnessEvent Touch { get; }

    public SupplyDemandZone Zone => Touch.Zone;

    public Candle Trigger => Touch.Trigger;

    public int TouchOrdinal { get; }

    public bool IsFtb => Touch.IsFtb;

    public ZoneContactMode ContactMode { get; }

    public ZoneMetric PenetrationFraction => Touch.PenetrationFraction;

    public DateTimeOffset AvailableAtUtc => Touch.AvailableAtUtc;
}

public sealed record ZoneReactionSnapshot(
    ZoneInteraction Interaction,
    ZoneReactionState State,
    FeatureValue DirectionalWickRange,
    FeatureValue DirectionalCloseLocation,
    int InsideCloseStreak,
    DateTimeOffset? TerminalAtUtc);

public sealed record ZoneReactionTouchObservation(
    ZoneReactionOptions Options,
    ZoneInteraction Interaction,
    FeatureValue DirectionalWickRange,
    FeatureValue DirectionalCloseLocation,
    int InsideCloseStreak,
    ZoneReactionState Classification)
{
    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public string ZoneReactionDefinitionVersion => ZoneReactionResult.CurrentDefinitionVersion;

    public ZoneMetric PenetrationFraction => Interaction.PenetrationFraction;

    public DateTimeOffset AvailableAtUtc => Interaction.AvailableAtUtc;

    public DateTimeOffset? TerminalAtUtc => null;
}

public sealed record ZoneReactionEvent(
    ZoneInteraction Interaction,
    ZoneReactionEventKind Kind,
    ZoneReactionState State,
    Candle Trigger,
    int InsideCloseStreak)
{
    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed class ZoneReactionResult
{
    internal ZoneReactionResult(
        ZoneReactionOptions options,
        ZoneFreshnessResult freshness,
        IReadOnlyList<ZoneReactionTouchObservation> touchObservations,
        IReadOnlyList<ZoneReactionSnapshot> reactions,
        IReadOnlyList<ZoneReactionEvent> events)
    {
        Options = options;
        Freshness = freshness;
        TouchObservations = touchObservations;
        Reactions = reactions;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P9.ZONE_REACTION.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public string CandleFeatureDefinitionVersion => CandleFeatureSeries.CurrentDefinitionVersion;

    public string SupplyDemandDefinitionVersion => SupplyDemandResult.CurrentDefinitionVersion;

    public string ZoneFreshnessDefinitionVersion => ZoneFreshnessResult.CurrentDefinitionVersion;

    public ZoneReactionOptions Options { get; }

    public ZoneFreshnessResult Freshness { get; }

    public IReadOnlyList<ZoneReactionTouchObservation> TouchObservations { get; }

    public IReadOnlyList<ZoneReactionSnapshot> Reactions { get; }

    public IReadOnlyList<ZoneReactionEvent> Events { get; }
}
