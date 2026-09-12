using TradingBot.Domain;

namespace TradingBot.Analysis;

public sealed record ZoneMetric
{
    private ZoneMetric(ZoneMetricStatus status, decimal? value)
    {
        Status = status;
        Value = value;
    }

    public ZoneMetricStatus Status { get; }

    public decimal? Value { get; }

    public static ZoneMetric FromValue(decimal value) => new(ZoneMetricStatus.Available, value);

    public static ZoneMetric NotObserved { get; } = new(ZoneMetricStatus.NotObserved, null);

    public static ZoneMetric ZeroDenominator { get; } = new(ZoneMetricStatus.ZeroDenominator, null);
}

public sealed record ZoneFreshnessEvent(
    SupplyDemandZone Zone,
    ZoneFreshnessEventKind Kind,
    ZoneFreshnessState State,
    Candle Trigger,
    int AgeBars,
    int? TouchOrdinal,
    ZoneContactMode? ContactMode,
    ZoneMetric PenetrationFraction,
    bool IsFtb)
{
    public DateTimeOffset AvailableAtUtc => Trigger.CloseTimeUtc;
}

public sealed record ZoneFreshnessSummary(
    SupplyDemandZone Zone,
    ZoneFreshnessState State,
    int TouchCount,
    ZoneMetric MaxPenetrationFraction,
    bool IsFresh,
    int AgeBars,
    DateTimeOffset? InvalidatedAtUtc);

public sealed class ZoneFreshnessResult
{
    internal ZoneFreshnessResult(
        SupplyDemandResult supplyDemand,
        IReadOnlyList<ZoneFreshnessSummary> zones,
        IReadOnlyList<ZoneFreshnessEvent> events)
    {
        SupplyDemand = supplyDemand;
        Zones = zones;
        Events = events;
    }

    public const string CurrentDefinitionVersion = "P4.FTB_FRESHNESS.V1";

    public string DefinitionVersion => CurrentDefinitionVersion;

    public SupplyDemandResult SupplyDemand { get; }

    public IReadOnlyList<ZoneFreshnessSummary> Zones { get; }

    public IReadOnlyList<ZoneFreshnessEvent> Events { get; }
}
