using Microsoft.EntityFrameworkCore;
using Research.Infrastructure.Persistence.Entities;

namespace Research.Infrastructure.Persistence;

public sealed class ResearchDbContext(DbContextOptions<ResearchDbContext> options) : DbContext(options)
{
    public DbSet<ResearchCandleEntity> Candles => Set<ResearchCandleEntity>();
    public DbSet<BacktestRunEntity> BacktestRuns => Set<BacktestRunEntity>();
    public DbSet<PivotEventEntity> PivotEvents => Set<PivotEventEntity>();
    public DbSet<TradeOutcomeEntity> TradeOutcomes => Set<TradeOutcomeEntity>();
    public DbSet<BacktestMetricEntity> BacktestMetrics => Set<BacktestMetricEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("research");

        modelBuilder.Entity<ResearchCandleEntity>(entity =>
        {
            entity.ToTable("candles");
            entity.HasKey(candle => candle.Id);
            entity.Property(candle => candle.Symbol).HasMaxLength(64);
            entity.Property(candle => candle.Timeframe).HasMaxLength(16);
            entity.Property(candle => candle.DatasetVersion).HasMaxLength(128);
            entity.Property(candle => candle.Open).HasPrecision(38, 18);
            entity.Property(candle => candle.High).HasPrecision(38, 18);
            entity.Property(candle => candle.Low).HasPrecision(38, 18);
            entity.Property(candle => candle.Close).HasPrecision(38, 18);
            entity.Property(candle => candle.Volume).HasPrecision(38, 18);
            entity.HasIndex(candle => new { candle.DatasetVersion, candle.Symbol, candle.Timeframe, candle.Sequence }).IsUnique();
            entity.HasIndex(candle => new { candle.DatasetVersion, candle.Symbol, candle.Timeframe, candle.CloseTimeUtc }).IsUnique();
        });

        modelBuilder.Entity<BacktestRunEntity>(entity =>
        {
            entity.ToTable("backtest_runs");
            entity.HasKey(run => run.RunId);
            entity.Property(run => run.StrategyCode).HasMaxLength(64);
            entity.Property(run => run.DatasetVersion).HasMaxLength(128);
            entity.Property(run => run.FeatureVersion).HasMaxLength(128);
            entity.Property(run => run.Symbol).HasMaxLength(64);
            entity.Property(run => run.Timeframe).HasMaxLength(16);
            entity.Property(run => run.ParametersJson).HasColumnType("jsonb");
            entity.Property(run => run.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(run => run.LifecycleStatus).HasMaxLength(32);
            entity.HasIndex(run => new { run.StrategyCode, run.RulesetVersion, run.StartedAtUtc });
        });

        modelBuilder.Entity<PivotEventEntity>(entity =>
        {
            entity.ToTable("pivot_events");
            entity.HasKey(pivot => pivot.PivotId);
            entity.Property(pivot => pivot.StrategyCode).HasMaxLength(64);
            entity.Property(pivot => pivot.Symbol).HasMaxLength(64);
            entity.Property(pivot => pivot.Timeframe).HasMaxLength(16);
            entity.Property(pivot => pivot.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(pivot => pivot.Level).HasConversion<string>().HasMaxLength(16);
            entity.Property(pivot => pivot.Price).HasPrecision(38, 18);
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(pivot => pivot.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(pivot => new { pivot.RunId, pivot.ConfirmationTimeUtc });
        });

        modelBuilder.Entity<TradeOutcomeEntity>(entity =>
        {
            entity.ToTable("trade_outcomes");
            entity.HasKey(outcome => outcome.TradeId);
            entity.Property(outcome => outcome.ResultR).HasPrecision(28, 12);
            entity.Property(outcome => outcome.MfeR).HasPrecision(28, 12);
            entity.Property(outcome => outcome.MaeR).HasPrecision(28, 12);
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(outcome => outcome.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(outcome => new { outcome.RunId, outcome.ExitTimeUtc });
        });

        modelBuilder.Entity<BacktestMetricEntity>(entity =>
        {
            entity.ToTable("backtest_metrics");
            entity.HasKey(metric => metric.RunId);
            foreach (var property in new[]
                     {
                         nameof(BacktestMetricEntity.WinRate), nameof(BacktestMetricEntity.AverageWinR),
                         nameof(BacktestMetricEntity.AverageLossR), nameof(BacktestMetricEntity.ExpectancyR),
                         nameof(BacktestMetricEntity.ProfitFactor), nameof(BacktestMetricEntity.MaximumDrawdownR),
                         nameof(BacktestMetricEntity.Exposure), nameof(BacktestMetricEntity.RecoveryFactor),
                         nameof(BacktestMetricEntity.AverageMfeR), nameof(BacktestMetricEntity.AverageMaeR)
                     })
            {
                entity.Property(property).HasPrecision(28, 12);
            }

            entity.HasOne<BacktestRunEntity>().WithOne().HasForeignKey<BacktestMetricEntity>(metric => metric.RunId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
