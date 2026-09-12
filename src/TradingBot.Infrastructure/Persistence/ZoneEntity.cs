using TradingBot.Analysis;

namespace TradingBot.Infrastructure.Persistence;

public sealed class ZoneEntity
{
    private ZoneEntity()
    {
    }

    public long Id { get; private set; }

    public Guid InstrumentId { get; private set; }

    public int TimeframeMinutes { get; private set; }

    public string Provider { get; private set; } = string.Empty;

    public SupplyDemandZoneType ZoneType { get; private set; }

    public SupplyDemandPattern Pattern { get; private set; }

    public DateTimeOffset ArrivalOpenTimeUtc { get; private set; }

    public DateTimeOffset BaseStartOpenTimeUtc { get; private set; }

    public DateTimeOffset BaseEndOpenTimeUtc { get; private set; }

    public DateTimeOffset DepartureOpenTimeUtc { get; private set; }

    public decimal Proximal { get; private set; }

    public decimal Distal { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset ConfirmedAtUtc { get; private set; }

    public ZoneFreshnessState State { get; private set; }

    public int TouchCount { get; private set; }

    public ZoneMetricStatus MaxPenetrationStatus { get; private set; }

    public decimal? MaxPenetrationFraction { get; private set; }

    public bool IsFresh { get; private set; }

    public int AgeBars { get; private set; }

    public DateTimeOffset? InvalidatedAtUtc { get; private set; }

    public string CandleFeatureVersion { get; private set; } = string.Empty;

    public string SupplyDemandVersion { get; private set; } = string.Empty;

    public string FreshnessVersion { get; private set; } = string.Empty;

    public int AtrPeriod { get; private set; }

    public int AtrPercentileLookback { get; private set; }

    public int MaximumBaseCandles { get; private set; }

    public decimal BaseMaxRangeAtr { get; private set; }

    public decimal BaseMaxBodyRange { get; private set; }

    public decimal LegMinBodyAtr { get; private set; }

    public InstrumentEntity Instrument { get; private set; } = null!;

    public List<ZoneEventEntity> Events { get; private set; } = [];

    internal static ZoneEntity Create(
        Guid instrumentId,
        ZoneFreshnessSummary summary,
        SupplyDemandResult result)
    {
        var zone = summary.Zone;
        var options = result.Options;
        var entity = new ZoneEntity
        {
            InstrumentId = instrumentId,
            TimeframeMinutes = zone.Departure.Timeframe.Minutes,
            Provider = zone.Departure.Provider.Value,
            ZoneType = zone.Type,
            Pattern = zone.Pattern,
            ArrivalOpenTimeUtc = zone.Arrival.OpenTimeUtc,
            BaseStartOpenTimeUtc = zone.BaseCandles[0].OpenTimeUtc,
            BaseEndOpenTimeUtc = zone.BaseCandles[^1].OpenTimeUtc,
            DepartureOpenTimeUtc = zone.Departure.OpenTimeUtc,
            Proximal = zone.Proximal,
            Distal = zone.Distal,
            CreatedAtUtc = zone.CreatedAtUtc,
            ConfirmedAtUtc = zone.ConfirmedAtUtc,
            CandleFeatureVersion = result.CandleFeatureDefinitionVersion,
            SupplyDemandVersion = result.DefinitionVersion,
            FreshnessVersion = ZoneFreshnessResult.CurrentDefinitionVersion,
            AtrPeriod = options.FeatureOptions.AtrPeriod,
            AtrPercentileLookback = options.FeatureOptions.AtrPercentileLookback,
            MaximumBaseCandles = options.MaximumBaseCandles,
            BaseMaxRangeAtr = options.BaseMaxRangeAtr,
            BaseMaxBodyRange = options.BaseMaxBodyRange,
            LegMinBodyAtr = options.LegMinBodyAtr,
        };
        entity.Update(summary);
        return entity;
    }

    internal void Update(ZoneFreshnessSummary summary)
    {
        State = summary.State;
        TouchCount = summary.TouchCount;
        MaxPenetrationStatus = summary.MaxPenetrationFraction.Status;
        MaxPenetrationFraction = summary.MaxPenetrationFraction.Value;
        IsFresh = summary.IsFresh;
        AgeBars = summary.AgeBars;
        InvalidatedAtUtc = summary.InvalidatedAtUtc;
    }
}
