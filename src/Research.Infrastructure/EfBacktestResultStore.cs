using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Research.Contracts;
using Research.Domain.Pivots;
using Research.Domain.Runs;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Persistence.Entities;

namespace Research.Infrastructure.Repositories;

public sealed class EfBacktestResultStore(ResearchDbContext dbContext) : IBacktestResultStore, IBacktestEvidenceReader
{
    private static readonly JsonSerializerOptions ReplayJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public async Task<PivotReplayEvidence> LoadPivotReplayEvidenceAsync(
        Guid runId,
        CancellationToken cancellationToken)
    {
        if (runId == Guid.Empty)
        {
            throw new ArgumentException("Run identifier is required.", nameof(runId));
        }

        var run = await dbContext.BacktestRuns
            .AsNoTracking()
            .Where(item => item.RunId == runId &&
                           (item.Status == BacktestRunStatus.Running || item.Status == BacktestRunStatus.Completed))
            .Select(item => new { item.DatasetVersion, item.FeatureVersion, item.ParametersJson })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new InvalidOperationException("Replay evidence was not found for the prepared or completed run.");
        var snapshot = JsonSerializer.Deserialize<PivotParameterSnapshot>(run.ParametersJson, ReplayJsonOptions)
            ?? throw new InvalidDataException("Persisted pivot parameters are invalid.");
        var parameters = new PivotParameters(
            snapshot.LeftWindow,
            snapshot.RightWindow,
            snapshot.MinimumRetracement,
            snapshot.MacdFast,
            snapshot.MacdSlow,
            snapshot.MacdSignal,
            snapshot.TiePolicy,
            snapshot.OutsideBarPolicy);
        var pivots = await dbContext.PivotEvents
            .AsNoTracking()
            .Where(pivot => pivot.RunId == runId)
            .OrderBy(pivot => pivot.ConfirmationTimeUtc)
            .ThenBy(pivot => pivot.Level == PivotLevel.Minor ? 0 : 1)
            .ThenBy(pivot => pivot.OccurrenceIndex)
            .Select(pivot => new PivotEvent(
                pivot.PivotId,
                pivot.StrategyCode,
                pivot.RulesetVersion,
                pivot.Symbol,
                pivot.Timeframe,
                pivot.Kind,
                pivot.Level,
                pivot.OccurrenceIndex,
                pivot.ConfirmationIndex,
                pivot.OccurrenceTimeUtc,
                pivot.ConfirmationTimeUtc,
                pivot.Price,
                pivot.BasePivotId,
                pivot.PreviousOppositePivotId)
            {
                RetracementConfirmationTimeUtc = pivot.RetracementConfirmationTimeUtc,
                MacdSignChangeTimeUtc = pivot.MacdSignChangeTimeUtc
            })
            .ToArrayAsync(cancellationToken);

        return new PivotReplayEvidence(runId, run.DatasetVersion, run.FeatureVersion, parameters, pivots);
    }

    public Task SaveAsync(BacktestResult result, CancellationToken cancellationToken)
        => SaveCoreAsync(result, completeRun: true, cancellationToken);

    public Task SavePreparedAsync(BacktestResult result, CancellationToken cancellationToken)
        => SaveCoreAsync(result, completeRun: false, cancellationToken);

