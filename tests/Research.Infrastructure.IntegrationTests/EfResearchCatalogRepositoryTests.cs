using Microsoft.EntityFrameworkCore;
using Research.Contracts;
using Research.Domain.Foundation;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Repositories;

namespace Research.Infrastructure.IntegrationTests;

public sealed class EfResearchCatalogRepositoryTests
{
    [PostgresFact]
    public async Task AttachExperimentToAcceptedDatasetAsync_WhenIdenticalBundleIsConcurrent_PersistsOneGraph()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var now = new DateTimeOffset(2026, 9, 14, 17, 32, 59, TimeSpan.Zero);
        var datasetSourceId = Guid.NewGuid();
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), datasetSourceId, "accepted", "accepted-v1", "XAUTUSDT", "M15",
            now.AddMonths(-3), now, 1, "{\"count\":1}", "SHA-256", new string('b', 64), now);
        await using (var seed = new ResearchDbContext(options))
        {
            seed.ResearchSources.Add(new Research.Infrastructure.Persistence.Entities.ResearchSourceEntity
            {
                SourceId = datasetSourceId,
                Name = "Accepted archive",
                SourceType = "MarketDataArchive",
                Reference = "provider://concurrent-accepted",
                Revision = "v1",
                HashAlgorithm = "SHA-256",
                ContentHash = new string('a', 64),
                RetrievedAtUtc = now
            });
            seed.DatasetDefinitions.Add(new Research.Infrastructure.Persistence.Entities.DatasetDefinitionEntity
            {
                DatasetDefinitionId = dataset.DatasetDefinitionId,
                SourceId = dataset.SourceId,
                Name = dataset.Name,
                Version = dataset.Version,
                Symbol = dataset.Symbol,
                Timeframe = dataset.Timeframe,
                FromUtc = dataset.FromUtc,
                ToUtc = dataset.ToUtc,
                CandleCount = dataset.CandleCount,
                CanonicalManifestJson = dataset.CanonicalManifestJson,
                HashAlgorithm = dataset.HashAlgorithm,
                ContentHash = dataset.ContentHash,
                CreatedAtUtc = dataset.CreatedAtUtc
            });
            await seed.SaveChangesAsync();
        }

        var bundle = CreateAttachedBundle(dataset, now);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = 0;
        async Task AttachOnceAsync()
        {
            if (Interlocked.Increment(ref ready) == 2) release.SetResult();
            await release.Task;
            await using var context = new ResearchDbContext(options);
            await new EfResearchCatalogRepository(context)
                .AttachExperimentToAcceptedDatasetAsync(bundle, CancellationToken.None);
        }

        await Task.WhenAll(AttachOnceAsync(), AttachOnceAsync());

        await using var verification = new ResearchDbContext(options);
        Assert.Single(await verification.Experiments.ToListAsync());
        Assert.Equal(2, await verification.ResearchSources.CountAsync());
    }

    [PostgresFact]
    public async Task AttachExperimentToAcceptedDatasetAsync_WhenDatasetAlreadyExists_IsIdempotent()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var now = new DateTimeOffset(2026, 9, 14, 17, 32, 59, TimeSpan.Zero);
        var datasetSource = new ResearchSource(
            Guid.NewGuid(), "Accepted archive", "MarketDataArchive", "provider://accepted", "v1",
            "SHA-256", new string('a', 64), now);
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), datasetSource.SourceId, "accepted", "accepted-v1", "XAUTUSDT", "M15",
            now.AddMonths(-3), now, 1, "{\"count\":1}", "SHA-256", new string('b', 64), now);
        await using (var seed = new ResearchDbContext(options))
        {
            seed.ResearchSources.Add(new Research.Infrastructure.Persistence.Entities.ResearchSourceEntity
            {
                SourceId = datasetSource.SourceId,
                Name = datasetSource.Name,
                SourceType = datasetSource.SourceType,
                Reference = datasetSource.Reference,
                Revision = datasetSource.Revision,
                HashAlgorithm = datasetSource.HashAlgorithm,
                ContentHash = datasetSource.ContentHash,
                RetrievedAtUtc = datasetSource.RetrievedAtUtc
            });
            seed.DatasetDefinitions.Add(new Research.Infrastructure.Persistence.Entities.DatasetDefinitionEntity
            {
                DatasetDefinitionId = dataset.DatasetDefinitionId,
                SourceId = dataset.SourceId,
                Name = dataset.Name,
                Version = dataset.Version,
                Symbol = dataset.Symbol,
                Timeframe = dataset.Timeframe,
                FromUtc = dataset.FromUtc,
                ToUtc = dataset.ToUtc,
                CandleCount = dataset.CandleCount,
                CanonicalManifestJson = dataset.CanonicalManifestJson,
                HashAlgorithm = dataset.HashAlgorithm,
                ContentHash = dataset.ContentHash,
                CreatedAtUtc = dataset.CreatedAtUtc
            });
            await seed.SaveChangesAsync();
        }

        var bundle = CreateAttachedBundle(dataset, now);
        await using (var first = new ResearchDbContext(options))
        {
            await new EfResearchCatalogRepository(first)
                .AttachExperimentToAcceptedDatasetAsync(bundle, CancellationToken.None);
        }
        await using (var retry = new ResearchDbContext(options))
        {
            await new EfResearchCatalogRepository(retry)
                .AttachExperimentToAcceptedDatasetAsync(bundle, CancellationToken.None);
        }

        await using var verification = new ResearchDbContext(options);
        Assert.Equal(2, await verification.ResearchSources.CountAsync());
        Assert.Single(await verification.DatasetDefinitions.ToListAsync());
        Assert.Single(await verification.ResearchClaims.ToListAsync());
        Assert.Single(await verification.StrategyDefinitions.ToListAsync());
        Assert.Single(await verification.StrategyVersions.ToListAsync());
        Assert.Single(await verification.Experiments.ToListAsync());
    }

    [PostgresFact]
    public async Task AttachExperimentToAcceptedDatasetAsync_WhenExistingDatasetDiffers_FailsClosed()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var now = new DateTimeOffset(2026, 9, 14, 17, 32, 59, TimeSpan.Zero);
        var datasetSourceId = Guid.NewGuid();
        context.ResearchSources.Add(new Research.Infrastructure.Persistence.Entities.ResearchSourceEntity
        {
            SourceId = datasetSourceId,
            Name = "Accepted archive",
            SourceType = "MarketDataArchive",
            Reference = "provider://accepted",
            Revision = "v1",
            HashAlgorithm = "SHA-256",
            ContentHash = new string('a', 64),
            RetrievedAtUtc = now
        });
        var expectedDataset = new DatasetDefinition(
            Guid.NewGuid(), datasetSourceId, "accepted", "accepted-v1", "XAUTUSDT", "M15",
            now.AddMonths(-3), now, 1, "{\"count\":1}", "SHA-256", new string('b', 64), now);
        context.DatasetDefinitions.Add(new Research.Infrastructure.Persistence.Entities.DatasetDefinitionEntity
        {
            DatasetDefinitionId = expectedDataset.DatasetDefinitionId,
            SourceId = expectedDataset.SourceId,
            Name = expectedDataset.Name,
            Version = expectedDataset.Version,
            Symbol = expectedDataset.Symbol,
            Timeframe = expectedDataset.Timeframe,
            FromUtc = expectedDataset.FromUtc,
            ToUtc = expectedDataset.ToUtc,
            CandleCount = 2,
            CanonicalManifestJson = expectedDataset.CanonicalManifestJson,
            HashAlgorithm = expectedDataset.HashAlgorithm,
            ContentHash = expectedDataset.ContentHash,
            CreatedAtUtc = expectedDataset.CreatedAtUtc
        });
        await context.SaveChangesAsync();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new EfResearchCatalogRepository(context)
                .AttachExperimentToAcceptedDatasetAsync(CreateAttachedBundle(expectedDataset, now), CancellationToken.None));

        Assert.Contains("dataset", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await context.Experiments.ToListAsync());
    }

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

    [PostgresFact]
    public async Task SetClaimStatusAsync_WhenDecisionIsRetried_PersistsOneTerminalTransition()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var source = new ResearchSource(
            Guid.NewGuid(), "Approval", "OwnerApproval", "owner://approval", "v1",
            "SHA-256", new string('a', 64), now);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "Validation contains evidence.", ResearchClaimStatus.Proposed, now);
        var definition = new StrategyDefinition(Guid.NewGuid(), "CLAIM-STATUS-TEST", "Fixture", now);
        var version = new StrategyVersion(
            Guid.NewGuid(), definition.StrategyDefinitionId, 1, "{}", new string('b', 64), now);
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), source.SourceId, "dataset", "v1", "XAUTUSDT", "M15", now, now.AddDays(1), 1,
            "{}", "SHA-256", new string('c', 64), now);
        var experiment = new Experiment(
            Guid.NewGuid(), claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "Claim decision", "Persist terminal claim status.", "{}", now);
        var repository = new EfResearchCatalogRepository(context);
        await repository.SaveFoundationAsync(
            new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment),
            CancellationToken.None);

        await repository.SetClaimStatusAsync(
            claim.ClaimId, ResearchClaimStatus.Proposed, ResearchClaimStatus.Supported, CancellationToken.None);
        await repository.SetClaimStatusAsync(
            claim.ClaimId, ResearchClaimStatus.Proposed, ResearchClaimStatus.Supported, CancellationToken.None);

        Assert.Equal(
            ResearchClaimStatus.Supported,
            await context.ResearchClaims.Where(item => item.ClaimId == claim.ClaimId).Select(item => item.Status).SingleAsync());
    }

    [PostgresFact]
    public async Task SetClaimStatusAsync_WhenFinalStatusIsUndefined_RejectsBeforePersistence()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var repository = new EfResearchCatalogRepository(context);

        await Assert.ThrowsAsync<ArgumentException>(() => repository.SetClaimStatusAsync(
            Guid.NewGuid(),
            ResearchClaimStatus.Proposed,
            (ResearchClaimStatus)int.MaxValue,
            CancellationToken.None));

        Assert.Empty(context.ChangeTracker.Entries());
    }

    [PostgresFact]
    public async Task SaveValidationAsync_WhenEquivalentRetryHasLaterTimestamp_PreservesOriginalResult()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var source = new ResearchSource(
            Guid.NewGuid(), "Approval", "OwnerApproval", "owner://validation", "v1",
            "SHA-256", new string('a', 64), now);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "Validation contains evidence.", ResearchClaimStatus.Proposed, now);
        var definition = new StrategyDefinition(Guid.NewGuid(), "VALIDATION-RETRY", "Fixture", now);
        var version = new StrategyVersion(
            Guid.NewGuid(), definition.StrategyDefinitionId, 1, "{}", new string('b', 64), now);
        var dataset = new DatasetDefinition(
            Guid.NewGuid(), source.SourceId, "dataset", "v1", "XAUTUSDT", "M15", now, now.AddDays(1), 1,
            "{}", "SHA-256", new string('c', 64), now);
        var experiment = new Experiment(
            Guid.NewGuid(), claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "Validation retry", "Preserve the first validation result.", "{}", now);
        var repository = new EfResearchCatalogRepository(context);
        await repository.SaveFoundationAsync(
            new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment),
            CancellationToken.None);
        var runId = Guid.NewGuid();
        context.BacktestRuns.Add(new Research.Infrastructure.Persistence.Entities.BacktestRunEntity
        {
            RunId = runId,
            ExperimentId = experiment.ExperimentId,
            StrategyVersionId = version.StrategyVersionId,
            DatasetDefinitionId = dataset.DatasetDefinitionId,
            IdempotencyKey = "validation-retry",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('d', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            StrategyCode = definition.StrategyCode,
            RulesetVersion = version.Version,
            DatasetVersion = dataset.Version,
            FeatureVersion = "feature-v1",
            ParametersJson = "{}",
            Symbol = dataset.Symbol,
            Timeframe = dataset.Timeframe,
            FromUtc = dataset.FromUtc,
            ToUtc = dataset.ToUtc,
            StartedAtUtc = now,
            CompletedAtUtc = now.AddMinutes(1),
            Status = Research.Domain.Runs.BacktestRunStatus.Completed,
            LifecycleStatus = "Research",
            LiveEligible = false,
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = Research.Domain.Backtesting.IntrabarAmbiguityPolicy.StopFirst
        });
        await context.SaveChangesAsync();
        var validationId = Guid.NewGuid();
        var first = new ValidationResult(
            validationId, experiment.ExperimentId, runId, "HOLDOUT", ValidationDecision.Passed,
            now, now.AddHours(12), now.AddHours(12), now.AddDays(1), "{\"count\":1}", new string('d', 64),
            now.AddMinutes(1));
        var retry = first with { CreatedAtUtc = now.AddMinutes(2) };

        await repository.SaveValidationAsync(first, CancellationToken.None);
        await repository.SaveValidationAsync(retry, CancellationToken.None);

        var persisted = await context.ValidationResults.AsNoTracking().SingleAsync();
        Assert.Equal(first.CreatedAtUtc, persisted.CreatedAtUtc);
    }

    private static ResearchFoundationBundle CreateAttachedBundle(DatasetDefinition dataset, DateTimeOffset now)
    {
        var source = new ResearchSource(
            Guid.NewGuid(), "Owner-approved specification", "OwnerApproval", "owner-approval:r5", "v1",
            "SHA-256", new string('c', 64), now);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "The validation interval contains a confirmed pivot.",
            ResearchClaimStatus.Proposed, now);
        var definition = new StrategyDefinition(Guid.NewGuid(), "JT-PIVOT-001", "Detector-only", now);
        var version = new StrategyVersion(
            Guid.NewGuid(), definition.StrategyDefinitionId, 1, "{\"mode\":\"DETECTOR_ONLY\"}",
            new string('d', 64), now);
        var experiment = new Experiment(
            Guid.NewGuid(), claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "R5 detector", "Verify confirmed evidence.", "{\"search\":\"NONE\"}", now);
        return new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment);
    }
}
