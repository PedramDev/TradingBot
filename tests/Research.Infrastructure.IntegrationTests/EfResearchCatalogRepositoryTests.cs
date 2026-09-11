using Microsoft.EntityFrameworkCore;
using Research.Contracts;
using Research.Domain.Foundation;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Repositories;

namespace Research.Infrastructure.IntegrationTests;

public sealed class EfResearchCatalogRepositoryTests
{
    [PostgresFact]
    public async Task SaveFoundationAsync_WhenIdenticalBundleIsConcurrent_PersistsOneGraph()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var source = new ResearchSource(
            Guid.NewGuid(), "Concurrent archive", "MarketData", "provider://concurrent", "r1",
            "SHA-256", new string('d', 64), now);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "Concurrent persistence is idempotent.", ResearchClaimStatus.Proposed, now);
        var definition = new StrategyDefinition(Guid.NewGuid(), "CONCURRENT-FOUNDATION", "Fixture", now);
        var version = new StrategyVersion(
            Guid.NewGuid(), definition.StrategyDefinitionId, 1, "{\"rule\":\"fixture\"}", new string('e', 64), now);
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), source.SourceId, "concurrent", "v1", "BTCUSDT", "M15", now, now.AddDays(1), 96,
            "{\"count\":96}", "SHA-256", new string('f', 64), now);
        var experiment = new Experiment(
            Guid.NewGuid(), claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "Concurrent", "Verify idempotency.", "{}", now);
        var bundle = new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = 0;

        async Task SaveOnceAsync()
        {
            if (Interlocked.Increment(ref ready) == 2)
            {
                release.SetResult();
            }
            await release.Task;
            await using var context = new ResearchDbContext(options);
            await new EfResearchCatalogRepository(context).SaveFoundationAsync(bundle, CancellationToken.None);
        }

        await Task.WhenAll(SaveOnceAsync(), SaveOnceAsync());

        await using var verification = new ResearchDbContext(options);
        Assert.Equal(1, await verification.Experiments.CountAsync(CancellationToken.None));
    }

    [PostgresFact]
    public async Task SaveFoundationAsync_WhenBundleIsRetried_PersistsOneAuditableGraph()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var source = new ResearchSource(
            Guid.NewGuid(), "Archive", "MarketData", "provider://archive", "r1",
            "SHA-256", new string('a', 64), now);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "Confirmation improves pivot quality.", ResearchClaimStatus.Proposed, now);
        var definition = new StrategyDefinition(Guid.NewGuid(), "JT-PIVOT-001", "Pivot detector", now);
        var version = new StrategyVersion(
            Guid.NewGuid(), definition.StrategyDefinitionId, 1, "{\"rule\":\"pivot\"}", new string('b', 64), now);
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), source.SourceId, "btc", "v1", "BTCUSDT", "M15", now, now.AddDays(1), 96,
            "{\"count\":96}", "SHA-256", new string('c', 64), now);
        var experiment = new Experiment(
            Guid.NewGuid(), claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "Ablation", "Compare confirmation variants.", "{\"variants\":[\"base\",\"macd\"]}", now);
        var bundle = new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment);
        var repository = new EfResearchCatalogRepository(context);

        await repository.SaveFoundationAsync(bundle, CancellationToken.None);
        await repository.SaveFoundationAsync(bundle, CancellationToken.None);

        Assert.Equal(1, await context.ResearchSources.CountAsync());
        Assert.Equal(1, await context.ResearchClaims.CountAsync());
        Assert.Equal(1, await context.StrategyDefinitions.CountAsync());
        Assert.Equal(1, await context.StrategyVersions.CountAsync());
        Assert.Equal(1, await context.DatasetDefinitions.CountAsync());
        Assert.Equal(1, await context.Experiments.CountAsync());
    }
}