    private async Task SaveCoreAsync(
        BacktestResult result,
        bool completeRun,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        Validate(result);
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireIdentityLockAsync(result.Run.RunId, result.Run.IdempotencyKey, cancellationToken);
        var existingRun = await dbContext.BacktestRuns.AsNoTracking().SingleOrDefaultAsync(
            run => run.RunId == result.Run.RunId || run.IdempotencyKey == result.Run.IdempotencyKey,
            cancellationToken);
        if (existingRun is not null)
        {
            if (existingRun.RunId == result.Run.RunId &&
                existingRun.IdempotencyKey == result.Run.IdempotencyKey &&
                existingRun.ConfigurationHash == result.Run.ConfigurationHash &&
                (existingRun.Status == BacktestRunStatus.Completed ||
                 (!completeRun && existingRun.Status == BacktestRunStatus.Running)) &&
                await PersistedResultMatchesAsync(result, existingRun, cancellationToken))
            {
                return;
            }

            throw new InvalidOperationException(
                "Backtest idempotency identity conflicts with an existing run or different content.");
        }
        var runEntity = new BacktestRunEntity
        {
            RunId = result.Run.RunId,
            ExperimentId = result.Run.ExperimentId,
            StrategyVersionId = result.Run.StrategyVersionId,
            DatasetDefinitionId = result.Run.DatasetDefinitionId,
            IdempotencyKey = result.Run.IdempotencyKey,
            CanonicalConfigurationJson = result.Run.CanonicalConfigurationJson,
            ConfigurationHash = result.Run.ConfigurationHash,
            ConfigurationHashAlgorithm = result.Run.ConfigurationHashAlgorithm,
            StrategyCode = result.Run.StrategyCode,
            RulesetVersion = result.Run.RulesetVersion,
            DatasetVersion = result.Run.DatasetVersion,
            FeatureVersion = result.Run.FeatureVersion,
            ParametersJson = result.Run.ParametersJson,
            Symbol = result.Run.Symbol,
            Timeframe = result.Run.Timeframe,
            FromUtc = result.Run.FromUtc,
            ToUtc = result.Run.ToUtc,
            StartedAtUtc = result.Run.StartedAtUtc,
            CompletedAtUtc = null,
            Status = BacktestRunStatus.Running,
            RandomSeed = result.Run.RandomSeed,
            LifecycleStatus = result.Run.LifecycleStatus,
            LiveEligible = result.Run.LiveEligible,
            FailureCode = result.Run.FailureCode,
            FailureDetail = result.Run.FailureDetail,
            ExecutionModelVersion = result.Run.ExecutionModelVersion,
            ExecutionCostModelJson = result.Run.ExecutionCostModelJson,
            AmbiguityPolicy = result.Run.AmbiguityPolicy
        };
        dbContext.BacktestRuns.Add(runEntity);

        dbContext.PivotEvents.AddRange(result.Pivots.Select(pivot => new PivotEventEntity
        {
            PivotId = pivot.PivotId,
            RunId = result.Run.RunId,
            StrategyCode = pivot.StrategyCode,
            RulesetVersion = pivot.RulesetVersion,
            Symbol = pivot.Symbol,
            Timeframe = pivot.Timeframe,
            Kind = pivot.Kind,
            Level = pivot.Level,
            OccurrenceIndex = pivot.OccurrenceIndex,
            ConfirmationIndex = pivot.ConfirmationIndex,
            OccurrenceTimeUtc = pivot.OccurrenceTimeUtc,
            ConfirmationTimeUtc = pivot.ConfirmationTimeUtc,
            Price = pivot.Price,
            BasePivotId = pivot.BasePivotId,
            PreviousOppositePivotId = pivot.PreviousOppositePivotId,
            RetracementConfirmationTimeUtc = pivot.RetracementConfirmationTimeUtc,
            MacdSignChangeTimeUtc = pivot.MacdSignChangeTimeUtc
        }));

        dbContext.TradeOutcomes.AddRange(result.Outcomes.Select(outcome => new TradeOutcomeEntity
        {
            TradeId = outcome.TradeId,
            RunId = result.Run.RunId,
            ResultR = outcome.ResultR,
            MfeR = outcome.MfeR,
            MaeR = outcome.MaeR,
            EntryTimeUtc = outcome.EntryTimeUtc,
            ExitTimeUtc = outcome.ExitTimeUtc
        }));

        dbContext.BacktestTrades.AddRange(result.Trades.Select(trade => new BacktestTradeEntity
        {
            TradeId = trade.TradeId,
            RunId = trade.RunId,
            Symbol = trade.Symbol,
            Timeframe = trade.Timeframe,
            Direction = trade.Direction,
            EntryTimeUtc = trade.EntryTimeUtc,
            ExitTimeUtc = trade.ExitTimeUtc,
            EntryPrice = trade.EntryPrice,
            ExitPrice = trade.ExitPrice,
            Quantity = trade.Quantity,
            GrossPnl = trade.GrossPnl,
            NetPnl = trade.NetPnl,
            SpreadCost = trade.SpreadCost,
            CommissionCost = trade.CommissionCost,
            SlippageCost = trade.SlippageCost,
            SwapCost = trade.SwapCost,
            ResultR = trade.ResultR,
            MfeR = trade.MfeR,
            MaeR = trade.MaeR,
            StopPrice = trade.StopPrice,
            TargetPrice = trade.TargetPrice,
            Session = trade.Session,
            Regime = trade.Regime,
            SignalSequence = trade.SignalSequence,
            SignalTimeUtc = trade.SignalTimeUtc,
            EntrySequence = trade.EntrySequence,
            ExitSequence = trade.ExitSequence,
            EntryReferencePrice = trade.EntryReferencePrice,
            ExitReferencePrice = trade.ExitReferencePrice,
            EntryOrderType = trade.EntryOrderType,
            RequestedLimitPrice = trade.RequestedLimitPrice,
            EntryExpiryBars = trade.EntryExpiryBars,
            ExitReason = trade.ExitReason,
            AmbiguityPolicy = trade.AmbiguityPolicy,
            AmbiguityResolution = trade.AmbiguityResolution,
            HoldingBars = trade.HoldingBars
        }));

        dbContext.MetricValues.AddRange(result.MetricValues.Select(metric => new MetricValueEntity
        {
            BacktestMetricId = metric.BacktestMetricId,
            RunId = metric.RunId,
            MetricVersion = metric.MetricVersion,
            Name = metric.Name,
            Value = metric.Value,
            Unit = metric.Unit,
            Scope = metric.Scope,
            Symbol = metric.Symbol,
            Timeframe = metric.Timeframe,
            Session = metric.Session,
            Regime = metric.Regime,
            CalendarYear = metric.CalendarYear,
            CalculatedAtUtc = metric.CalculatedAtUtc
        }));

        dbContext.BacktestMetrics.Add(new BacktestMetricEntity
        {
            RunId = result.Run.RunId,
            TradeCount = result.Metrics.TradeCount,
            WinRate = result.Metrics.WinRate,
            AverageWinR = result.Metrics.AverageWinR,
            AverageLossR = result.Metrics.AverageLossR,
            ExpectancyR = result.Metrics.ExpectancyR,
            ProfitFactor = result.Metrics.ProfitFactor,
            MaximumDrawdownR = result.Metrics.MaximumDrawdownR,
            LongestLosingStreak = result.Metrics.LongestLosingStreak,
            Exposure = result.Metrics.Exposure,
            RecoveryFactor = result.Metrics.RecoveryFactor,
            AverageMfeR = result.Metrics.AverageMfeR,
            AverageMaeR = result.Metrics.AverageMaeR,
            AverageTimeInTradeTicks = result.Metrics.AverageTimeInTrade.Ticks
        });

        await dbContext.SaveChangesAsync(cancellationToken);
        if (completeRun)
        {
            runEntity.Status = BacktestRunStatus.Completed;
            runEntity.CompletedAtUtc = result.Run.CompletedAtUtc;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task CompletePreparedAsync(BacktestResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        Validate(result);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireIdentityLockAsync(result.Run.RunId, result.Run.IdempotencyKey, cancellationToken);
        var run = await dbContext.BacktestRuns.SingleOrDefaultAsync(
            item => item.RunId == result.Run.RunId || item.IdempotencyKey == result.Run.IdempotencyKey,
            cancellationToken)
            ?? throw new InvalidOperationException("Prepared backtest run was not found.");
        if (run.RunId != result.Run.RunId ||
            run.IdempotencyKey != result.Run.IdempotencyKey ||
            run.ConfigurationHash != result.Run.ConfigurationHash ||
            !await PersistedResultMatchesAsync(result, run, cancellationToken))
        {
            throw new InvalidOperationException(
                "Prepared backtest identity conflicts with the requested completion or different content.");
        }

        if (run.Status == BacktestRunStatus.Completed)
        {
            await transaction.CommitAsync(cancellationToken);
            return;
        }

        if (run.Status != BacktestRunStatus.Running)
        {
            throw new InvalidOperationException("Only a running prepared backtest can be completed.");
        }

        run.Status = BacktestRunStatus.Completed;
        run.CompletedAtUtc = result.Run.CompletedAtUtc;
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SaveTerminalFailureAsync(BacktestRun run, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Status is not (BacktestRunStatus.Failed or BacktestRunStatus.Cancelled) ||
            run.CompletedAtUtc is null ||
            string.IsNullOrWhiteSpace(run.FailureCode) ||
            run.RunId == Guid.Empty ||
            run.ExperimentId == Guid.Empty ||
            run.StrategyVersionId == Guid.Empty ||
            run.DatasetDefinitionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(run.IdempotencyKey) ||
            string.IsNullOrWhiteSpace(run.CanonicalConfigurationJson) ||
            string.IsNullOrWhiteSpace(run.ExecutionModelVersion) ||
            string.IsNullOrWhiteSpace(run.ExecutionCostModelJson) ||
            !Enum.IsDefined(run.AmbiguityPolicy) ||
            run.ConfigurationHash.Length != 64)
        {
            throw new ArgumentException("Terminal failure metadata is invalid.", nameof(run));
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        await AcquireIdentityLockAsync(run.RunId, run.IdempotencyKey, cancellationToken);
        var existingRun = await dbContext.BacktestRuns.AsNoTracking().SingleOrDefaultAsync(
            item => item.RunId == run.RunId || item.IdempotencyKey == run.IdempotencyKey,
            cancellationToken);
        if (existingRun is not null)
        {
            if (existingRun.RunId == run.RunId &&
                existingRun.IdempotencyKey == run.IdempotencyKey &&
                existingRun.ConfigurationHash == run.ConfigurationHash &&
                existingRun.Status == run.Status)
            {
                return;
            }

            throw new InvalidOperationException("Backtest idempotency identity conflicts with an existing run.");
        }

        dbContext.BacktestRuns.Add(new BacktestRunEntity
        {
            RunId = run.RunId,
            ExperimentId = run.ExperimentId,
            StrategyVersionId = run.StrategyVersionId,
            DatasetDefinitionId = run.DatasetDefinitionId,
            IdempotencyKey = run.IdempotencyKey,
            CanonicalConfigurationJson = run.CanonicalConfigurationJson,
            ConfigurationHash = run.ConfigurationHash,
            ConfigurationHashAlgorithm = run.ConfigurationHashAlgorithm,
            StrategyCode = run.StrategyCode,
            RulesetVersion = run.RulesetVersion,
            DatasetVersion = run.DatasetVersion,
            FeatureVersion = run.FeatureVersion,
            ParametersJson = run.ParametersJson,
            Symbol = run.Symbol,
            Timeframe = run.Timeframe,
            FromUtc = run.FromUtc,
            ToUtc = run.ToUtc,
            StartedAtUtc = run.StartedAtUtc,
            CompletedAtUtc = run.CompletedAtUtc,
            Status = run.Status,
            RandomSeed = run.RandomSeed,
            LifecycleStatus = run.LifecycleStatus,
            LiveEligible = run.LiveEligible,
            FailureCode = run.FailureCode,
            FailureDetail = run.FailureDetail,
            ExecutionModelVersion = run.ExecutionModelVersion,
            ExecutionCostModelJson = run.ExecutionCostModelJson,
            AmbiguityPolicy = run.AmbiguityPolicy
        });
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    private async Task<bool> PersistedResultMatchesAsync(
        BacktestResult result,
        BacktestRunEntity persistedRun,
        CancellationToken cancellationToken)
    {
        var expectedRun = MapRun(result.Run, persistedRun.Status == BacktestRunStatus.Completed);
        if (!MappedEntityMatches(
                persistedRun,
                expectedRun,
                nameof(BacktestRunEntity.StartedAtUtc),
                nameof(BacktestRunEntity.CompletedAtUtc)))
        {
            return false;
        }

        var pivots = await dbContext.PivotEvents.AsNoTracking()
            .Where(item => item.RunId == result.Run.RunId)
            .OrderBy(item => item.PivotId)
            .ToArrayAsync(cancellationToken);
        var outcomes = await dbContext.TradeOutcomes.AsNoTracking()
            .Where(item => item.RunId == result.Run.RunId)
            .OrderBy(item => item.TradeId)
            .ToArrayAsync(cancellationToken);
        var trades = await dbContext.BacktestTrades.AsNoTracking()
            .Where(item => item.RunId == result.Run.RunId)
            .OrderBy(item => item.TradeId)
            .ToArrayAsync(cancellationToken);
        var metricValues = await dbContext.MetricValues.AsNoTracking()
            .Where(item => item.RunId == result.Run.RunId)
            .OrderBy(item => item.BacktestMetricId)
            .ToArrayAsync(cancellationToken);
        var metrics = await dbContext.BacktestMetrics.AsNoTracking()
            .SingleOrDefaultAsync(item => item.RunId == result.Run.RunId, cancellationToken);

        return EntitySequenceMatches(
                   pivots,
                   result.Pivots.Select(item => MapPivot(item, result.Run.RunId)).OrderBy(item => item.PivotId)) &&
               EntitySequenceMatches(
                   outcomes,
                   result.Outcomes.Select(item => new TradeOutcomeEntity
                   {
                       TradeId = item.TradeId,
                       RunId = result.Run.RunId,
                       ResultR = item.ResultR,
                       MfeR = item.MfeR,
                       MaeR = item.MaeR,
                       EntryTimeUtc = item.EntryTimeUtc,
                       ExitTimeUtc = item.ExitTimeUtc
                   }).OrderBy(item => item.TradeId)) &&
               EntitySequenceMatches(trades, result.Trades.Select(MapTrade).OrderBy(item => item.TradeId)) &&
               EntitySequenceMatches(
                   metricValues,
                   result.MetricValues.Select(MapMetricValue).OrderBy(item => item.BacktestMetricId),
                   nameof(MetricValueEntity.CalculatedAtUtc)) &&
               metrics is not null &&
               MappedEntityMatches(metrics, MapMetrics(result));
    }

    private bool EntitySequenceMatches<TEntity>(
        IReadOnlyCollection<TEntity> persisted,
        IEnumerable<TEntity> expected,
        params string[] ignoredProperties)
        where TEntity : class
    {
        var expectedItems = expected.ToArray();
        return persisted.Count == expectedItems.Length &&
               persisted.Zip(expectedItems)
                   .All(pair => MappedEntityMatches(pair.First, pair.Second, ignoredProperties));
    }

    private bool MappedEntityMatches<TEntity>(
        TEntity persisted,
        TEntity expected,
        params string[] ignoredProperties)
        where TEntity : class
    {
        var entityType = dbContext.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException($"Entity type {typeof(TEntity).Name} is not mapped.");
        var ignored = ignoredProperties.ToHashSet(StringComparer.Ordinal);
        return entityType.GetProperties().Where(property => !ignored.Contains(property.Name)).All(property =>
        {
            var persistedValue = property.PropertyInfo?.GetValue(persisted);
            var expectedValue = property.PropertyInfo?.GetValue(expected);
            return property.GetColumnType() == "jsonb" &&
                   persistedValue is string persistedJson &&
                   expectedValue is string expectedJson
                ? JsonNode.DeepEquals(JsonNode.Parse(persistedJson), JsonNode.Parse(expectedJson))
                : Equals(persistedValue, expectedValue);
        });
    }

    private static BacktestRunEntity MapRun(BacktestRun run, bool completed) => new()
    {
        RunId = run.RunId,
        ExperimentId = run.ExperimentId,
        StrategyVersionId = run.StrategyVersionId,
        DatasetDefinitionId = run.DatasetDefinitionId,
        IdempotencyKey = run.IdempotencyKey,
        CanonicalConfigurationJson = run.CanonicalConfigurationJson,
        ConfigurationHash = run.ConfigurationHash,
        ConfigurationHashAlgorithm = run.ConfigurationHashAlgorithm,
        StrategyCode = run.StrategyCode,
        RulesetVersion = run.RulesetVersion,
        DatasetVersion = run.DatasetVersion,
        FeatureVersion = run.FeatureVersion,
        ParametersJson = run.ParametersJson,
        Symbol = run.Symbol,
        Timeframe = run.Timeframe,
        FromUtc = run.FromUtc,
        ToUtc = run.ToUtc,
        StartedAtUtc = run.StartedAtUtc,
        CompletedAtUtc = completed ? run.CompletedAtUtc : null,
        Status = completed ? BacktestRunStatus.Completed : BacktestRunStatus.Running,
        RandomSeed = run.RandomSeed,
        LifecycleStatus = run.LifecycleStatus,
        LiveEligible = run.LiveEligible,
        FailureCode = run.FailureCode,
        FailureDetail = run.FailureDetail,
        ExecutionModelVersion = run.ExecutionModelVersion,
        ExecutionCostModelJson = run.ExecutionCostModelJson,
        AmbiguityPolicy = run.AmbiguityPolicy
    };

    private static PivotEventEntity MapPivot(PivotEvent pivot, Guid runId) => new()
    {
        PivotId = pivot.PivotId,
        RunId = runId,
        StrategyCode = pivot.StrategyCode,
        RulesetVersion = pivot.RulesetVersion,
        Symbol = pivot.Symbol,
        Timeframe = pivot.Timeframe,
        Kind = pivot.Kind,
        Level = pivot.Level,
        OccurrenceIndex = pivot.OccurrenceIndex,
        ConfirmationIndex = pivot.ConfirmationIndex,
        OccurrenceTimeUtc = pivot.OccurrenceTimeUtc,
        ConfirmationTimeUtc = pivot.ConfirmationTimeUtc,
        Price = pivot.Price,
        BasePivotId = pivot.BasePivotId,
        PreviousOppositePivotId = pivot.PreviousOppositePivotId,
        RetracementConfirmationTimeUtc = pivot.RetracementConfirmationTimeUtc,
        MacdSignChangeTimeUtc = pivot.MacdSignChangeTimeUtc
    };

    private static BacktestTradeEntity MapTrade(Research.Domain.Metrics.BacktestTrade trade) => new()
    {
        TradeId = trade.TradeId,
        RunId = trade.RunId,
        Symbol = trade.Symbol,
        Timeframe = trade.Timeframe,
        Direction = trade.Direction,
        EntryTimeUtc = trade.EntryTimeUtc,
        ExitTimeUtc = trade.ExitTimeUtc,
        EntryPrice = trade.EntryPrice,
        ExitPrice = trade.ExitPrice,
        Quantity = trade.Quantity,
        GrossPnl = trade.GrossPnl,
        NetPnl = trade.NetPnl,
        SpreadCost = trade.SpreadCost,
        CommissionCost = trade.CommissionCost,
        SlippageCost = trade.SlippageCost,
        SwapCost = trade.SwapCost,
        ResultR = trade.ResultR,
        MfeR = trade.MfeR,
        MaeR = trade.MaeR,
        StopPrice = trade.StopPrice,
        TargetPrice = trade.TargetPrice,
        Session = trade.Session,
        Regime = trade.Regime,
        SignalSequence = trade.SignalSequence,
        SignalTimeUtc = trade.SignalTimeUtc,
        EntrySequence = trade.EntrySequence,
        ExitSequence = trade.ExitSequence,
        EntryReferencePrice = trade.EntryReferencePrice,
        ExitReferencePrice = trade.ExitReferencePrice,
        EntryOrderType = trade.EntryOrderType,
        RequestedLimitPrice = trade.RequestedLimitPrice,
        EntryExpiryBars = trade.EntryExpiryBars,
        ExitReason = trade.ExitReason,
        AmbiguityPolicy = trade.AmbiguityPolicy,
        AmbiguityResolution = trade.AmbiguityResolution,
        HoldingBars = trade.HoldingBars
    };

    private static MetricValueEntity MapMetricValue(Research.Domain.Foundation.BacktestMetric metric) => new()
    {
        BacktestMetricId = metric.BacktestMetricId,
        RunId = metric.RunId,
        MetricVersion = metric.MetricVersion,
        Name = metric.Name,
        Value = metric.Value,
        Unit = metric.Unit,
        Scope = metric.Scope,
        Symbol = metric.Symbol,
        Timeframe = metric.Timeframe,
        Session = metric.Session,
        Regime = metric.Regime,
        CalendarYear = metric.CalendarYear,
        CalculatedAtUtc = metric.CalculatedAtUtc
    };

    private static BacktestMetricEntity MapMetrics(BacktestResult result) => new()
    {
        RunId = result.Run.RunId,
        TradeCount = result.Metrics.TradeCount,
        WinRate = result.Metrics.WinRate,
        AverageWinR = result.Metrics.AverageWinR,
        AverageLossR = result.Metrics.AverageLossR,
        ExpectancyR = result.Metrics.ExpectancyR,
        ProfitFactor = result.Metrics.ProfitFactor,
        MaximumDrawdownR = result.Metrics.MaximumDrawdownR,
        LongestLosingStreak = result.Metrics.LongestLosingStreak,
        Exposure = result.Metrics.Exposure,
        RecoveryFactor = result.Metrics.RecoveryFactor,
        AverageMfeR = result.Metrics.AverageMfeR,
        AverageMaeR = result.Metrics.AverageMaeR,
        AverageTimeInTradeTicks = result.Metrics.AverageTimeInTrade.Ticks
    };


    private async Task AcquireIdentityLockAsync(Guid runId, string idempotencyKey, CancellationToken cancellationToken)
    {
        var identities = new[] { $"idempotency:{idempotencyKey}", $"run:{runId:N}" };
        foreach (var identity in identities.Order(StringComparer.Ordinal))
        {
            await dbContext.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({identity}, 0))",
                cancellationToken);
        }
    }

    private static void Validate(BacktestResult result)
    {
        var run = result.Run;
        if (run.RunId == Guid.Empty ||
            run.ExperimentId == Guid.Empty ||
            run.StrategyVersionId == Guid.Empty ||
            run.DatasetDefinitionId == Guid.Empty ||
            string.IsNullOrWhiteSpace(run.StrategyCode) ||
            string.IsNullOrWhiteSpace(run.DatasetVersion) ||
            string.IsNullOrWhiteSpace(run.FeatureVersion) ||
            string.IsNullOrWhiteSpace(run.ParametersJson) ||
            string.IsNullOrWhiteSpace(run.IdempotencyKey) ||
            string.IsNullOrWhiteSpace(run.CanonicalConfigurationJson) ||
            string.IsNullOrWhiteSpace(run.ExecutionModelVersion) ||
            string.IsNullOrWhiteSpace(run.ExecutionCostModelJson) ||
            !Enum.IsDefined(run.AmbiguityPolicy) ||
            run.ConfigurationHash.Length != 64 ||
            run.ConfigurationHashAlgorithm != "SHA-256" ||
            run.Status != BacktestRunStatus.Completed ||
            run.CompletedAtUtc is null ||
            run.FailureCode is not null ||
            run.FailureDetail is not null ||
            run.ToUtc <= run.FromUtc ||
            run.StartedAtUtc.Offset != TimeSpan.Zero ||
            run.FromUtc.Offset != TimeSpan.Zero ||
            run.ToUtc.Offset != TimeSpan.Zero ||
            (run.CompletedAtUtc.HasValue && run.CompletedAtUtc.Value.Offset != TimeSpan.Zero) ||
            run.CompletedAtUtc < run.StartedAtUtc ||
            run.LifecycleStatus != "Research" ||
            run.LiveEligible)
        {
            throw new ArgumentException("Backtest run metadata is invalid.", nameof(result));
        }

        var pivotsById = result.Pivots.ToDictionary(pivot => pivot.PivotId);
        foreach (var pivot in result.Pivots)
        {
            pivotsById.TryGetValue(pivot.BasePivotId ?? Guid.Empty, out var basePivot);
            pivotsById.TryGetValue(pivot.PreviousOppositePivotId ?? Guid.Empty, out var previousOpposite);
            if (pivot.PivotId == Guid.Empty ||
                pivot.StrategyCode != JtPivotRuleset.StrategyCode ||
                pivot.RulesetVersion != JtPivotRuleset.RulesetVersion ||
                pivot.Symbol != run.Symbol ||
                pivot.Timeframe != run.Timeframe ||
                pivot.OccurrenceTimeUtc.Offset != TimeSpan.Zero ||
                pivot.ConfirmationTimeUtc.Offset != TimeSpan.Zero ||
                pivot.ConfirmationTimeUtc < pivot.OccurrenceTimeUtc ||
                pivot.ConfirmationIndex < pivot.OccurrenceIndex ||
                (pivot.Level == PivotLevel.Minor &&
                 (pivot.BasePivotId.HasValue ||
                  pivot.RetracementConfirmationTimeUtc.HasValue ||
                  pivot.MacdSignChangeTimeUtc.HasValue)) ||
                (pivot.Level == Research.Domain.Pivots.PivotLevel.Major &&
                 (basePivot is null ||
                  basePivot.Level != Research.Domain.Pivots.PivotLevel.Minor ||
                  basePivot.Kind != pivot.Kind ||
                  basePivot.OccurrenceIndex != pivot.OccurrenceIndex ||
                  basePivot.OccurrenceTimeUtc != pivot.OccurrenceTimeUtc ||
                  basePivot.Price != pivot.Price ||
                  basePivot.PreviousOppositePivotId != pivot.PreviousOppositePivotId ||
                  !pivot.RetracementConfirmationTimeUtc.HasValue ||
                  !pivot.MacdSignChangeTimeUtc.HasValue ||
                  pivot.RetracementConfirmationTimeUtc <= pivot.OccurrenceTimeUtc ||
                  pivot.MacdSignChangeTimeUtc <= pivot.OccurrenceTimeUtc ||
                  pivot.ConfirmationTimeUtc != new[]
                  {
                      basePivot.ConfirmationTimeUtc,
                      pivot.RetracementConfirmationTimeUtc.Value,
                      pivot.MacdSignChangeTimeUtc.Value
                  }.Max())) ||
                (pivot.PreviousOppositePivotId.HasValue &&
                 (previousOpposite is null ||
                  previousOpposite.Level != PivotLevel.Minor ||
                  previousOpposite.Kind == pivot.Kind ||
                  previousOpposite.OccurrenceIndex >= pivot.OccurrenceIndex)))
            {
                throw new ArgumentException("Pivot metadata is inconsistent with its backtest run.", nameof(result));
            }
        }

        foreach (var outcome in result.Outcomes)
        {
            if (outcome.TradeId == Guid.Empty ||
                outcome.EntryTimeUtc.Offset != TimeSpan.Zero ||
                outcome.ExitTimeUtc.Offset != TimeSpan.Zero ||
                outcome.ExitTimeUtc <= outcome.EntryTimeUtc ||
                outcome.MfeR < 0m ||
                outcome.MaeR < 0m)
            {
                throw new ArgumentException("Trade outcome metadata is invalid.", nameof(result));
            }
        }

        if (result.Outcomes.Select(outcome => outcome.TradeId).Distinct().Count() != result.Outcomes.Count ||
            result.Outcomes.Count != result.Trades.Count)
        {
            throw new ArgumentException(
                "Each trade outcome must have exactly one auditable trade record.", nameof(result));
        }

        var outcomesByTradeId = result.Outcomes.ToDictionary(outcome => outcome.TradeId);

        if (result.Trades.Select(trade => trade.TradeId).Distinct().Count() != result.Trades.Count ||
            result.Trades.Any(trade =>
                !outcomesByTradeId.TryGetValue(trade.TradeId, out var outcome) ||
                outcome.ResultR != trade.ResultR ||
                outcome.MfeR != trade.MfeR ||
                outcome.MaeR != trade.MaeR ||
                outcome.EntryTimeUtc != trade.EntryTimeUtc ||
                outcome.ExitTimeUtc != trade.ExitTimeUtc ||
                trade.RunId != run.RunId ||
                trade.Symbol != run.Symbol ||
                trade.Timeframe != run.Timeframe ||
                trade.EntryTimeUtc.Offset != TimeSpan.Zero ||
                trade.ExitTimeUtc.Offset != TimeSpan.Zero ||
                trade.ExitTimeUtc <= trade.EntryTimeUtc ||
                trade.SignalTimeUtc.Offset != TimeSpan.Zero ||
                trade.SignalTimeUtc > trade.EntryTimeUtc ||
                trade.EntrySequence <= trade.SignalSequence ||
                trade.ExitSequence < trade.EntrySequence ||
                trade.EntryReferencePrice <= 0m ||
                trade.ExitReferencePrice <= 0m ||
                trade.EntryExpiryBars <= 0 ||
                trade.HoldingBars <= 0 ||
                !Enum.IsDefined(trade.Direction) ||
                !Enum.IsDefined(trade.EntryOrderType) ||
                !Enum.IsDefined(trade.ExitReason) ||
                !Enum.IsDefined(trade.AmbiguityPolicy) ||
                !Enum.IsDefined(trade.AmbiguityResolution) ||
                (trade.EntryOrderType == Research.Domain.Backtesting.EntryOrderType.MarketNextOpen &&
                 trade.RequestedLimitPrice is not null) ||
                (trade.EntryOrderType == Research.Domain.Backtesting.EntryOrderType.Limit &&
                 (trade.RequestedLimitPrice is null ||
                  (trade.Direction == Research.Domain.Metrics.TradeDirection.Long &&
                   trade.EntryReferencePrice > trade.RequestedLimitPrice) ||
                  (trade.Direction == Research.Domain.Metrics.TradeDirection.Short &&
                   trade.EntryReferencePrice < trade.RequestedLimitPrice))) ||
                trade.NetPnl != trade.GrossPnl - trade.TotalCost))
        {
            throw new ArgumentException("Backtest trade metadata is inconsistent with its run.", nameof(result));
        }

        if (result.MetricValues.Select(metric => metric.BacktestMetricId).Distinct().Count() != result.MetricValues.Count ||
            result.MetricValues.Any(metric =>
                metric.RunId != run.RunId ||
                string.IsNullOrWhiteSpace(metric.MetricVersion) ||
                string.IsNullOrWhiteSpace(metric.Name) ||
                string.IsNullOrWhiteSpace(metric.Unit) ||
                metric.CalculatedAtUtc.Offset != TimeSpan.Zero))
        {
            throw new ArgumentException("Metric value metadata is inconsistent with its run.", nameof(result));
        }

        var expectedMetricReport = new Research.Domain.Metrics.R4MetricsCalculator().Calculate(
            run.RunId, result.Trades, run.FromUtc, run.ToUtc, run.CompletedAtUtc.Value);
        if (result.Metrics != expectedMetricReport.Overall ||
            !result.MetricValues.SequenceEqual(expectedMetricReport.Values) ||
            result.Metrics.WinRate is < 0m or > 1m ||
            result.Metrics.Exposure is < 0m or > 1m ||
            result.Metrics.MaximumDrawdownR < 0m ||
            result.Metrics.AverageMfeR < 0m ||
            result.Metrics.AverageMaeR < 0m)
        {
            throw new ArgumentException("Metrics are inconsistent with the result aggregate.", nameof(result));
        }
    }

    private sealed record PivotParameterSnapshot(
        int LeftWindow,
        int RightWindow,
        decimal MinimumRetracement,
        int MacdFast,
        int MacdSlow,
        int MacdSignal,
        TiePolicy TiePolicy,
        OutsideBarPolicy OutsideBarPolicy);
}
