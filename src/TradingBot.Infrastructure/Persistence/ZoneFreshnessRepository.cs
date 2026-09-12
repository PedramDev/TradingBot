using Microsoft.EntityFrameworkCore;
using TradingBot.Analysis;
using TradingBot.Domain;

namespace TradingBot.Infrastructure.Persistence;

public sealed class ZoneFreshnessRepository(TradingBotDbContext dbContext)
{
    public async Task SaveAsync(
        Guid instrumentId,
        ZoneFreshnessResult result,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (result.Zones.Count == 0)
        {
            return;
        }

        await ValidateInstrumentAsync(instrumentId, result, cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var firstZone = result.Zones[0].Zone;
        var existing = await dbContext.Zones
            .Where(zone =>
                zone.InstrumentId == instrumentId &&
                zone.TimeframeMinutes == firstZone.Departure.Timeframe.Minutes &&
                zone.Provider == firstZone.Departure.Provider.Value)
            .ToListAsync(cancellationToken);
        var byIdentity = existing.ToDictionary(IdentityOf);
        var byLocalZoneId = new Dictionary<long, ZoneEntity>();

        foreach (var summary in result.Zones)
        {
            var identity = IdentityOf(instrumentId, summary, result.SupplyDemand);
            if (!byIdentity.TryGetValue(identity, out var entity))
            {
                entity = ZoneEntity.Create(instrumentId, summary, result.SupplyDemand);
                dbContext.Zones.Add(entity);
                byIdentity.Add(identity, entity);
            }
            else
            {
                entity.Update(summary);
            }

            byLocalZoneId.Add(summary.Zone.ZoneId, entity);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var databaseZoneIds = byLocalZoneId.Values.Select(zone => zone.Id).ToArray();
        var existingEventKeys = (await dbContext.ZoneEvents
                .Where(value => databaseZoneIds.Contains(value.ZoneId))
                .Select(value => new { value.ZoneId, value.Kind, value.AvailableAtUtc })
                .ToListAsync(cancellationToken))
            .Select(value => new EventIdentity(value.ZoneId, value.Kind, value.AvailableAtUtc))
            .ToHashSet();

        foreach (var value in result.Events)
        {
            var zone = byLocalZoneId[value.Zone.ZoneId];
            var identity = new EventIdentity(zone.Id, value.Kind, value.AvailableAtUtc);
            if (existingEventKeys.Add(identity))
            {
                dbContext.ZoneEvents.Add(ZoneEventEntity.Create(zone.Id, value));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<PersistedZoneFreshness>> LoadAsync(
        Guid instrumentId,
        Timeframe timeframe,
        DataProviderId provider,
        CancellationToken cancellationToken)
    {
        var entities = await dbContext.Zones
            .AsNoTracking()
            .Include(zone => zone.Events)
            .Where(zone =>
                zone.InstrumentId == instrumentId &&
                zone.TimeframeMinutes == timeframe.Minutes &&
                zone.Provider == provider.Value)
            .OrderBy(zone => zone.ConfirmedAtUtc)
            .ThenBy(zone => zone.Id)
            .ToListAsync(cancellationToken);

        return Array.AsReadOnly(entities.Select(zone => new PersistedZoneFreshness(
            zone.Id,
            zone.ZoneType,
            zone.Pattern,
            zone.Proximal,
            zone.Distal,
            zone.State,
            zone.TouchCount,
            zone.MaxPenetrationStatus,
            zone.MaxPenetrationFraction,
            zone.IsFresh,
            zone.AgeBars,
            zone.InvalidatedAtUtc,
            zone.CandleFeatureVersion,
            zone.SupplyDemandVersion,
            zone.FreshnessVersion,
            zone.AtrPeriod,
            zone.AtrPercentileLookback,
            zone.MaximumBaseCandles,
            zone.BaseMaxRangeAtr,
            zone.BaseMaxBodyRange,
            zone.LegMinBodyAtr,
            Array.AsReadOnly(zone.Events
                .OrderBy(value => value.AvailableAtUtc)
                .ThenBy(value => value.Kind)
                .Select(value => new PersistedZoneEvent(
                    value.Kind,
                    value.State,
                    value.TriggerOpenTimeUtc,
                    value.AvailableAtUtc,
                    value.AgeBars,
                    value.TouchOrdinal,
                    value.ContactMode,
                    value.PenetrationStatus,
                    value.PenetrationFraction,
                    value.IsFtb))
                .ToArray())))
            .ToArray());
    }

    private async Task ValidateInstrumentAsync(
        Guid instrumentId,
        ZoneFreshnessResult result,
        CancellationToken cancellationToken)
    {
        var instrument = await dbContext.Instruments
            .AsNoTracking()
            .SingleOrDefaultAsync(value => value.Id == instrumentId, cancellationToken)
            ?? throw new InvalidOperationException($"Instrument '{instrumentId}' does not exist.");
        var source = result.Zones[0].Zone.Departure.Instrument;
        if (instrument.Venue != source.Venue ||
            instrument.Symbol != source.Symbol ||
            instrument.InstrumentType != source.InstrumentType)
        {
            throw new InvalidOperationException(
                "The persisted instrument does not match the analyzed candle stream.");
        }
    }

    private static ZoneIdentity IdentityOf(ZoneEntity zone) => new(
        zone.InstrumentId,
        zone.TimeframeMinutes,
        zone.Provider,
        zone.ZoneType,
        zone.Pattern,
        zone.ArrivalOpenTimeUtc,
        zone.BaseStartOpenTimeUtc,
        zone.BaseEndOpenTimeUtc,
        zone.DepartureOpenTimeUtc,
        zone.Proximal,
        zone.Distal,
        zone.CreatedAtUtc,
        zone.ConfirmedAtUtc,
        zone.CandleFeatureVersion,
        zone.SupplyDemandVersion,
        zone.FreshnessVersion,
        zone.AtrPeriod,
        zone.AtrPercentileLookback,
        zone.MaximumBaseCandles,
        zone.BaseMaxRangeAtr,
        zone.BaseMaxBodyRange,
        zone.LegMinBodyAtr);

    private static ZoneIdentity IdentityOf(
        Guid instrumentId,
        ZoneFreshnessSummary summary,
        SupplyDemandResult result)
    {
        var zone = summary.Zone;
        var options = result.Options;
        return new ZoneIdentity(
            instrumentId,
            zone.Departure.Timeframe.Minutes,
            zone.Departure.Provider.Value,
            zone.Type,
            zone.Pattern,
            zone.Arrival.OpenTimeUtc,
            zone.BaseCandles[0].OpenTimeUtc,
            zone.BaseCandles[^1].OpenTimeUtc,
            zone.Departure.OpenTimeUtc,
            zone.Proximal,
            zone.Distal,
            zone.CreatedAtUtc,
            zone.ConfirmedAtUtc,
            result.CandleFeatureDefinitionVersion,
            result.DefinitionVersion,
            ZoneFreshnessResult.CurrentDefinitionVersion,
            options.FeatureOptions.AtrPeriod,
            options.FeatureOptions.AtrPercentileLookback,
            options.MaximumBaseCandles,
            options.BaseMaxRangeAtr,
            options.BaseMaxBodyRange,
            options.LegMinBodyAtr);
    }

    private sealed record ZoneIdentity(
        Guid InstrumentId,
        int TimeframeMinutes,
        string Provider,
        SupplyDemandZoneType ZoneType,
        SupplyDemandPattern Pattern,
        DateTimeOffset ArrivalOpenTimeUtc,
        DateTimeOffset BaseStartOpenTimeUtc,
        DateTimeOffset BaseEndOpenTimeUtc,
        DateTimeOffset DepartureOpenTimeUtc,
        decimal Proximal,
        decimal Distal,
        DateTimeOffset CreatedAtUtc,
        DateTimeOffset ConfirmedAtUtc,
        string CandleFeatureVersion,
        string SupplyDemandVersion,
        string FreshnessVersion,
        int AtrPeriod,
        int AtrPercentileLookback,
        int MaximumBaseCandles,
        decimal BaseMaxRangeAtr,
        decimal BaseMaxBodyRange,
        decimal LegMinBodyAtr);

    private sealed record EventIdentity(
        long ZoneId,
        ZoneFreshnessEventKind Kind,
        DateTimeOffset AvailableAtUtc);
}
