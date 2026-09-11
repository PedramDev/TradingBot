using Microsoft.EntityFrameworkCore;
using Npgsql;
using Research.Contracts;
using Research.Domain.Metrics;
using Research.Domain.Pivots;
using Research.Domain.Runs;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Persistence.Entities;
using Research.Infrastructure.Repositories;
using Xunit.Sdk;

namespace Research.Infrastructure.IntegrationTests;

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("RESEARCH_TEST_ADMIN_CONNECTION")))
        {
            Skip = "Set RESEARCH_TEST_ADMIN_CONNECTION to a native local PostgreSQL admin connection string.";
        }
    }
}

public sealed class PostgreSqlPersistenceTests
{
    [PostgresFact]
    public async Task MigrateLoadAndPersist_UsesIsolatedNativePostgresDatabase()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(),
            database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
            await AssertResearchSchemaAsync(context);
            context.Candles.AddRange(
                CandleEntity(2, start.AddMinutes(30)),
                CandleEntity(1, start.AddMinutes(15)));
            await context.SaveChangesAsync();
        }

        await using (var context = new ResearchDbContext(options))
        {
            var source = new EfHistoricalCandleSource(context);
            var candles = await source.LoadAsync(
                new CandleRangeRequest("BTCUSDT", "M15", start, start.AddHours(1), "dataset-v1"),
                CancellationToken.None);

            Assert.Equal([1L, 2L], candles.Select(candle => candle.Sequence));
        }

        await using (var context = new ResearchDbContext(options))
        {
            var duplicate = CandleEntity(1, start.AddMinutes(15));
            duplicate.Id = Guid.NewGuid();
            context.Candles.Add(duplicate);
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync(CancellationToken.None));
        }

        var runId = Guid.NewGuid();
        var pivotId = Guid.NewGuid();
        var run = new BacktestRun(
            runId, "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{\"LeftWindow\":3}",
            "BTCUSDT", "M15", start, start.AddHours(1), start, start.AddHours(1), BacktestRunStatus.Completed, null);
        var pivot = new PivotEvent(
            pivotId, "JT-PIVOT-001", 1, "BTCUSDT", "M15", PivotKind.High, PivotLevel.Minor,
            1, 2, start.AddMinutes(15), start.AddMinutes(30), 11m, null, null);
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await using (var context = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [pivot], [], [], metrics),
                CancellationToken.None);
        }

        await using (var context = new ResearchDbContext(options))
        {
            var secondRun = run with { RunId = Guid.NewGuid() };
            await new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(secondRun, [pivot], [], [], metrics),
                CancellationToken.None);
        }

        await using (var context = new ResearchDbContext(options))
        {
            Assert.Equal(2, await context.BacktestRuns.CountAsync(CancellationToken.None));
            Assert.Equal(2, await context.PivotEvents.CountAsync(item => item.PivotId == pivotId, CancellationToken.None));
            Assert.Equal(2, await context.BacktestMetrics.CountAsync(CancellationToken.None));
        }
    }

    private static async Task AssertResearchSchemaAsync(ResearchDbContext context)
    {
        var expectedTables = new[]
        {
            "__EFMigrationsHistory",
            "backtest_metrics",
            "backtest_runs",
            "candles",
            "pivot_events",
            "trade_outcomes"
        };
        const string sql = """
            SELECT table_schema, table_name
            FROM information_schema.tables
            WHERE table_name = ANY (@table_names)
              AND table_schema IN ('public', 'research')
            ORDER BY table_schema, table_name;
            """;

        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.Parameters.Add(new NpgsqlParameter<string[]>("table_names", expectedTables));
        if (command.Connection!.State != System.Data.ConnectionState.Open)
        {
            await command.Connection.OpenAsync();
        }

        var actual = new List<(string Schema, string Table)>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            actual.Add((reader.GetString(0), reader.GetString(1)));
        }

        Assert.Equal(expectedTables, actual.Select(item => item.Table));
        Assert.All(actual, item => Assert.Equal("research", item.Schema));
    }

    private static ResearchCandleEntity CandleEntity(long sequence, DateTimeOffset closeTime) => new()
    {
        Id = Guid.NewGuid(),
        DatasetVersion = "dataset-v1",
        Symbol = "BTCUSDT",
        Timeframe = "M15",
        Sequence = sequence,
        OpenTimeUtc = closeTime.AddMinutes(-15),
        CloseTimeUtc = closeTime,
        Open = 10m,
        High = 11m,
        Low = 9m,
        Close = 10m
    };
}

internal sealed class PostgresTestDatabase : IAsyncDisposable
{
    private readonly string _adminConnectionString;
    private readonly string _databaseName;

    private PostgresTestDatabase(string adminConnectionString, string databaseName, string connectionString)
    {
        _adminConnectionString = adminConnectionString;
        _databaseName = databaseName;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<PostgresTestDatabase> CreateAsync()
    {
        var adminConnectionString = Environment.GetEnvironmentVariable("RESEARCH_TEST_ADMIN_CONNECTION")
            ?? throw SkipException.ForSkip("$XunitDynamicSkip$Set RESEARCH_TEST_ADMIN_CONNECTION.");
        var adminBuilder = new NpgsqlConnectionStringBuilder(adminConnectionString);
        TestDatabaseNameGuard.EnsureLocalHost(adminBuilder.Host);
        var databaseName = $"tradingbot_test_{Guid.NewGuid():N}";
        TestDatabaseNameGuard.EnsureSafe(databaseName);

        await using var admin = new NpgsqlConnection(adminBuilder.ConnectionString);
        await admin.OpenAsync(CancellationToken.None);
        await using var create = new NpgsqlCommand($"CREATE DATABASE \"{databaseName}\"", admin);
        await create.ExecuteNonQueryAsync(CancellationToken.None);

        var testBuilder = new NpgsqlConnectionStringBuilder(adminBuilder.ConnectionString)
        {
            Database = databaseName,
            Pooling = false
        };
        return new PostgresTestDatabase(adminBuilder.ConnectionString, databaseName, testBuilder.ConnectionString);
    }

    public async ValueTask DisposeAsync()
    {
        TestDatabaseNameGuard.EnsureSafe(_databaseName);
        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{_databaseName}\" WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }
}
