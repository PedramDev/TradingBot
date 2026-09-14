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
    public DbSet<ResearchSourceEntity> ResearchSources => Set<ResearchSourceEntity>();
    public DbSet<ResearchClaimEntity> ResearchClaims => Set<ResearchClaimEntity>();
    public DbSet<StrategyDefinitionEntity> StrategyDefinitions => Set<StrategyDefinitionEntity>();
    public DbSet<StrategyVersionEntity> StrategyVersions => Set<StrategyVersionEntity>();
    public DbSet<DatasetDefinitionEntity> DatasetDefinitions => Set<DatasetDefinitionEntity>();
    public DbSet<ExperimentEntity> Experiments => Set<ExperimentEntity>();
    public DbSet<BacktestTradeEntity> BacktestTrades => Set<BacktestTradeEntity>();
    public DbSet<MetricValueEntity> MetricValues => Set<MetricValueEntity>();
    public DbSet<ValidationResultEntity> ValidationResults => Set<ValidationResultEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("research");
        ConfigureFoundation(modelBuilder);

        modelBuilder.Entity<ResearchCandleEntity>(entity =>
        {
            entity.ToTable("candles", table =>
            {
                table.HasCheckConstraint("CK_candles_sequence", "\"Sequence\" >= 0");
                table.HasCheckConstraint("CK_candles_volume", "\"Volume\" IS NULL OR \"Volume\" >= 0");
                table.HasCheckConstraint("CK_candles_time", "\"CloseTimeUtc\" > \"OpenTimeUtc\"");
                table.HasCheckConstraint("CK_candles_high", "\"High\" >= \"Open\" AND \"High\" >= \"Close\" AND \"High\" >= \"Low\"");
                table.HasCheckConstraint("CK_candles_low", "\"Low\" <= \"Open\" AND \"Low\" <= \"Close\" AND \"Low\" <= \"High\"");
            });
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
            entity.HasIndex(candle => new { candle.DatasetVersion, candle.Symbol, candle.Timeframe, candle.OpenTimeUtc }).IsUnique();
            entity.HasIndex(candle => new { candle.DatasetVersion, candle.Symbol, candle.Timeframe, candle.CloseTimeUtc }).IsUnique();
        });

        modelBuilder.Entity<BacktestRunEntity>(entity =>
        {
            entity.ToTable("backtest_runs", table =>
            {
                table.HasCheckConstraint("CK_backtest_runs_range", "\"ToUtc\" > \"FromUtc\"");
                table.HasCheckConstraint("CK_backtest_runs_completion", "\"CompletedAtUtc\" IS NULL OR \"CompletedAtUtc\" >= \"StartedAtUtc\"");
                table.HasCheckConstraint("CK_backtest_runs_research_only", "\"LifecycleStatus\" = 'Research' AND \"LiveEligible\" = FALSE");
                table.HasCheckConstraint("CK_backtest_runs_execution_model_all_or_none", "(\"ExecutionModelVersion\" IS NULL AND \"ExecutionCostModelJson\" IS NULL AND \"AmbiguityPolicy\" IS NULL) OR (\"ExecutionModelVersion\" IS NOT NULL AND \"ExecutionCostModelJson\" IS NOT NULL AND \"AmbiguityPolicy\" IS NOT NULL)");
                table.HasCheckConstraint("CK_backtest_runs_ambiguity_policy", "\"AmbiguityPolicy\" IS NULL OR \"AmbiguityPolicy\" IN ('StopFirst', 'TargetFirst')");
            });
            entity.HasKey(run => run.RunId);
            entity.Property(run => run.IdempotencyKey).HasMaxLength(128);
            entity.Property(run => run.ExperimentId).IsRequired(false);
            entity.Property(run => run.StrategyVersionId).IsRequired(false);
            entity.Property(run => run.DatasetDefinitionId).IsRequired(false);
            entity.Property(run => run.CanonicalConfigurationJson).IsRequired(false);
            entity.Property(run => run.ConfigurationHash).IsRequired(false);
            entity.Property(run => run.ConfigurationHashAlgorithm).IsRequired(false);
            entity.Property(run => run.CanonicalConfigurationJson).HasColumnType("jsonb");
            entity.Property(run => run.ConfigurationHash).HasMaxLength(64);
            entity.Property(run => run.ConfigurationHashAlgorithm).HasMaxLength(32);
            entity.Property(run => run.StrategyCode).HasMaxLength(64);
            entity.Property(run => run.DatasetVersion).HasMaxLength(128);
            entity.Property(run => run.FeatureVersion).HasMaxLength(128);
            entity.Property(run => run.Symbol).HasMaxLength(64);
            entity.Property(run => run.Timeframe).HasMaxLength(16);
            entity.Property(run => run.ParametersJson).HasColumnType("jsonb");
            entity.Property(run => run.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(run => run.LifecycleStatus).HasMaxLength(32);
            entity.Property(run => run.FailureCode).HasMaxLength(64);
            entity.Property(run => run.FailureDetail).HasMaxLength(2048);
            entity.Property(run => run.ExecutionModelVersion).HasMaxLength(64);
            entity.Property(run => run.ExecutionCostModelJson).HasColumnType("jsonb");
            entity.Property(run => run.AmbiguityPolicy).HasConversion<string>().HasMaxLength(32);
            entity.HasIndex(run => run.IdempotencyKey).IsUnique();
            entity.HasIndex(run => run.ConfigurationHash);
            entity.HasIndex(run => new { run.StrategyCode, run.RulesetVersion, run.StartedAtUtc });
            entity.HasOne<ExperimentEntity>().WithMany().HasForeignKey(run => new { run.ExperimentId, run.StrategyVersionId, run.DatasetDefinitionId })
                .HasPrincipalKey(experiment => new { experiment.ExperimentId, experiment.StrategyVersionId, experiment.DatasetDefinitionId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PivotEventEntity>(entity =>
        {
            entity.ToTable("pivot_events", table =>
            {
                table.HasCheckConstraint("CK_pivot_events_time", "\"ConfirmationTimeUtc\" >= \"OccurrenceTimeUtc\"");
                table.HasCheckConstraint("CK_pivot_events_index", "\"ConfirmationIndex\" >= \"OccurrenceIndex\"");
                table.HasCheckConstraint("CK_pivot_events_level", "(\"Level\" = 'Minor' AND \"BasePivotId\" IS NULL) OR (\"Level\" = 'Major' AND \"BasePivotId\" IS NOT NULL)");
            });
            entity.HasKey(pivot => new { pivot.RunId, pivot.PivotId });
            entity.Property(pivot => pivot.StrategyCode).HasMaxLength(64);
            entity.Property(pivot => pivot.Symbol).HasMaxLength(64);
            entity.Property(pivot => pivot.Timeframe).HasMaxLength(16);
            entity.Property(pivot => pivot.Kind).HasConversion<string>().HasMaxLength(16);
            entity.Property(pivot => pivot.Level).HasConversion<string>().HasMaxLength(16);
            entity.Property(pivot => pivot.Price).HasPrecision(38, 18);
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(pivot => pivot.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PivotEventEntity>()
                .WithMany()
                .HasForeignKey(pivot => new { pivot.RunId, pivot.BasePivotId })
                .HasPrincipalKey(pivot => new { pivot.RunId, pivot.PivotId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_pivot_events_base_pivot");
            entity.HasOne<PivotEventEntity>()
                .WithMany()
                .HasForeignKey(pivot => new { pivot.RunId, pivot.PreviousOppositePivotId })
                .HasPrincipalKey(pivot => new { pivot.RunId, pivot.PivotId })
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_pivot_events_previous_opposite_pivot");
            entity.HasIndex(pivot => new { pivot.RunId, pivot.ConfirmationTimeUtc });
        });

        modelBuilder.Entity<TradeOutcomeEntity>(entity =>
        {
            entity.ToTable("trade_outcomes", table =>
            {
                table.HasCheckConstraint("CK_trade_outcomes_time", "\"ExitTimeUtc\" > \"EntryTimeUtc\"");
                table.HasCheckConstraint("CK_trade_outcomes_excursions", "\"MfeR\" >= 0 AND \"MaeR\" >= 0");
            });
            entity.HasKey(outcome => new { outcome.RunId, outcome.TradeId });
            entity.Property(outcome => outcome.ResultR).HasPrecision(28, 12);
            entity.Property(outcome => outcome.MfeR).HasPrecision(28, 12);
            entity.Property(outcome => outcome.MaeR).HasPrecision(28, 12);
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(outcome => outcome.RunId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<BacktestTradeEntity>().WithOne()
                .HasForeignKey<TradeOutcomeEntity>(outcome => new { outcome.RunId, outcome.TradeId })
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(outcome => new { outcome.RunId, outcome.ExitTimeUtc });
        });

        modelBuilder.Entity<BacktestMetricEntity>(entity =>
        {
            entity.ToTable("backtest_metrics", table =>
            {
                table.HasCheckConstraint("CK_backtest_metrics_counts", "\"TradeCount\" >= 0 AND \"LongestLosingStreak\" >= 0");
                table.HasCheckConstraint("CK_backtest_metrics_rates", "\"WinRate\" >= 0 AND \"WinRate\" <= 1 AND \"Exposure\" >= 0 AND \"Exposure\" <= 1");
                table.HasCheckConstraint("CK_backtest_metrics_nonnegative", "\"MaximumDrawdownR\" >= 0 AND \"AverageMfeR\" >= 0 AND \"AverageMaeR\" >= 0 AND \"AverageTimeInTradeTicks\" >= 0");
            });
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

    private static void ConfigureFoundation(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ResearchSourceEntity>(entity =>
        {
            entity.ToTable("research_sources");
            entity.HasKey(item => item.SourceId);
            entity.Property(item => item.Name).HasMaxLength(256);
            entity.Property(item => item.SourceType).HasMaxLength(64);
            entity.Property(item => item.Reference).HasMaxLength(2048);
            entity.Property(item => item.Revision).HasMaxLength(256);
            entity.Property(item => item.HashAlgorithm).HasMaxLength(32);
            entity.Property(item => item.ContentHash).HasMaxLength(256);
            entity.HasIndex(item => new { item.Reference, item.Revision, item.ContentHash }).IsUnique();
        });

        modelBuilder.Entity<ResearchClaimEntity>(entity =>
        {
            entity.ToTable("research_claims");
            entity.HasKey(item => item.ClaimId);
            entity.Property(item => item.Statement).HasMaxLength(4096);
            entity.Property(item => item.Status).HasConversion<string>().HasMaxLength(32);
            entity.HasOne<ResearchSourceEntity>().WithMany().HasForeignKey(item => item.SourceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StrategyDefinitionEntity>(entity =>
        {
            entity.ToTable("strategy_definitions");
            entity.HasKey(item => item.StrategyDefinitionId);
            entity.Property(item => item.StrategyCode).HasMaxLength(64);
            entity.Property(item => item.Description).HasMaxLength(2048);
            entity.HasIndex(item => item.StrategyCode).IsUnique();
        });

        modelBuilder.Entity<StrategyVersionEntity>(entity =>
        {
            entity.ToTable("strategy_versions", table =>
                table.HasCheckConstraint("CK_strategy_versions_version", "\"Version\" > 0"));
            entity.HasKey(item => item.StrategyVersionId);
            entity.Property(item => item.CanonicalDefinitionJson).HasColumnType("jsonb");
            entity.Property(item => item.DefinitionHash).HasMaxLength(64);
            entity.HasIndex(item => new { item.StrategyDefinitionId, item.Version }).IsUnique();
            entity.HasIndex(item => item.DefinitionHash).IsUnique();
            entity.HasOne<StrategyDefinitionEntity>().WithMany().HasForeignKey(item => item.StrategyDefinitionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<DatasetDefinitionEntity>(entity =>
        {
            entity.ToTable("dataset_definitions", table =>
            {
                table.HasCheckConstraint("CK_dataset_definitions_range", "\"ToUtc\" > \"FromUtc\"");
                table.HasCheckConstraint("CK_dataset_definitions_count", "\"CandleCount\" >= 0");
            });
            entity.HasKey(item => item.DatasetDefinitionId);
            entity.Property(item => item.Name).HasMaxLength(256);
            entity.Property(item => item.Version).HasMaxLength(128);
            entity.Property(item => item.Symbol).HasMaxLength(64);
            entity.Property(item => item.Timeframe).HasMaxLength(16);
            entity.Property(item => item.CanonicalManifestJson).HasColumnType("jsonb");
            entity.Property(item => item.HashAlgorithm).HasMaxLength(32);
            entity.Property(item => item.ContentHash).HasMaxLength(256);
            entity.HasIndex(item => new { item.Name, item.Version }).IsUnique();
            entity.HasIndex(item => item.ContentHash);
            entity.HasOne<ResearchSourceEntity>().WithMany().HasForeignKey(item => item.SourceId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExperimentEntity>(entity =>
        {
            entity.ToTable("experiments");
            entity.HasKey(item => item.ExperimentId);
            entity.HasAlternateKey(item => new { item.ExperimentId, item.StrategyVersionId, item.DatasetDefinitionId });
            entity.Property(item => item.Name).HasMaxLength(256);
            entity.Property(item => item.Objective).HasMaxLength(4096);
            entity.Property(item => item.CanonicalParametersJson).HasColumnType("jsonb");
            entity.HasOne<ResearchClaimEntity>().WithMany().HasForeignKey(item => item.ClaimId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<StrategyVersionEntity>().WithMany().HasForeignKey(item => item.StrategyVersionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<DatasetDefinitionEntity>().WithMany().HasForeignKey(item => item.DatasetDefinitionId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BacktestTradeEntity>(entity =>
        {
            entity.ToTable("backtest_trades", table =>
            {
                table.HasCheckConstraint("CK_backtest_trades_time", "\"ExitTimeUtc\" > \"EntryTimeUtc\"");
                table.HasCheckConstraint("CK_backtest_trades_positive", "\"EntryPrice\" > 0 AND \"ExitPrice\" > 0 AND \"Quantity\" > 0");
                table.HasCheckConstraint("CK_backtest_trades_costs", "\"SpreadCost\" >= 0 AND \"CommissionCost\" >= 0 AND \"SlippageCost\" >= 0 AND \"SwapCost\" >= 0");
                table.HasCheckConstraint("CK_backtest_trades_execution_evidence_all_or_none", "(\"SignalSequence\" IS NULL AND \"SignalTimeUtc\" IS NULL AND \"EntrySequence\" IS NULL AND \"ExitSequence\" IS NULL AND \"EntryReferencePrice\" IS NULL AND \"ExitReferencePrice\" IS NULL AND \"EntryOrderType\" IS NULL AND \"EntryExpiryBars\" IS NULL AND \"ExitReason\" IS NULL AND \"AmbiguityPolicy\" IS NULL AND \"AmbiguityResolution\" IS NULL AND \"HoldingBars\" IS NULL) OR (\"SignalSequence\" IS NOT NULL AND \"SignalTimeUtc\" IS NOT NULL AND \"EntrySequence\" IS NOT NULL AND \"ExitSequence\" IS NOT NULL AND \"EntryReferencePrice\" IS NOT NULL AND \"ExitReferencePrice\" IS NOT NULL AND \"EntryOrderType\" IS NOT NULL AND \"EntryExpiryBars\" IS NOT NULL AND \"ExitReason\" IS NOT NULL AND \"AmbiguityPolicy\" IS NOT NULL AND \"AmbiguityResolution\" IS NOT NULL AND \"HoldingBars\" IS NOT NULL)");
                table.HasCheckConstraint("CK_backtest_trades_execution_sequence", "\"SignalSequence\" IS NULL OR (\"SignalSequence\" >= 0 AND \"EntrySequence\" > \"SignalSequence\" AND \"ExitSequence\" >= \"EntrySequence\" AND \"EntryExpiryBars\" > 0 AND \"HoldingBars\" > 0)");
                table.HasCheckConstraint("CK_backtest_trades_execution_prices", "\"EntryReferencePrice\" IS NULL OR (\"EntryReferencePrice\" > 0 AND \"ExitReferencePrice\" > 0)");
                table.HasCheckConstraint("CK_backtest_trades_execution_enums", "\"EntryOrderType\" IS NULL OR (\"Direction\" IN ('Long', 'Short') AND \"EntryOrderType\" IN ('MarketNextOpen', 'Limit') AND \"ExitReason\" IN ('Stop', 'Target', 'EndOfData') AND \"AmbiguityPolicy\" IN ('StopFirst', 'TargetFirst') AND \"AmbiguityResolution\" IN ('None', 'Stop', 'Target'))");
                table.HasCheckConstraint("CK_backtest_trades_limit_order", "\"EntryOrderType\" IS NULL OR (\"EntryOrderType\" = 'MarketNextOpen' AND \"RequestedLimitPrice\" IS NULL) OR (\"EntryOrderType\" = 'Limit' AND \"RequestedLimitPrice\" > 0 AND ((\"Direction\" = 'Long' AND \"EntryReferencePrice\" <= \"RequestedLimitPrice\") OR (\"Direction\" = 'Short' AND \"EntryReferencePrice\" >= \"RequestedLimitPrice\")))");
            });
            entity.HasKey(item => new { item.RunId, item.TradeId });
            entity.Property(item => item.Symbol).HasMaxLength(64);
            entity.Property(item => item.Timeframe).HasMaxLength(16);
            entity.Property(item => item.Direction).HasConversion<string>().HasMaxLength(16);
            entity.Property(item => item.EntryOrderType).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.ExitReason).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.AmbiguityPolicy).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.AmbiguityResolution).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.Session).HasMaxLength(64);
            entity.Property(item => item.Regime).HasMaxLength(64);
            foreach (var property in typeof(BacktestTradeEntity).GetProperties()
                         .Where(property => property.PropertyType == typeof(decimal) || property.PropertyType == typeof(decimal?)))
            {
                entity.Property(property.Name).HasPrecision(28, 12);
            }

            entity.HasIndex(item => new { item.RunId, item.EntrySequence, item.ExitSequence });
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(item => item.RunId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MetricValueEntity>(entity =>
        {
            entity.ToTable("metric_values");
            entity.HasKey(item => item.BacktestMetricId);
            entity.Property(item => item.MetricVersion).HasMaxLength(32);
            entity.Property(item => item.Name).HasMaxLength(128);
            entity.Property(item => item.Value).HasPrecision(28, 12);
            entity.Property(item => item.Unit).HasMaxLength(32);
            entity.Property(item => item.Scope).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.Symbol).HasMaxLength(64);
            entity.Property(item => item.Timeframe).HasMaxLength(16);
            entity.Property(item => item.Session).HasMaxLength(64);
            entity.Property(item => item.Regime).HasMaxLength(64);
            entity.HasIndex(item => new { item.RunId, item.MetricVersion, item.Name, item.Scope, item.Symbol, item.Timeframe, item.Session, item.Regime, item.CalendarYear }).IsUnique();
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(item => item.RunId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ValidationResultEntity>(entity =>
        {
            entity.ToTable("validation_results", table =>
            {
                table.HasCheckConstraint("CK_validation_results_training", "\"TrainingToUtc\" > \"TrainingFromUtc\"");
                table.HasCheckConstraint("CK_validation_results_validation", "\"ValidationToUtc\" > \"ValidationFromUtc\" AND \"ValidationFromUtc\" >= \"TrainingToUtc\"");
            });
            entity.HasKey(item => item.ValidationResultId);
            entity.Property(item => item.Method).HasMaxLength(64);
            entity.Property(item => item.Decision).HasConversion<string>().HasMaxLength(32);
            entity.Property(item => item.MetricsJson).HasColumnType("jsonb");
            entity.Property(item => item.ConfigurationHash).HasMaxLength(64);
            entity.HasIndex(item => new { item.ExperimentId, item.RunId, item.Method, item.ConfigurationHash }).IsUnique();
            entity.HasOne<ExperimentEntity>().WithMany().HasForeignKey(item => item.ExperimentId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<BacktestRunEntity>().WithMany().HasForeignKey(item => item.RunId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
