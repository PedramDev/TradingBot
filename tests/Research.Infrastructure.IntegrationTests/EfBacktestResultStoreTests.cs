using Microsoft.EntityFrameworkCore;
using Npgsql;
using Research.Contracts;
using Research.Domain.Backtesting;
using Research.Domain.Metrics;
using Research.Domain.Pivots;
using Research.Domain.Runs;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Repositories;

namespace Research.Infrastructure.IntegrationTests;

public sealed class EfBacktestResultStoreTests
{
    [Fact]
    public async Task SaveAsync_WhenPivotIdentityDoesNotMatchRun_RejectsBeforeConnecting()
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Database = "must_not_connect"
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<ResearchDbContext>().UseNpgsql(connectionString).Options;
        await using var context = new ResearchDbContext(options);
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var mismatchedPivot = new PivotEvent(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "ETHUSDT", "M15", PivotKind.High, PivotLevel.Minor,
            1, 4, start.AddMinutes(15), start.AddHours(1), 10m, null, null);
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [mismatchedPivot], [], [], metrics),
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenMetricsDoNotMatchOutcomes_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var outcome = new TradeOutcome(Guid.NewGuid(), 1m, 1.5m, 0.2m, start.AddMinutes(5), start.AddMinutes(10));
        var incorrectMetrics = new PerformanceMetrics(1, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [], [], [outcome], incorrectMetrics),
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenR4MetricProjectionIsTampered_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var report = new R4MetricsCalculator().Calculate(
            run.RunId, [], run.FromUtc, run.ToUtc, run.CompletedAtUtc!.Value);
        var tampered = report.Values
            .Select(metric => metric.Name == "NetPnL" ? metric with { Value = 1m } : metric)
            .ToArray();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [], [], [], report.Overall) { MetricValues = tampered },
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenOutcomeHasNoAuditableTrade_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var outcome = new TradeOutcome(Guid.NewGuid(), 1m, 1.5m, 0.2m, start, start.AddHours(1));
        var metrics = new PerformanceMetrics(
            1, 1m, 1m, 0m, 1m, null, 0m, 0, 1m, null, 1.5m, 0.2m, TimeSpan.FromHours(1));

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [], [], [outcome], metrics),
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenMajorReferencesItselfInsteadOfMinor_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var pivotId = Guid.NewGuid();
        var invalidMajor = new PivotEvent(
            pivotId, "JT-PIVOT-001", 1, "BTCUSDT", "M15", PivotKind.High, PivotLevel.Major,
            1, 4, start.AddMinutes(15), start.AddHours(1), 10m, pivotId, null);
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [invalidMajor], [], [], metrics),
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenMajorConfirmationEvidenceIsMissing_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start);
        var minor = new PivotEvent(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "BTCUSDT", "M15", PivotKind.High, PivotLevel.Minor,
            1, 4, start.AddMinutes(15), start.AddHours(1), 10m, null, null);
        var major = new PivotEvent(
            Guid.NewGuid(), "JT-PIVOT-001", 1, "BTCUSDT", "M15", PivotKind.High, PivotLevel.Major,
            1, 4, start.AddMinutes(15), start.AddHours(1), 10m, minor.PivotId, null);
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [minor, major], [], [], metrics),
                CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenRunIsNotCompleted_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start) with { Status = BacktestRunStatus.Failed };
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [], [], [], metrics), CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_WhenCompletionTimestampIsMissing_RejectsBeforeConnecting()
    {
        await using var context = CreateContext();
        var start = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var run = CreateRun(start) with { CompletedAtUtc = null };
        var metrics = new PerformanceMetrics(0, 0m, 0m, 0m, 0m, null, 0m, 0, 0m, null, 0m, 0m, TimeSpan.Zero);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new EfBacktestResultStore(context).SaveAsync(
                new BacktestResult(run, [], [], [], metrics), CancellationToken.None));
    }

    private static ResearchDbContext CreateContext()
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = "localhost",
            Database = "must_not_connect"
        }.ConnectionString;
        var options = new DbContextOptionsBuilder<ResearchDbContext>().UseNpgsql(connectionString).Options;
        return new ResearchDbContext(options);
    }

    private static BacktestRun CreateRun(DateTimeOffset start) => new(
        Guid.NewGuid(), "JT-PIVOT-001", 1, "dataset-v1", "feature-v1", "{}", "BTCUSDT", "M15",
        start, start.AddHours(1), start, start.AddSeconds(1), BacktestRunStatus.Completed, null)
    {
        ExperimentId = Guid.NewGuid(),
        StrategyVersionId = Guid.NewGuid(),
        DatasetDefinitionId = Guid.NewGuid(),
        IdempotencyKey = Guid.NewGuid().ToString("N"),
        CanonicalConfigurationJson = "{}",
        ConfigurationHash = new string('a', 64),
        ConfigurationHashAlgorithm = "SHA-256",
        ExecutionModelVersion = "execution-v1",
        ExecutionCostModelJson = "{}",
        AmbiguityPolicy = IntrabarAmbiguityPolicy.StopFirst
    };
}
