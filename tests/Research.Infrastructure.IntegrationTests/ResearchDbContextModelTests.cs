using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Research.Infrastructure.Persistence;

namespace Research.Infrastructure.IntegrationTests;

public sealed class ResearchDbContextModelTests
{
    private const string TradingBotConnectionVariable = "ConnectionStrings__TradingBotDb";

    [Fact]
    public void Model_MapsResearchRunPivotOutcomeMetricAndCandleTables()
    {
        var connectionString = new Npgsql.NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Database = "metadata_only"
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<ResearchDbContext>()
            .UseNpgsql(connectionString)
            .Options;
        using var context = new ResearchDbContext(options);

        var tableNames = context.Model.GetEntityTypes().Select(type => type.GetTableName()).ToHashSet();

        Assert.Contains("candles", tableNames);
        Assert.Contains("backtest_runs", tableNames);
        Assert.Contains("pivot_events", tableNames);
        Assert.Contains("trade_outcomes", tableNames);
        Assert.Contains("backtest_metrics", tableNames);
        Assert.Contains("research_sources", tableNames);
        Assert.Contains("research_claims", tableNames);
        Assert.Contains("strategy_definitions", tableNames);
        Assert.Contains("strategy_versions", tableNames);
        Assert.Contains("dataset_definitions", tableNames);
        Assert.Contains("experiments", tableNames);
        Assert.Contains("backtest_trades", tableNames);
        Assert.Contains("metric_values", tableNames);
        Assert.Contains("validation_results", tableNames);

        Assert.All(
            context.Model.GetEntityTypes(),
            entityType => Assert.Equal("research", entityType.GetSchema()));

        var runProperties = context.Model.FindEntityType(typeof(Research.Infrastructure.Persistence.Entities.BacktestRunEntity))!
            .GetProperties()
            .Select(property => property.Name)
            .ToHashSet();
        Assert.Contains("LifecycleStatus", runProperties);
        Assert.Contains("LiveEligible", runProperties);

        var pivotType = context.Model.FindEntityType(typeof(Research.Infrastructure.Persistence.Entities.PivotEventEntity))!;
        Assert.Equal(["RunId", "PivotId"], pivotType.FindPrimaryKey()!.Properties.Select(property => property.Name));
        var designModel = context.GetService<IDesignTimeModel>().Model;
        Assert.NotEmpty(designModel.FindEntityType(typeof(Research.Infrastructure.Persistence.Entities.ResearchCandleEntity))!.GetCheckConstraints());
    }

    [Fact]
    public void DesignFactory_UsesNamedTradingBotConnectionStringWithoutAddingSearchPath()
    {
        var original = Environment.GetEnvironmentVariable(TradingBotConnectionVariable);
        const string connectionString = "Host=localhost;Database=trading_bot;Username=postgres";

        try
        {
            Environment.SetEnvironmentVariable(TradingBotConnectionVariable, connectionString);

            using var context = new ResearchDbContextDesignFactory().CreateDbContext([]);
            var configured = new Npgsql.NpgsqlConnectionStringBuilder(context.Database.GetConnectionString());

            Assert.Equal("trading_bot", configured.Database);
            Assert.True(string.IsNullOrWhiteSpace(configured.SearchPath));
        }
        finally
        {
            Environment.SetEnvironmentVariable(TradingBotConnectionVariable, original);
        }
    }

    [Theory]
    [InlineData("tradingbot_dev")]
    [InlineData("postgres")]
    [InlineData("production")]
    [InlineData("tradingbot_test_")]
    public void TestDatabaseGuard_RejectsUnsafeDatabaseName(string databaseName)
    {
        Assert.Throws<ArgumentException>(() => TestDatabaseNameGuard.EnsureSafe(databaseName));
    }

    [Fact]
    public void TestDatabaseGuard_AcceptsGeneratedTestDatabaseName()
    {
        TestDatabaseNameGuard.EnsureSafe("tradingbot_test_0123456789abcdef");
    }
}
