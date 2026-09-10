using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TradingBot.Domain;
using TradingBot.Infrastructure.Persistence;
using TradingBot.Infrastructure.Testing;

namespace TradingBot.UnitTests.Infrastructure;

public sealed class PersistenceModelAndSafetyTests
{
    [Fact]
    public void Model_ContainsOnlyP0TablesWithRequiredUniquenessAndQueryIndex()
    {
        using var context = CreateContext();
        var model = context.GetService<IDesignTimeModel>().Model;
        var instrument = model.FindEntityType(typeof(InstrumentEntity));
        var candle = model.FindEntityType(typeof(CandleEntity));

        Assert.NotNull(instrument);
        Assert.Equal("instruments", instrument.GetTableName());
        Assert.Contains(
            instrument.GetIndexes(),
            index => index.IsUnique && PropertyNames(index).SequenceEqual(["Venue", "Symbol", "InstrumentType"]));
        Assert.Contains(
            instrument.GetCheckConstraints(),
            constraint => constraint.Name == "ck_instruments_identifiers");

        Assert.NotNull(candle);
        Assert.Equal("candles", candle.GetTableName());
        Assert.Contains(
            candle.GetIndexes(),
            index => index.IsUnique &&
                     PropertyNames(index).SequenceEqual(["InstrumentId", "TimeframeMinutes", "OpenTimeUtc", "Provider"]));
        Assert.Contains(
            candle.GetIndexes(),
            index => !index.IsUnique &&
                     PropertyNames(index).SequenceEqual(["InstrumentId", "TimeframeMinutes", "OpenTimeUtc"]));
        Assert.Contains(
            candle.GetCheckConstraints(),
            constraint => constraint.Name == "ck_candles_duration_matches_timeframe");
        Assert.Contains(
            candle.GetCheckConstraints(),
            constraint => constraint.Name == "ck_candles_provenance");
        Assert.Equal(
            DeleteBehavior.Restrict,
            candle.GetForeignKeys().Single().DeleteBehavior);
    }

    [Fact]
    public void CandleEntity_FromDomain_PreservesProvenanceAndUtcValues()
    {
        var instrumentId = Guid.Parse("5e678999-c29e-4c7c-b4ae-74c479dad23b");
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var domain = new Candle(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            100m,
            105m,
            95m,
            102m,
            1m,
            new DataProviderId("BINANCE"),
            "V1");

        var instrument = InstrumentEntity.FromDomain(domain.Instrument, instrumentId);
        var entity = CandleEntity.FromDomain(domain, instrument);

        Assert.Equal(instrumentId, entity.InstrumentId);
        Assert.Equal(15, entity.TimeframeMinutes);
        Assert.Equal(openTime, entity.OpenTimeUtc);
        Assert.Equal(openTime.AddMinutes(15), entity.CloseTimeUtc);
        Assert.Equal("BINANCE", entity.Provider);
        Assert.Equal("V1", entity.SourceVersion);
    }

    [Theory]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public void SaveChanges_WhenRawCandleWouldBeMutated_RejectsIt(EntityState state)
    {
        using var context = CreateContext();
        var instrument = InstrumentEntity.FromDomain(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Guid.Parse("5e678999-c29e-4c7c-b4ae-74c479dad23b"));
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new Candle(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            100m,
            105m,
            95m,
            102m,
            1m,
            new DataProviderId("BINANCE"));
        var entity = CandleEntity.FromDomain(candle, instrument);
        context.Entry(entity).Property(candleEntity => candleEntity.Id).CurrentValue = 1;
        context.Attach(entity);
        context.Entry(entity).State = state;

        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SaveChanges_WhenTrackedCandleValueChanged_DetectsAndRejectsIt(bool useAsync)
    {
        using var context = CreateContext();
        var instrument = InstrumentEntity.FromDomain(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Guid.Parse("5e678999-c29e-4c7c-b4ae-74c479dad23b"));
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new Candle(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            100m,
            105m,
            95m,
            102m,
            1m,
            new DataProviderId("BINANCE"));
        var entity = CandleEntity.FromDomain(candle, instrument);
        var entry = context.Entry(entity);
        entry.Property(candleEntity => candleEntity.Id).CurrentValue = 1;
        context.Attach(entity);
        context.ChangeTracker.AutoDetectChangesEnabled = false;
        typeof(CandleEntity).GetProperty(nameof(CandleEntity.Close))!.SetValue(entity, 103m);
        Assert.Equal(EntityState.Unchanged, entry.State);

        if (useAsync)
        {
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => context.SaveChangesAsync(CancellationToken.None));
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
        }
    }

