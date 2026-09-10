using Microsoft.EntityFrameworkCore;
using Research.Infrastructure.Persistence;

namespace Research.Infrastructure.IntegrationTests;

public sealed class ResearchDbContextModelTests
{
    [Fact]
    public void Model_MapsResearchRunPivotOutcomeMetricAndCandleTables()
    {
        var options = new DbContextOptionsBuilder<ResearchDbContext>()
            .UseNpgsql("Host=localhost;Database=metadata_only;Username=unused;Password=unused")
            .Options;
        using var context = new ResearchDbContext(options);

        var tableNames = context.Model.GetEntityTypes().Select(type => type.GetTableName()).ToHashSet();

        Assert.Contains("candles", tableNames);
        Assert.Contains("backtest_runs", tableNames);
        Assert.Contains("pivot_events", tableNames);
        Assert.Contains("trade_outcomes", tableNames);
        Assert.Contains("backtest_metrics", tableNames);

        var runProperties = context.Model.FindEntityType(typeof(Research.Infrastructure.Persistence.Entities.BacktestRunEntity))!
            .GetProperties()
            .Select(property => property.Name)
            .ToHashSet();
        Assert.Contains("LifecycleStatus", runProperties);
        Assert.Contains("LiveEligible", runProperties);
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
