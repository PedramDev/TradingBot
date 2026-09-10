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
}
