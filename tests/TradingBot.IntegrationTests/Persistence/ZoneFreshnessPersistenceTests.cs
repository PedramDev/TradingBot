using Npgsql;
using TradingBot.Analysis;
using TradingBot.Domain;
using TradingBot.Infrastructure.Persistence;

namespace TradingBot.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class ZoneFreshnessPersistenceTests(PostgresDatabaseFixture fixture)
{
    [Fact]
    public async Task SaveAsync_AcrossRestartUpsertsSnapshotAppendsEventsAndIsIdempotent()
    {
        var instrumentId = Guid.NewGuid();
        var instrument = new Instrument("BINANCE", "P4BTCUSDT", "BTC", "USDT", "SPOT");
        var candles = CreateCandles(instrument,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m),
            (13m, 14m, 8m, 10m));
        var options = new SupplyDemandOptions(
            featureOptions: new CandleFeatureOptions(1, 1));

        await using (var setup = fixture.CreateContext())
        {
            setup.Instruments.Add(InstrumentEntity.FromDomain(instrument, instrumentId));
            await setup.SaveChangesAsync(CancellationToken.None);
        }

        await using (var initial = fixture.CreateContext())
        {
            var repository = new ZoneFreshnessRepository(initial);
            await repository.SaveAsync(
                instrumentId,
                ZoneFreshnessAnalyzer.Analyze(candles[..3], options),
                CancellationToken.None);
        }

        await using (var restarted = fixture.CreateContext())
        {
            var repository = new ZoneFreshnessRepository(restarted);
            var full = ZoneFreshnessAnalyzer.Analyze(candles, options);
            await repository.SaveAsync(instrumentId, full, CancellationToken.None);
            await repository.SaveAsync(instrumentId, full, CancellationToken.None);
        }

        await using (var read = fixture.CreateContext())
        {
            var persisted = await new ZoneFreshnessRepository(read).LoadAsync(
                instrumentId,
                Timeframe.M15,
                new DataProviderId("BINANCE"),
                CancellationToken.None);

            var zone = Assert.Single(persisted);
            Assert.Equal(ZoneFreshnessState.FirstTouch, zone.State);
            Assert.Equal(1, zone.TouchCount);
            Assert.False(zone.IsFresh);
            Assert.Equal(1, zone.AgeBars);
            Assert.Equal(ZoneMetricStatus.Available, zone.MaxPenetrationStatus);
            Assert.Equal(0m, zone.MaxPenetrationFraction);
            Assert.Equal("P1.CANDLE_FEATURES.V1", zone.CandleFeatureVersion);
            Assert.Equal("P3.SUPPLY_DEMAND.V1", zone.SupplyDemandVersion);
            Assert.Equal("P4.FTB_FRESHNESS.V1", zone.FreshnessVersion);
            Assert.Equal(1, zone.AtrPeriod);
            Assert.Equal(1, zone.AtrPercentileLookback);
            Assert.Equal(3, zone.MaximumBaseCandles);
            Assert.Equal(1m, zone.BaseMaxRangeAtr);
            Assert.Equal(0.5m, zone.BaseMaxBodyRange);
            Assert.Equal(0.5m, zone.LegMinBodyAtr);
            Assert.Collection(
                zone.Events,
                active => Assert.Equal(ZoneFreshnessEventKind.Activated, active.Kind),
                touch => Assert.Equal(ZoneFreshnessEventKind.FirstTouch, touch.Kind));
        }

        await using var connection = new NpgsqlConnection(fixture.DatabaseConnectionString);
        await connection.OpenAsync(CancellationToken.None);
        await using var update = new NpgsqlCommand(
            "UPDATE zone_events SET age_bars = age_bars + 1",
            connection);
        var exception = await Assert.ThrowsAsync<PostgresException>(
            () => update.ExecuteNonQueryAsync(CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.RaiseException, exception.SqlState);

        await using var delete = new NpgsqlCommand("DELETE FROM zone_events", connection);
        var deleteException = await Assert.ThrowsAsync<PostgresException>(
            () => delete.ExecuteNonQueryAsync(CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.RaiseException, deleteException.SqlState);
    }

    [Fact]
    public async Task SaveAsync_DifferentDetectorConfigurationCreatesDistinctDerivedZone()
    {
        var instrumentId = Guid.NewGuid();
        var instrument = new Instrument("BINANCE", "P4ETHUSDT", "ETH", "USDT", "SPOT");
        var candles = CreateCandles(instrument,
            (9m, 10m, 4m, 5m),
            (7m, 10m, 6m, 8m),
            (8m, 14m, 7m, 13m));

        await using (var setup = fixture.CreateContext())
        {
            setup.Instruments.Add(InstrumentEntity.FromDomain(instrument, instrumentId));
            await setup.SaveChangesAsync(CancellationToken.None);
        }

        await using (var write = fixture.CreateContext())
        {
            var repository = new ZoneFreshnessRepository(write);
            await repository.SaveAsync(
                instrumentId,
                ZoneFreshnessAnalyzer.Analyze(
                    candles,
                    new SupplyDemandOptions(new CandleFeatureOptions(1, 1), maximumBaseCandles: 3)),
                CancellationToken.None);
            await repository.SaveAsync(
                instrumentId,
                ZoneFreshnessAnalyzer.Analyze(
                    candles,
                    new SupplyDemandOptions(new CandleFeatureOptions(1, 1), maximumBaseCandles: 4)),
                CancellationToken.None);
        }

        await using var read = fixture.CreateContext();
        var persisted = await new ZoneFreshnessRepository(read).LoadAsync(
            instrumentId,
            Timeframe.M15,
            new DataProviderId("BINANCE"),
            CancellationToken.None);

        Assert.Equal([3, 4], persisted.Select(zone => zone.MaximumBaseCandles).Order());
    }

    private static readonly DateTimeOffset Start =
        new(2026, 2, 1, 0, 0, 0, TimeSpan.Zero);

    private static Candle[] CreateCandles(
        Instrument instrument,
        params (decimal Open, decimal High, decimal Low, decimal Close)[] values) =>
        values.Select((value, index) =>
        {
            var openTime = Start.AddMinutes(index * 15);
            return new Candle(
                instrument,
                Timeframe.M15,
                openTime,
                openTime.AddMinutes(15),
                value.Open,
                value.High,
                value.Low,
                value.Close,
                1m,
                new DataProviderId("BINANCE"),
                "V1");
        }).ToArray();
}
