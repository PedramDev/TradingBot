using Microsoft.EntityFrameworkCore;
using Research.Contracts;
using Research.Infrastructure.Persistence;
using Research.Infrastructure.Persistence.Entities;

namespace Research.Infrastructure.Repositories;

public sealed class EfBacktestResultStore(ResearchDbContext dbContext) : IBacktestResultStore
{
    public async Task SaveAsync(BacktestResult result, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(result);
        Validate(result);
        cancellationToken.ThrowIfCancellationRequested();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        dbContext.BacktestRuns.Add(new BacktestRunEntity
        {
            RunId = result.Run.RunId,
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
            CompletedAtUtc = result.Run.CompletedAtUtc,
            Status = result.Run.Status,
            RandomSeed = result.Run.RandomSeed,
            LifecycleStatus = result.Run.LifecycleStatus,
            LiveEligible = result.Run.LiveEligible
        });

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
        await transaction.CommitAsync(cancellationToken);
    }

    private static void Validate(BacktestResult result)
    {
        var run = result.Run;
        if (run.RunId == Guid.Empty ||
            string.IsNullOrWhiteSpace(run.StrategyCode) ||
            string.IsNullOrWhiteSpace(run.DatasetVersion) ||
            string.IsNullOrWhiteSpace(run.FeatureVersion) ||
            string.IsNullOrWhiteSpace(run.ParametersJson) ||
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
                pivot.StrategyCode != run.StrategyCode ||
                pivot.RulesetVersion != run.RulesetVersion ||
                pivot.Symbol != run.Symbol ||
                pivot.Timeframe != run.Timeframe ||
                pivot.OccurrenceTimeUtc.Offset != TimeSpan.Zero ||
                pivot.ConfirmationTimeUtc.Offset != TimeSpan.Zero ||
                pivot.ConfirmationTimeUtc < pivot.OccurrenceTimeUtc ||
                pivot.ConfirmationIndex < pivot.OccurrenceIndex ||
                (pivot.Level == Research.Domain.Pivots.PivotLevel.Minor && pivot.BasePivotId.HasValue) ||
                (pivot.Level == Research.Domain.Pivots.PivotLevel.Major &&
                 (basePivot is null ||
                  basePivot.Level != Research.Domain.Pivots.PivotLevel.Minor ||
                  basePivot.Kind != pivot.Kind ||
                  basePivot.OccurrenceIndex != pivot.OccurrenceIndex ||
                  basePivot.OccurrenceTimeUtc != pivot.OccurrenceTimeUtc ||
                  basePivot.Price != pivot.Price)) ||
                (pivot.PreviousOppositePivotId.HasValue &&
                 (previousOpposite is null || previousOpposite.Kind == pivot.Kind)))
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

        var expectedMetrics = new Research.Domain.Metrics.PerformanceMetricsCalculator()
            .Calculate(result.Outcomes, run.FromUtc, run.ToUtc);
        if (result.Metrics != expectedMetrics ||
            result.Metrics.WinRate is < 0m or > 1m ||
            result.Metrics.Exposure is < 0m or > 1m ||
            result.Metrics.MaximumDrawdownR < 0m ||
            result.Metrics.AverageMfeR < 0m ||
            result.Metrics.AverageMaeR < 0m)
        {
            throw new ArgumentException("Metrics are inconsistent with the result aggregate.", nameof(result));
        }
    }
}
