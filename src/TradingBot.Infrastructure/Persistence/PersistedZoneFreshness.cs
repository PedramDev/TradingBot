using TradingBot.Analysis;

namespace TradingBot.Infrastructure.Persistence;

public sealed record PersistedZoneEvent(
    ZoneFreshnessEventKind Kind,
    ZoneFreshnessState State,
    DateTimeOffset TriggerOpenTimeUtc,
    DateTimeOffset AvailableAtUtc,
    int AgeBars,
    int? TouchOrdinal,
    ZoneContactMode? ContactMode,
    ZoneMetricStatus PenetrationStatus,
    decimal? PenetrationFraction,
    bool IsFtb);

public sealed record PersistedZoneFreshness(
    long Id,
    SupplyDemandZoneType ZoneType,
    SupplyDemandPattern Pattern,
    decimal Proximal,
    decimal Distal,
    ZoneFreshnessState State,
    int TouchCount,
    ZoneMetricStatus MaxPenetrationStatus,
    decimal? MaxPenetrationFraction,
    bool IsFresh,
    int AgeBars,
    DateTimeOffset? InvalidatedAtUtc,
    string CandleFeatureVersion,
    string SupplyDemandVersion,
    string FreshnessVersion,
    int AtrPeriod,
    int AtrPercentileLookback,
    int MaximumBaseCandles,
    decimal BaseMaxRangeAtr,
    decimal BaseMaxBodyRange,
    decimal LegMinBodyAtr,
    IReadOnlyList<PersistedZoneEvent> Events);