    [Fact]
    public void PersistenceEntities_DoNotExposePublicConstructionOrMutation()
    {
        Assert.Empty(typeof(InstrumentEntity).GetConstructors());
        Assert.Empty(typeof(CandleEntity).GetConstructors());
        Assert.All(
            typeof(InstrumentEntity).GetProperties(),
            property => Assert.False(property.SetMethod?.IsPublic ?? false));
        Assert.All(
            typeof(CandleEntity).GetProperties(),
            property => Assert.False(property.SetMethod?.IsPublic ?? false));
    }

    [Fact]
    public void CandleEntity_FromDomain_WhenInstrumentAssociationIsWrong_RejectsIt()
    {
        var openTime = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var candle = new Candle(
            new Instrument("BINANCE", "BTCUSDT", "BTC", "USDT", "SPOT"),
            Timeframe.M15,
            openTime,
            openTime.AddMinutes(15),
            100m,
            105m,
            95m,
            102m,
            1m,
            new DataProviderId("BINANCE"));
        var wrongInstrument = InstrumentEntity.FromDomain(
            new Instrument("BINANCE", "ETHUSDT", "ETH", "USDT", "SPOT"),
            Guid.Parse("fa8ab9bb-02f7-4aca-a11a-744f891c34f8"));

        Assert.Throws<ArgumentException>(() => CandleEntity.FromDomain(candle, wrongInstrument));
    }

    [Theory]
    [InlineData("tradingbot_dev")]
    [InlineData("postgres")]
    [InlineData("tradingbot_test_")]
    [InlineData("TRADINGBOT_TEST_abc")]
    [InlineData("tradingbot_test_abc-def")]
    [InlineData("production")]
    public void ValidateDatabaseName_WhenNameIsUnsafe_RejectsIt(string databaseName)
    {
        Assert.Throws<InvalidOperationException>(
            () => PostgresTestDatabaseGuard.ValidateDatabaseName(databaseName));
    }

    [Fact]
    public void CreateDatabaseName_AlwaysProducesSafeUniqueConvention()
    {
        var first = PostgresTestDatabaseGuard.CreateDatabaseName();
        var second = PostgresTestDatabaseGuard.CreateDatabaseName();

        PostgresTestDatabaseGuard.ValidateDatabaseName(first);
        PostgresTestDatabaseGuard.ValidateDatabaseName(second);
        Assert.StartsWith("tradingbot_test_", first, StringComparison.Ordinal);
        Assert.NotEqual(first, second);
    }

    [Theory]
    [InlineData("Host=db.example.com;Database=postgres;Username=tester")]
    [InlineData("Host=localhost;Database=tradingbot_dev;Username=tester")]
    [InlineData("Host=localhost;Database=tradingbot_test_existing;Username=tester")]
    public void ValidateAdminConnection_WhenTargetIsNotLocalAdminDatabase_RejectsIt(string connectionString)
    {
        Assert.Throws<InvalidOperationException>(
            () => PostgresTestDatabaseGuard.ValidateAdminConnection(connectionString));
    }

    [Fact]
    public void ValidateAdminConnection_WhenLocalPostgresAdminTarget_AcceptsItWithoutReturningSecrets()
    {
        const string connectionString =
            "Host=localhost;Port=5432;Database=postgres;Username=tester";

        PostgresTestDatabaseGuard.ValidateAdminConnection(connectionString);
    }

    [Fact]
    public void AddTradingBotPersistence_UsesCanonicalTradingBotDbConnectionString()
    {
        const string connectionString =
            "Host=localhost;Port=5432;Database=trading_bot;Username=trading_bot;Pooling=true";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TradingBotDb"] = connectionString,
            })
            .Build();
        var services = new ServiceCollection();

        services.AddTradingBotPersistence(configuration);

        using var provider = services.BuildServiceProvider();
        using var context = provider.GetRequiredService<TradingBotDbContext>();
        Assert.Equal(connectionString, context.Database.GetConnectionString());
    }

    [Fact]
    public void AddTradingBotPersistence_WhenTradingBotDbConnectionIsMissing_RejectsConfiguration()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(
            () => services.AddTradingBotPersistence(configuration));
    }

    [Fact]
    public void AddTradingBotPersistence_WhenOnlyLegacyTradingBotConnectionExists_RejectsConfiguration()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:TradingBot"] =
                    "Host=localhost;Port=5432;Database=legacy;Username=legacy",
            })
            .Build();
        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(
            () => services.AddTradingBotPersistence(configuration));
    }

    private static TradingBotDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<TradingBotDbContext>()
            .UseNpgsql("Host=localhost;Database=metadata_only")
            .Options;
        return new TradingBotDbContext(options);
    }

    private static string[] PropertyNames(IReadOnlyIndex index) =>
        index.Properties.Select(property => property.Name).ToArray();
}
