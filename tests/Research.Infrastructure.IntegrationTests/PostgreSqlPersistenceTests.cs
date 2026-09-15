using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Research.Application.Backtesting;
using Research.Application.Pivots;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.Foundation;
using Research.Domain.MarketData;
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
    public async Task SaveAsync_WhenR4RatiosAreUndefined_PersistsCompleteNullableMetricSet()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "r4-nullable-metrics",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('4', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, run, start);
        var report = new R4MetricsCalculator().Calculate(
            run.RunId, [], run.FromUtc, run.ToUtc, run.CompletedAtUtc!.Value);

        await using (var writeContext = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(writeContext).SaveAsync(
                new BacktestResult(run, [], [], [], report.Overall) { MetricValues = report.Values },
                CancellationToken.None);
        }

        await using var readContext = new ResearchDbContext(options);
        var persisted = await readContext.MetricValues.AsNoTracking()
            .Where(metric => metric.RunId == run.RunId)
            .ToArrayAsync(CancellationToken.None);
        Assert.Equal(PerformanceMetricDefinitions.Count, persisted.Length);
        Assert.Null(Assert.Single(persisted, metric => metric.Name == "PayoffRatio").Value);
        Assert.Null(Assert.Single(persisted, metric => metric.Name == "ProfitFactor").Value);
    }

    [PostgresFact]
    public async Task InsertMetric_WhenNaturalBreakdownIdentityIsDuplicated_DatabaseRejectsIt()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "r4-metric-identity",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('5', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        const string emptyJson = "{}";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.backtest_runs
                ("RunId", "StrategyCode", "RulesetVersion", "DatasetVersion", "FeatureVersion",
                 "ParametersJson", "Symbol", "Timeframe", "FromUtc", "ToUtc", "StartedAtUtc",
                 "CompletedAtUtc", "Status", "RandomSeed", "LifecycleStatus", "LiveEligible")
            VALUES
                ({run.RunId}, {run.StrategyCode}, {run.RulesetVersion}, {run.DatasetVersion}, {run.FeatureVersion},
                 ({emptyJson})::jsonb, {run.Symbol}, {run.Timeframe}, {run.FromUtc}, {run.ToUtc}, {run.StartedAtUtc},
                 NULL, {"Running"}, NULL, {"Research"}, FALSE)
            """);
        var original = Assert.Single(
            new R4MetricsCalculator().Calculate(run.RunId, [], run.FromUtc, run.ToUtc, run.CompletedAtUtc!.Value).Values,
            metric => metric.Name == "TradeCount");
        MetricValueEntity Entity(Guid id) => new()
        {
            BacktestMetricId = id,
            RunId = original.RunId,
            MetricVersion = original.MetricVersion,
            Name = original.Name,
            Value = original.Value,
            Unit = original.Unit,
            Scope = original.Scope,
            CalculatedAtUtc = original.CalculatedAtUtc
        };
        context.MetricValues.AddRange(Entity(original.BacktestMetricId), Entity(Guid.NewGuid()));

        var error = await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync(CancellationToken.None));
        Assert.Contains(
            EnumerateExceptionChain(error).OfType<PostgresException>(),
            postgres => postgres.SqlState == PostgresErrorCodes.UniqueViolation);
    }

    [PostgresFact]
    public async Task MigrateR4_WhenLegacyMetricIdentitiesOverlap_PreservesLegacyEvidence()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20260912064544_R3PivotReplayIntegrity");
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var runId = Guid.NewGuid();
        const string emptyJson = "{}";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.backtest_runs
                ("RunId", "StrategyCode", "RulesetVersion", "DatasetVersion", "FeatureVersion",
                 "ParametersJson", "Symbol", "Timeframe", "FromUtc", "ToUtc", "StartedAtUtc",
                 "CompletedAtUtc", "Status", "RandomSeed", "LifecycleStatus", "LiveEligible")
            VALUES
                ({runId}, {"JT-PIVOT-001"}, {1}, {"dataset-v1"}, {"pivot-v1"},
                 ({emptyJson})::jsonb, {"BTCUSDT"}, {"M15"}, {start}, {start.AddHours(1)}, {start},
                 NULL, {"Running"}, NULL, {"Research"}, FALSE)
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.metric_values
                ("BacktestMetricId", "RunId", "MetricVersion", "Name", "Value", "Unit", "Scope", "CalculatedAtUtc")
            VALUES
                ({Guid.NewGuid()}, {runId}, {"legacy-v1"}, {"TradeCount"}, {1m}, {"count"}, {"Overall"}, {start}),
                ({Guid.NewGuid()}, {runId}, {"legacy-v1"}, {"TradeCount"}, {2m}, {"count"}, {"Overall"}, {start})
            """);

        await migrator.MigrateAsync();

        Assert.Equal(2, await context.MetricValues.CountAsync(
            metric => metric.RunId == runId && metric.MetricVersion == "legacy-v1",
            CancellationToken.None));
    }

    [PostgresFact]
    public async Task Migrate_WhenLegacyRunExists_PreservesItWithNullableFoundationIdentity()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var runId = Guid.NewGuid();
        var orphanedOutcomeId = Guid.NewGuid();
        const string parametersJson = "{}";

        await using var context = new ResearchDbContext(options);
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync("20260910221005_InitialResearchSchema");
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.backtest_runs
                ("RunId", "StrategyCode", "RulesetVersion", "DatasetVersion", "FeatureVersion",
                 "ParametersJson", "Symbol", "Timeframe", "FromUtc", "ToUtc", "StartedAtUtc",
                 "CompletedAtUtc", "Status", "RandomSeed", "LifecycleStatus", "LiveEligible")
            VALUES
                ({runId}, {"JT-PIVOT-001"}, {1}, {"legacy-dataset"}, {"pivot-v1"},
                {parametersJson}::jsonb, {"BTCUSDT"}, {"M15"}, {start}, {start.AddHours(1)}, {start},
                NULL, {"Running"}, NULL, {"Research"}, FALSE)
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.trade_outcomes
                ("TradeId", "RunId", "ResultR", "MfeR", "MaeR", "EntryTimeUtc", "ExitTimeUtc")
            VALUES
                ({orphanedOutcomeId}, {runId}, {1m}, {1.5m}, {0.2m}, {start.AddMinutes(15)}, {start.AddMinutes(30)})
            """);

        await migrator.MigrateAsync();

        var legacy = await context.BacktestRuns.AsNoTracking().SingleAsync(item => item.RunId == runId);
        Assert.Null(legacy.ExperimentId);
        Assert.Null(legacy.StrategyVersionId);
        Assert.Null(legacy.DatasetDefinitionId);
        Assert.Null(legacy.IdempotencyKey);
        Assert.Null(legacy.CanonicalConfigurationJson);
        Assert.Null(legacy.ConfigurationHash);
        Assert.Equal(1, await context.TradeOutcomes.CountAsync(
            item => item.TradeId == orphanedOutcomeId, CancellationToken.None));
        await using (var constraintCommand = context.Database.GetDbConnection().CreateCommand())
        {
            constraintCommand.CommandText = """
                SELECT convalidated
                FROM pg_constraint
                WHERE conname = 'FK_trade_outcomes_backtest_trades_RunId_TradeId'
                  AND conrelid = 'research.trade_outcomes'::regclass;
                """;
            if (constraintCommand.Connection!.State != System.Data.ConnectionState.Open)
            {
                await constraintCommand.Connection.OpenAsync(CancellationToken.None);
            }

            Assert.False((bool)(await constraintCommand.ExecuteScalarAsync(CancellationToken.None))!);
        }
        await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE research.backtest_runs SET \"ExperimentId\" = {Guid.NewGuid()} WHERE \"RunId\" = {runId}"));
        context.PivotEvents.Add(new PivotEventEntity
        {
            PivotId = Guid.NewGuid(),
            RunId = runId,
            StrategyCode = "JT-PIVOT-001",
            RulesetVersion = 1,
            Symbol = "BTCUSDT",
            Timeframe = "M15",
            Kind = PivotKind.High,
            Level = PivotLevel.Major,
            OccurrenceIndex = 1,
            ConfirmationIndex = 2,
            OccurrenceTimeUtc = start.AddMinutes(15),
            ConfirmationTimeUtc = start.AddMinutes(30),
            Price = 10m,
            BasePivotId = Guid.NewGuid()
        });
        var danglingPivotError = await Assert.ThrowsAnyAsync<Exception>(
            () => context.SaveChangesAsync(CancellationToken.None));
        Assert.Contains(
            EnumerateExceptionChain(danglingPivotError).OfType<PostgresException>(),
            error => error.SqlState == "23503");
    }

    [PostgresFact]
    public async Task SaveTerminalFailureAsync_WhenDirectlyPromotedToCompleted_DatabaseRejectsTransition()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var failedRun = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Failed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "failed-transition",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('1', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            FailureCode = "ExecutionFailure",
            FailureDetail = "Research execution failed before completion.",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, failedRun, start);
        await using var persistence = new ResearchDbContext(options);
        await new EfBacktestResultStore(persistence).SaveTerminalFailureAsync(failedRun, CancellationToken.None);

        await Assert.ThrowsAsync<PostgresException>(() => persistence.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE research.backtest_runs SET \"Status\" = 'Completed', \"CompletedAtUtc\" = {start.AddSeconds(2)} WHERE \"RunId\" = {failedRun.RunId}"));
    }


    [PostgresFact]
    public async Task PreparedResult_RemainsRunningUntilExplicitCompletion()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var run = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "prepared-result",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('d', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, run, start);
        run = run with
        {
            ParametersJson = """
                {"LeftWindow":3,"RightWindow":3,"MinimumRetracement":0.38,"MacdFast":12,"MacdSlow":26,"MacdSignal":9,"TiePolicy":"RejectTies","OutsideBarPolicy":"Reject"}
                """
        };
        var result = ResultWithR4Metrics(run);
        await using (var prepareContext = new ResearchDbContext(options))
        {
            var store = new EfBacktestResultStore(prepareContext);
            await store.SavePreparedAsync(result, CancellationToken.None);
            await store.LoadPivotReplayEvidenceAsync(run.RunId, CancellationToken.None);
        }

        await using (var runningContext = new ResearchDbContext(options))
        {
            Assert.Equal(
                BacktestRunStatus.Running,
                await runningContext.BacktestRuns.Where(item => item.RunId == run.RunId)
                    .Select(item => item.Status).SingleAsync(CancellationToken.None));
        }

        await using (var completeContext = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(completeContext).CompletePreparedAsync(result, CancellationToken.None);
        }

        await using var verification = new ResearchDbContext(options);
        Assert.Equal(
            BacktestRunStatus.Completed,
            await verification.BacktestRuns.Where(item => item.RunId == run.RunId)
                .Select(item => item.Status).SingleAsync(CancellationToken.None));
    }

    [PostgresFact]
    public async Task SavePreparedAsync_WhenRetryEvidenceDiffers_RejectsConflict()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var run = PreparedRun(start, "prepared-retry-conflict", '7');
        await SaveFoundationAsync(options, run, start);
        await using var persistence = new ResearchDbContext(options);
        var store = new EfBacktestResultStore(persistence);
        await store.SavePreparedAsync(ResultWithR4Metrics(run), CancellationToken.None);
        var different = ResultWithR4Metrics(run, [MinorPivot(run, start)]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.SavePreparedAsync(different, CancellationToken.None));

        Assert.Contains("different content", error.Message, StringComparison.Ordinal);
    }

    [PostgresFact]
    public async Task CompletePreparedAsync_WhenCompletionEvidenceDiffers_RejectsConflict()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var run = PreparedRun(start, "prepared-completion-conflict", '8');
        await SaveFoundationAsync(options, run, start);
        await using var persistence = new ResearchDbContext(options);
        var store = new EfBacktestResultStore(persistence);
        await store.SavePreparedAsync(ResultWithR4Metrics(run), CancellationToken.None);
        var different = ResultWithR4Metrics(run, [MinorPivot(run, start)]);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => store.CompletePreparedAsync(different, CancellationToken.None));

        Assert.Contains("different content", error.Message, StringComparison.Ordinal);
    }

    [PostgresFact]
    public async Task SavePreparedAsync_WhenRetryOnlyHasLaterExecutionTimestamps_PreservesFirstEvidence()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var firstRun = PreparedRun(start, "prepared-volatile-timestamps", '9');
        await SaveFoundationAsync(options, firstRun, start);
        var retryRun = firstRun with
        {
            StartedAtUtc = firstRun.StartedAtUtc.AddMinutes(1),
            CompletedAtUtc = firstRun.CompletedAtUtc!.Value.AddMinutes(1)
        };
        await using var persistence = new ResearchDbContext(options);
        var store = new EfBacktestResultStore(persistence);
        await store.SavePreparedAsync(ResultWithR4Metrics(firstRun), CancellationToken.None);

        await store.SavePreparedAsync(ResultWithR4Metrics(retryRun), CancellationToken.None);

        var persistedRun = await persistence.BacktestRuns.AsNoTracking().SingleAsync();
        var persistedMetricTime = await persistence.MetricValues.AsNoTracking()
            .Select(item => item.CalculatedAtUtc).Distinct().SingleAsync();
        Assert.Equal(firstRun.StartedAtUtc, persistedRun.StartedAtUtc);
        Assert.Equal(firstRun.CompletedAtUtc, persistedMetricTime);
    }

    [PostgresFact]
    public async Task SaveAsync_ConcurrentIdenticalSubmissions_PersistExactlyOneResult()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var run = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "concurrent-identical",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('e', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, run, start);
        async Task SaveOnceAsync()
        {
            await using var context = new ResearchDbContext(options);
            await new EfBacktestResultStore(context).SaveAsync(
                ResultWithR4Metrics(run), CancellationToken.None);
        }

        await Task.WhenAll(SaveOnceAsync(), SaveOnceAsync());

        await using var verification = new ResearchDbContext(options);
        Assert.Equal(1, await verification.BacktestRuns.CountAsync(CancellationToken.None));
        Assert.Equal(1, await verification.BacktestMetrics.CountAsync(CancellationToken.None));
    }

    [PostgresFact]
    public async Task SaveAsync_ConcurrentSameKeyWithDifferentRunIds_ReportsExplicitConflict()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var context = new ResearchDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        var firstRun = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", "{}", "BTCUSDT", "M15",
            start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "concurrent-conflict",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('f', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        var secondRun = firstRun with { RunId = Guid.NewGuid() };
        await SaveFoundationAsync(options, firstRun, start);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = 0;

        async Task<Exception?> SaveAsync(BacktestRun run)
        {
            if (Interlocked.Increment(ref ready) == 2)
            {
                release.SetResult();
            }
            await release.Task;
            try
            {
                await using var context = new ResearchDbContext(options);
                await new EfBacktestResultStore(context).SaveAsync(
                    ResultWithR4Metrics(run), CancellationToken.None);
                return null;
            }
            catch (Exception exception)
            {
                return exception;
            }
        }

        var errors = (await Task.WhenAll(SaveAsync(firstRun), SaveAsync(secondRun)))
            .Where(exception => exception is not null)
            .ToArray();

        Assert.Single(errors);
        Assert.IsType<InvalidOperationException>(errors[0]);
    }

    [PostgresFact]
    public async Task LoadPivotsAsync_AfterPersistingGeneratedGraph_ReconstructsReplayableEvidence()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using (var migrationContext = new ResearchDbContext(options))
        {
            await migrationContext.Database.MigrateAsync();
        }

        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var candles = new decimal[] { 10, 9, 8, 7, 6, 7, 8, 9, 10, 12, 14, 12, 10, 9, 8 }
            .Select((close, index) => new ResearchCandle(
                "BTCUSDT", "M15", index,
                start.AddMinutes(15 * index), start.AddMinutes(15 * (index + 1)),
                close, close + 1m, close - 1m, close, 100m, "dataset-v1"))
            .ToArray();
        var parameters = new PivotParameters(2, 2, 0.38m, 2, 3, 2);
        var pivots = new JtPivotDetector().Detect(candles, parameters);
        Assert.Contains(pivots, pivot => pivot.Level == PivotLevel.Major);
        const string parametersJson = """
            {"LeftWindow":2,"RightWindow":2,"MinimumRetracement":0.38,"MacdFast":2,"MacdSlow":3,"MacdSignal":2,"TiePolicy":"RejectTies","OutsideBarPolicy":"Reject"}
            """;
        var run = new BacktestRun(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1", parametersJson, "BTCUSDT", "M15",
            candles[0].OpenTimeUtc, candles[^1].CloseTimeUtc, start, start.AddHours(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "r3-replayable-pivots",
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string('3', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, run, start);
        await using (var writeContext = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(writeContext).SaveAsync(
                ResultWithR4Metrics(run, pivots), CancellationToken.None);
        }

        await using var readContext = new ResearchDbContext(options);
        var evidence = await new EfBacktestResultStore(readContext)
            .LoadPivotReplayEvidenceAsync(run.RunId, CancellationToken.None);

        Assert.Equal(run.RunId, evidence.RunId);
        Assert.Equal(parameters, evidence.Parameters);
        Assert.Equal(pivots, evidence.Pivots);
        var frames = new SequentialBacktestKernel().Replay(candles, evidence.Pivots, evidence.Parameters);
        Assert.Equal(candles.Length, frames.Count);
    }

    [PostgresFact]
    public async Task InsertPivot_WhenMajorBaseHasWrongKind_DatabaseRejectsGraph()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var runId = Guid.NewGuid();
        var basePivotId = Guid.NewGuid();
        const string emptyJson = "{}";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.backtest_runs
                ("RunId", "StrategyCode", "RulesetVersion", "DatasetVersion", "FeatureVersion",
                 "ParametersJson", "Symbol", "Timeframe", "FromUtc", "ToUtc", "StartedAtUtc",
                 "CompletedAtUtc", "Status", "RandomSeed", "LifecycleStatus", "LiveEligible")
            VALUES
                ({runId}, {"JT-PIVOT-001"}, {1}, {"dataset-v1"}, {"pivot-v1"},
                 ({emptyJson})::jsonb, {"BTCUSDT"}, {"M15"}, {start}, {start.AddHours(4)}, {start},
                 NULL, {"Running"}, NULL, {"Research"}, FALSE)
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.pivot_events
                ("RunId", "PivotId", "StrategyCode", "RulesetVersion", "Symbol", "Timeframe", "Kind", "Level",
                 "OccurrenceIndex", "ConfirmationIndex", "OccurrenceTimeUtc", "ConfirmationTimeUtc", "Price")
            VALUES
                ({runId}, {basePivotId}, {"JT-PIVOT-001"}, {1}, {"BTCUSDT"}, {"M15"}, {"Low"}, {"Minor"},
                 {4L}, {6L}, {start.AddMinutes(75)}, {start.AddMinutes(105)}, {5m})
            """);

        var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.pivot_events
                ("RunId", "PivotId", "StrategyCode", "RulesetVersion", "Symbol", "Timeframe", "Kind", "Level",
                 "OccurrenceIndex", "ConfirmationIndex", "OccurrenceTimeUtc", "ConfirmationTimeUtc", "Price",
                 "BasePivotId", "RetracementConfirmationTimeUtc", "MacdSignChangeTimeUtc")
            VALUES
                ({runId}, {Guid.NewGuid()}, {"JT-PIVOT-001"}, {1}, {"BTCUSDT"}, {"M15"}, {"High"}, {"Major"},
                 {4L}, {8L}, {start.AddMinutes(75)}, {start.AddMinutes(135)}, {5m},
                 {basePivotId}, {start.AddMinutes(120)}, {start.AddMinutes(120)})
            """));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [PostgresFact]
    public async Task UpdatePivot_WhenMinorIsReferencedByMajor_DatabaseRejectsGraphRegression()
    {
        await using var database = await PostgresTestDatabase.CreateAsync();
        var options = ResearchDbContextConfiguration.Configure(
            new DbContextOptionsBuilder<ResearchDbContext>(), database.ConnectionString).Options;
        await using var context = new ResearchDbContext(options);
        await context.Database.MigrateAsync();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var runId = Guid.NewGuid();
        var minorId = Guid.NewGuid();
        const string emptyJson = "{}";
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.backtest_runs
                ("RunId", "StrategyCode", "RulesetVersion", "DatasetVersion", "FeatureVersion",
                 "ParametersJson", "Symbol", "Timeframe", "FromUtc", "ToUtc", "StartedAtUtc",
                 "CompletedAtUtc", "Status", "RandomSeed", "LifecycleStatus", "LiveEligible")
            VALUES
                ({runId}, {"JT-PIVOT-001"}, {1}, {"dataset-v1"}, {"pivot-v1"},
                 ({emptyJson})::jsonb, {"BTCUSDT"}, {"M15"}, {start}, {start.AddHours(4)}, {start},
                 NULL, {"Running"}, NULL, {"Research"}, FALSE)
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.pivot_events
                ("RunId", "PivotId", "StrategyCode", "RulesetVersion", "Symbol", "Timeframe", "Kind", "Level",
                 "OccurrenceIndex", "ConfirmationIndex", "OccurrenceTimeUtc", "ConfirmationTimeUtc", "Price")
            VALUES
                ({runId}, {minorId}, {"JT-PIVOT-001"}, {1}, {"BTCUSDT"}, {"M15"}, {"High"}, {"Minor"},
                 {4L}, {6L}, {start.AddMinutes(75)}, {start.AddMinutes(105)}, {15m})
            """);
        await context.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO research.pivot_events
                ("RunId", "PivotId", "StrategyCode", "RulesetVersion", "Symbol", "Timeframe", "Kind", "Level",
                 "OccurrenceIndex", "ConfirmationIndex", "OccurrenceTimeUtc", "ConfirmationTimeUtc", "Price",
                 "BasePivotId", "RetracementConfirmationTimeUtc", "MacdSignChangeTimeUtc")
            VALUES
                ({runId}, {Guid.NewGuid()}, {"JT-PIVOT-001"}, {1}, {"BTCUSDT"}, {"M15"}, {"High"}, {"Major"},
                 {4L}, {8L}, {start.AddMinutes(75)}, {start.AddMinutes(135)}, {15m},
                 {minorId}, {start.AddMinutes(120)}, {start.AddMinutes(135)})
            """);

        var error = await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE research.pivot_events SET \"Price\" = {14m} WHERE \"RunId\" = {runId} AND \"PivotId\" = {minorId}"));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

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
            "BTCUSDT", "M15", start, start.AddHours(1), start, start.AddHours(1), BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = "native-run-1",
            CanonicalConfigurationJson = "{\"LeftWindow\":3}",
            ConfigurationHash = new string('a', 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{\"SpreadPerUnit\":0}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };
        await SaveFoundationAsync(options, run, start);
        var pivot = new PivotEvent(
            pivotId, "JT-PIVOT-001", 1, "BTCUSDT", "M15", PivotKind.High, PivotLevel.Minor,
            1, 2, start.AddMinutes(15), start.AddMinutes(30), 11m, null, null);
        var trade = new BacktestTrade(
            Guid.NewGuid(), run.RunId, "BTCUSDT", "M15", TradeDirection.Long,
            start.AddMinutes(15), start.AddMinutes(30), 10m, 12m, 1m, 2m, 2m,
            0m, 0m, 0m, 0m, 2m, 2m, 0m, 9m, 11m, "Asia", "Unknown")
        {
            SignalSequence = 0,
            SignalTimeUtc = start.AddMinutes(15),
            EntrySequence = 1,
            ExitSequence = 1,
            EntryReferencePrice = 10m,
            ExitReferencePrice = 12m,
            EntryOrderType = EntryOrderType.MarketNextOpen,
            RequestedLimitPrice = null,
            EntryExpiryBars = 1,
            ExitReason = TradeExitReason.EndOfData,
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst,
            AmbiguityResolution = AmbiguityResolution.None,
            HoldingBars = 1
        };
        var outcome = new TradeOutcome(
            trade.TradeId, trade.ResultR, trade.MfeR, trade.MaeR, trade.EntryTimeUtc, trade.ExitTimeUtc);
        var firstResult = ResultWithR4Metrics(run, [pivot], [outcome], [trade]);

        await using (var context = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(context).SaveAsync(
                firstResult,
                CancellationToken.None);
        }

        await using (var context = new ResearchDbContext(options))
        {
            await new EfBacktestResultStore(context).SaveAsync(
                firstResult,
                CancellationToken.None);
        }

        await using (var context = new ResearchDbContext(options))
        {
            var secondRun = run with { RunId = Guid.NewGuid(), IdempotencyKey = "native-run-2" };
            var secondTrade = trade with { RunId = secondRun.RunId };
            var secondResult = ResultWithR4Metrics(secondRun, [pivot], [outcome], [secondTrade]);
            await new EfBacktestResultStore(context).SaveAsync(secondResult, CancellationToken.None);
        }

        var validation = new ValidationResult(
            Guid.NewGuid(), run.ExperimentId, run.RunId, "Holdout", ValidationDecision.Inconclusive,
            run.FromUtc, run.FromUtc.AddMinutes(30), run.FromUtc.AddMinutes(30), run.ToUtc,
            "{\"TradeCount\":0}", run.ConfigurationHash, run.CompletedAtUtc!.Value);

        async Task SaveValidationOnceAsync(ValidationResult candidate)
        {
            await using var validationContext = new ResearchDbContext(options);
            await new EfResearchCatalogRepository(validationContext)
                .SaveValidationAsync(candidate, CancellationToken.None);
        }

        await Task.WhenAll(
            SaveValidationOnceAsync(validation),
            SaveValidationOnceAsync(validation with { ValidationResultId = Guid.NewGuid() }));

        await using (var context = new ResearchDbContext(options))
        {

            var persistedExperiment = await context.Experiments.AsNoTracking()
                .SingleAsync(item => item.ExperimentId == run.ExperimentId, CancellationToken.None);
            var unrelatedExperimentId = Guid.NewGuid();
            context.Experiments.Add(new ExperimentEntity
            {
                ExperimentId = unrelatedExperimentId,
                ClaimId = persistedExperiment.ClaimId,
                StrategyVersionId = persistedExperiment.StrategyVersionId,
                DatasetDefinitionId = persistedExperiment.DatasetDefinitionId,
                Name = "Unrelated validation experiment",
                Objective = persistedExperiment.Objective,
                CanonicalParametersJson = persistedExperiment.CanonicalParametersJson,
                CreatedAtUtc = persistedExperiment.CreatedAtUtc
            });
            await context.SaveChangesAsync(CancellationToken.None);
            context.ValidationResults.Add(new ValidationResultEntity
            {
                ValidationResultId = Guid.NewGuid(),
                ExperimentId = unrelatedExperimentId,
                RunId = run.RunId,
                Method = "Holdout",
                Decision = ValidationDecision.Inconclusive,
                TrainingFromUtc = run.FromUtc,
                TrainingToUtc = run.FromUtc.AddMinutes(30),
                ValidationFromUtc = run.FromUtc.AddMinutes(30),
                ValidationToUtc = run.ToUtc,
                MetricsJson = "{}",
                ConfigurationHash = run.ConfigurationHash,
                CreatedAtUtc = run.CompletedAtUtc!.Value
            });
            var graphMismatchError = await Assert.ThrowsAnyAsync<Exception>(
                () => context.SaveChangesAsync(CancellationToken.None));
            Assert.Contains(
                EnumerateExceptionChain(graphMismatchError).OfType<PostgresException>(),
                error => error.SqlState == "23514");
            context.ChangeTracker.Clear();

            Assert.Equal(2, await context.BacktestRuns.CountAsync(CancellationToken.None));
            var persistedRun = await context.BacktestRuns.AsNoTracking()
                .SingleAsync(item => item.RunId == run.RunId, CancellationToken.None);
            Assert.Equal(run.ExecutionModelVersion, persistedRun.ExecutionModelVersion);
            Assert.True(JsonNode.DeepEquals(
                JsonNode.Parse(run.ExecutionCostModelJson),
                JsonNode.Parse(persistedRun.ExecutionCostModelJson!)));
            Assert.Equal(run.AmbiguityPolicy, persistedRun.AmbiguityPolicy);
            Assert.Equal(2, await context.PivotEvents.CountAsync(item => item.PivotId == pivotId, CancellationToken.None));
            Assert.Equal(2, await context.BacktestMetrics.CountAsync(CancellationToken.None));
            Assert.Equal(2, await context.BacktestTrades.CountAsync(CancellationToken.None));
            Assert.Equal(2, await context.TradeOutcomes.CountAsync(CancellationToken.None));
            var persistedTrade = await context.BacktestTrades.AsNoTracking()
                .SingleAsync(item => item.RunId == run.RunId, CancellationToken.None);
            Assert.Equal(trade.SignalSequence, persistedTrade.SignalSequence);
            Assert.Equal(trade.SignalTimeUtc, persistedTrade.SignalTimeUtc);
            Assert.Equal(trade.EntrySequence, persistedTrade.EntrySequence);
            Assert.Equal(trade.ExitSequence, persistedTrade.ExitSequence);
            Assert.Equal(trade.EntryReferencePrice, persistedTrade.EntryReferencePrice);
            Assert.Equal(trade.ExitReferencePrice, persistedTrade.ExitReferencePrice);
            Assert.Equal(trade.EntryOrderType, persistedTrade.EntryOrderType);
            Assert.Equal(trade.RequestedLimitPrice, persistedTrade.RequestedLimitPrice);
            Assert.Equal(trade.EntryExpiryBars, persistedTrade.EntryExpiryBars);
            Assert.Equal(trade.ExitReason, persistedTrade.ExitReason);
            Assert.Equal(trade.AmbiguityPolicy, persistedTrade.AmbiguityPolicy);
            Assert.Equal(trade.AmbiguityResolution, persistedTrade.AmbiguityResolution);
            Assert.Equal(trade.HoldingBars, persistedTrade.HoldingBars);
            Assert.Equal(
                PerformanceMetricDefinitions.Count * 12,
                await context.MetricValues.CountAsync(CancellationToken.None));
            Assert.Equal(1, await context.ValidationResults.CountAsync(CancellationToken.None));
            context.PivotEvents.Add(new PivotEventEntity
            {
                PivotId = Guid.NewGuid(),
                RunId = run.RunId,
                StrategyCode = "JT-PIVOT-001",
                RulesetVersion = 1,
                Symbol = "BTCUSDT",
                Timeframe = "M15",
                Kind = PivotKind.Low,
                Level = PivotLevel.Minor,
                OccurrenceIndex = 2,
                ConfirmationIndex = 3,
                OccurrenceTimeUtc = start.AddMinutes(30),
                ConfirmationTimeUtc = start.AddMinutes(45),
                Price = 9m
            });
            var immutableEvidenceError = await Assert.ThrowsAnyAsync<Exception>(
                () => context.SaveChangesAsync(CancellationToken.None));
            Assert.Contains(
                EnumerateExceptionChain(immutableEvidenceError).OfType<PostgresException>(),
                error => error.SqlState == "55000");
            context.ChangeTracker.Clear();
            await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE research.backtest_runs SET \"ParametersJson\" = '{{\"changed\":true}}'::jsonb WHERE \"RunId\" = {run.RunId}"));
            await Assert.ThrowsAsync<PostgresException>(() => context.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE research.strategy_versions SET \"CanonicalDefinitionJson\" = '{{\"changed\":true}}'::jsonb WHERE \"StrategyVersionId\" = {run.StrategyVersionId}"));
        }
    }

    private static async Task AssertResearchSchemaAsync(ResearchDbContext context)
    {
        var expectedTables = new[]
        {
            "__EFMigrationsHistory",
            "backtest_metrics",
            "backtest_runs",
            "backtest_trades",
            "candles",
            "dataset_definitions",
            "experiments",
            "metric_values",
            "pivot_events",
            "research_claims",
            "research_sources",
            "strategy_definitions",
            "strategy_versions",
            "trade_outcomes",
            "validation_results"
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

    private static BacktestResult ResultWithR4Metrics(
        BacktestRun run,
        IReadOnlyList<PivotEvent>? pivots = null,
        IReadOnlyList<TradeOutcome>? outcomes = null,
        IReadOnlyList<BacktestTrade>? trades = null)
    {
        pivots ??= [];
        outcomes ??= [];
        trades ??= [];
        var report = new R4MetricsCalculator().Calculate(
            run.RunId,
            trades,
            run.FromUtc,
            run.ToUtc,
            run.CompletedAtUtc ?? throw new ArgumentException("Completed run required.", nameof(run)));
        return new BacktestResult(run, pivots, [], outcomes, report.Overall)
        {
            Trades = trades,
            MetricValues = report.Values
        };
    }

    private static BacktestRun PreparedRun(DateTimeOffset start, string idempotencyKey, char hashCharacter) =>
        new(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "pivot-v1",
            """
            {"LeftWindow":3,"RightWindow":3,"MinimumRetracement":0.38,"MacdFast":12,"MacdSlow":26,"MacdSignal":9,"TiePolicy":"RejectTies","OutsideBarPolicy":"Reject"}
            """,
            "BTCUSDT", "M15", start, start.AddHours(1), start, start.AddSeconds(1),
            BacktestRunStatus.Completed, null)
        {
            ExperimentId = Guid.NewGuid(),
            StrategyVersionId = Guid.NewGuid(),
            DatasetDefinitionId = Guid.NewGuid(),
            IdempotencyKey = idempotencyKey,
            CanonicalConfigurationJson = "{}",
            ConfigurationHash = new string(hashCharacter, 64),
            ConfigurationHashAlgorithm = "SHA-256",
            ExecutionModelVersion = "execution-v1",
            ExecutionCostModelJson = "{}",
            AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
        };

    private static PivotEvent MinorPivot(BacktestRun run, DateTimeOffset start) => new(
        Guid.NewGuid(),
        JtPivotRuleset.StrategyCode,
        JtPivotRuleset.RulesetVersion,
        run.Symbol,
        run.Timeframe,
        PivotKind.High,
        PivotLevel.Minor,
        1,
        2,
        start.AddMinutes(15),
        start.AddMinutes(30),
        10m,
        null,
        null);

    private static async Task SaveFoundationAsync(
        DbContextOptions<ResearchDbContext> options,
        BacktestRun run,
        DateTimeOffset createdAtUtc)
    {
        var source = new ResearchSource(
            Guid.NewGuid(), "Native fixture", "MarketData", "fixture://native", "v1",
            "SHA-256", new string('b', 64), createdAtUtc);
        var claim = new ResearchClaim(
            Guid.NewGuid(), source.SourceId, "Persistence preserves deterministic pivots.",
            ResearchClaimStatus.Proposed, createdAtUtc);
        var definition = new StrategyDefinition(
            Guid.NewGuid(), "JT-PIVOT-001", "Pivot detector", createdAtUtc);
        var version = new StrategyVersion(
            run.StrategyVersionId, definition.StrategyDefinitionId, 1, "{\"rule\":\"pivot\"}",
            new string('c', 64), createdAtUtc);
        var dataset = new DatasetDefinition(
            run.DatasetDefinitionId, source.SourceId, "native-fixture", "dataset-v1", "BTCUSDT", "M15",
            run.FromUtc, run.ToUtc, 2, "{\"candles\":2}", "SHA-256", new string('d', 64), createdAtUtc);
        var experiment = new Experiment(
            run.ExperimentId, claim.ClaimId, version.StrategyVersionId, dataset.DatasetDefinitionId,
            "Persistence", "Validate native persistence.", "{\"LeftWindow\":3}", createdAtUtc);
        await using var context = new ResearchDbContext(options);
        await new EfResearchCatalogRepository(context).SaveFoundationAsync(
            new ResearchFoundationBundle(source, claim, definition, version, dataset, experiment),
            CancellationToken.None);
    }

    private static IEnumerable<Exception> EnumerateExceptionChain(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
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
