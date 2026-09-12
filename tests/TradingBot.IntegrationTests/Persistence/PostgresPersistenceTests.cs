using Microsoft.EntityFrameworkCore;
using Npgsql;
using TradingBot.Domain;
using TradingBot.Infrastructure.Persistence;

namespace TradingBot.IntegrationTests.Persistence;

[Collection(PostgresCollection.Name)]
public sealed class PostgresPersistenceTests(PostgresDatabaseFixture fixture)
{
    [Fact]
    public async Task Migration_CreatesCurrentSchemaWithRequiredIndexes()
    {
        await using var connection = new NpgsqlConnection(fixture.DatabaseConnectionString);
        await connection.OpenAsync(CancellationToken.None);

        const string tableSql =
            "SELECT table_name FROM information_schema.tables " +
            "WHERE table_schema = 'public' AND table_type = 'BASE TABLE' ORDER BY table_name";
        await using var tableCommand = new NpgsqlCommand(tableSql, connection);
        await using var reader = await tableCommand.ExecuteReaderAsync(CancellationToken.None);
        var tables = new List<string>();
        while (await reader.ReadAsync(CancellationToken.None))
        {
            tables.Add(reader.GetString(0));
        }

        Assert.Equal(5, tables.Count);
        Assert.Contains("__EFMigrationsHistory", tables);
        Assert.Contains("candles", tables);
        Assert.Contains("instruments", tables);
        Assert.Contains("zone_events", tables);
        Assert.Contains("supply_demand_zones", tables);
        await reader.CloseAsync();

        const string indexSql =
            "SELECT indexname FROM pg_indexes WHERE schemaname = 'public' ORDER BY indexname";
        await using var indexCommand = new NpgsqlCommand(indexSql, connection);
        await using var indexReader = await indexCommand.ExecuteReaderAsync(CancellationToken.None);
        var indexes = new List<string>();
        while (await indexReader.ReadAsync(CancellationToken.None))
        {
            indexes.Add(indexReader.GetString(0));
        }

        Assert.Contains("ix_candles_instrument_timeframe_open_time", indexes);
        Assert.Contains("ux_candles_identity_provider", indexes);
        Assert.Contains("ux_instruments_identity", indexes);
        Assert.Contains("ix_zone_events_timeline", indexes);
        Assert.Contains("ix_supply_demand_zones_stream_confirmation", indexes);
        Assert.Contains("ux_zone_events_identity", indexes);
        Assert.Contains("ux_supply_demand_zones_identity_configuration", indexes);
    }

    [Fact]
    public async Task CandlePersistence_RoundTripsUtcAndDatabaseRejectsDuplicateIdentity()
    {
        var instrumentId = Guid.NewGuid();
        var domainInstrument = new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT");
        var instrument = InstrumentEntity.FromDomain(domainInstrument, instrumentId);
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var domainCandle = new Candle(
            domainInstrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            100m,
            105m,
            95m,
            102m,
            12.5m,
            new DataProviderId("BINANCE"),
            "V1");

        await using (var writeContext = fixture.CreateContext())
        {
            writeContext.Instruments.Add(instrument);
            writeContext.Candles.Add(CandleEntity.FromDomain(domainCandle, instrument));
            await writeContext.SaveChangesAsync(CancellationToken.None);
        }

        await using (var readContext = fixture.CreateContext())
        {
            var persisted = await readContext.Candles.AsNoTracking().SingleAsync(CancellationToken.None);
            Assert.Equal(openTime, persisted.OpenTimeUtc);
            Assert.Equal(TimeSpan.Zero, persisted.OpenTimeUtc.Offset);
            Assert.Equal(openTime.AddMinutes(15), persisted.CloseTimeUtc);
            Assert.Equal(12.5m, persisted.Volume);
            Assert.NotEqual(default, persisted.IngestedAtUtc);
        }

        await using var duplicateContext = fixture.CreateContext();
        duplicateContext.Instruments.Attach(instrument);
        duplicateContext.Candles.Add(CandleEntity.FromDomain(domainCandle, instrument));
        var exception = await Assert.ThrowsAsync<DbUpdateException>(
            () => duplicateContext.SaveChangesAsync(CancellationToken.None));
        var postgres = Assert.IsType<PostgresException>(exception.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, postgres.SqlState);
        Assert.Equal("ux_candles_identity_provider", postgres.ConstraintName);
    }

    [Fact]
    public async Task RawCandleTable_RejectsBulkUpdateAndDeleteBypasses()
    {
        await using var context = fixture.CreateContext();
        var domainInstrument = new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT");
        var instrument = InstrumentEntity.FromDomain(domainInstrument, Guid.NewGuid());
        var openTime = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero);
        var candle = new Candle(
            domainInstrument,
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            200m,
            205m,
            195m,
            202m,
            2m,
            new DataProviderId("BINANCE"),
            "V1");
        context.Instruments.Add(instrument);
        context.Candles.Add(CandleEntity.FromDomain(candle, instrument));
        await context.SaveChangesAsync(CancellationToken.None);

        var update = await Assert.ThrowsAsync<PostgresException>(
            () => context.Candles.ExecuteUpdateAsync(
                setters => setters.SetProperty(candle => candle.Close, candle => candle.Close + 1m),
                CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.RaiseException, update.SqlState);

        var delete = await Assert.ThrowsAsync<PostgresException>(
            () => context.Candles.ExecuteDeleteAsync(CancellationToken.None));
        Assert.Equal(PostgresErrorCodes.RaiseException, delete.SqlState);
    }

    [Fact]
    public async Task Harness_CreateMigrateAndDispose_DropsItsIsolatedDatabase()
    {
        await using var isolated = new PostgresDatabaseHarness(fixture.AdminConnectionString);
        await isolated.InitializeAsync(CancellationToken.None);
        var databaseName = isolated.DatabaseName;

        Assert.True(await isolated.DatabaseExistsAsync(databaseName, CancellationToken.None));

        await isolated.DisposeAsync();

        Assert.False(await isolated.DatabaseExistsAsync(databaseName, CancellationToken.None));
    }
}
