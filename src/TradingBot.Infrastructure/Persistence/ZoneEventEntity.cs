using TradingBot.Analysis;

namespace TradingBot.Infrastructure.Persistence;

public sealed class ZoneEventEntity
{
    private ZoneEventEntity()
    {
    }

    public long Id { get; private set; }

    public long ZoneId { get; private set; }

    public ZoneFreshnessEventKind Kind { get; private set; }

    public ZoneFreshnessState State { get; private set; }

    public DateTimeOffset TriggerOpenTimeUtc { get; private set; }

    public DateTimeOffset AvailableAtUtc { get; private set; }

    public int AgeBars { get; private set; }

    public int? TouchOrdinal { get; private set; }

    public ZoneContactMode? ContactMode { get; private set; }

    public ZoneMetricStatus PenetrationStatus { get; private set; }

    public decimal? PenetrationFraction { get; private set; }

    public bool IsFtb { get; private set; }

    public ZoneEntity Zone { get; private set; } = null!;

    internal static ZoneEventEntity Create(long zoneId, ZoneFreshnessEvent value) => new()
    {
        ZoneId = zoneId,
        Kind = value.Kind,
        State = value.State,
        TriggerOpenTimeUtc = value.Trigger.OpenTimeUtc,
        AvailableAtUtc = value.AvailableAtUtc,
        AgeBars = value.AgeBars,
        TouchOrdinal = value.TouchOrdinal,
        ContactMode = value.ContactMode,
        PenetrationStatus = value.PenetrationFraction.Status,
        PenetrationFraction = value.PenetrationFraction.Value,
        IsFtb = value.IsFtb,
    };
}
