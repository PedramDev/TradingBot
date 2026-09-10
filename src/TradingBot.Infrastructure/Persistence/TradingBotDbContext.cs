using Microsoft.EntityFrameworkCore;

namespace TradingBot.Infrastructure.Persistence;

public sealed class TradingBotDbContext(DbContextOptions<TradingBotDbContext> options)
    : DbContext(options)
{
    public DbSet<InstrumentEntity> Instruments => Set<InstrumentEntity>();

    public DbSet<CandleEntity> Candles => Set<CandleEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureInstrument(modelBuilder);
        ConfigureCandle(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        RejectRawCandleMutations();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        RejectRawCandleMutations();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private static void ConfigureInstrument(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<InstrumentEntity>();
        entity.ToTable(
            "instruments",
            table =>
            {
                table.HasCheckConstraint(
                    "ck_instruments_identifiers",
                    "venue ~ '^[A-Z0-9_.-]{1,64}$' AND symbol ~ '^[A-Z0-9_.-]{1,64}$' " +
                    "AND base_asset ~ '^[A-Z0-9_.-]{1,64}$' AND quote_asset ~ '^[A-Z0-9_.-]{1,64}$' " +
                    "AND instrument_type ~ '^[A-Z0-9_.-]{1,64}$'");
                table.HasCheckConstraint(
                    "ck_instruments_steps_positive",
                    "(price_tick IS NULL OR price_tick > 0) AND (quantity_step IS NULL OR quantity_step > 0)");
            });
        entity.HasKey(instrument => instrument.Id).HasName("pk_instruments");
        entity.Property(instrument => instrument.Id).HasColumnName("id").ValueGeneratedNever();
        entity.Property(instrument => instrument.Venue).HasColumnName("venue").HasMaxLength(64).IsRequired();
        entity.Property(instrument => instrument.Symbol).HasColumnName("symbol").HasMaxLength(64).IsRequired();
        entity.Property(instrument => instrument.BaseAsset).HasColumnName("base_asset").HasMaxLength(64).IsRequired();
        entity.Property(instrument => instrument.QuoteAsset).HasColumnName("quote_asset").HasMaxLength(64).IsRequired();
        entity.Property(instrument => instrument.InstrumentType).HasColumnName("instrument_type").HasMaxLength(64).IsRequired();
        entity.Property(instrument => instrument.PriceTick).HasColumnName("price_tick").HasPrecision(38, 18);
        entity.Property(instrument => instrument.QuantityStep).HasColumnName("quantity_step").HasPrecision(38, 18);
        entity.Property(instrument => instrument.Active).HasColumnName("active").IsRequired();
        entity.HasIndex(instrument => new { instrument.Venue, instrument.Symbol, instrument.InstrumentType })
            .IsUnique()
            .HasDatabaseName("ux_instruments_identity");
    }

    private static void ConfigureCandle(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<CandleEntity>();
        entity.ToTable(
            "candles",
            table =>
            {
                table.HasCheckConstraint("ck_candles_timeframe_positive", "timeframe_minutes > 0");
                table.HasCheckConstraint("ck_candles_time_order", "close_time_utc > open_time_utc");
                table.HasCheckConstraint(
                    "ck_candles_duration_matches_timeframe",
                    "close_time_utc = open_time_utc + make_interval(mins => timeframe_minutes)");
                table.HasCheckConstraint(
                    "ck_candles_provenance",
                    "provider ~ '^[A-Z0-9_.-]{1,64}$' AND (source_version IS NULL OR " +
                    "(char_length(source_version) BETWEEN 1 AND 128 AND source_version = btrim(source_version)))");
                table.HasCheckConstraint(
                    "ck_candles_ohlcv",
                    "open >= 0 AND high >= 0 AND low >= 0 AND close >= 0 AND volume >= 0 " +
                    "AND high >= low AND high >= open AND high >= close AND low <= open AND low <= close");
            });
        entity.HasKey(candle => candle.Id).HasName("pk_candles");
        entity.Property(candle => candle.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        entity.Property(candle => candle.InstrumentId).HasColumnName("instrument_id").IsRequired();
        entity.Property(candle => candle.TimeframeMinutes).HasColumnName("timeframe_minutes").IsRequired();
        entity.Property(candle => candle.OpenTimeUtc).HasColumnName("open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(candle => candle.CloseTimeUtc).HasColumnName("close_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(candle => candle.Open).HasColumnName("open").HasPrecision(38, 18).IsRequired();
        entity.Property(candle => candle.High).HasColumnName("high").HasPrecision(38, 18).IsRequired();
        entity.Property(candle => candle.Low).HasColumnName("low").HasPrecision(38, 18).IsRequired();
        entity.Property(candle => candle.Close).HasColumnName("close").HasPrecision(38, 18).IsRequired();
        entity.Property(candle => candle.Volume).HasColumnName("volume").HasPrecision(38, 18).IsRequired();
        entity.Property(candle => candle.Provider).HasColumnName("provider").HasMaxLength(64).IsRequired();
        entity.Property(candle => candle.SourceVersion).HasColumnName("source_version").HasMaxLength(128);
        entity.Property(candle => candle.IngestedAtUtc)
            .HasColumnName("ingested_at_utc")
            .HasColumnType("timestamp with time zone")
            .HasDefaultValueSql("CURRENT_TIMESTAMP")
            .ValueGeneratedOnAdd();
        entity.HasOne(candle => candle.Instrument)
            .WithMany()
            .HasForeignKey(candle => candle.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_candles_instruments_instrument_id");
        entity.HasIndex(candle => new
        {
            candle.InstrumentId,
            candle.TimeframeMinutes,
            candle.OpenTimeUtc,
            candle.Provider,
        })
            .IsUnique()
            .HasDatabaseName("ux_candles_identity_provider");
        entity.HasIndex(candle => new
        {
            candle.InstrumentId,
            candle.TimeframeMinutes,
            candle.OpenTimeUtc,
        })
            .HasDatabaseName("ix_candles_instrument_timeframe_open_time");
    }

    private void RejectRawCandleMutations()
    {
        ChangeTracker.DetectChanges();
        if (ChangeTracker.Entries<CandleEntity>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException(
                "Raw candles are immutable. Use an explicit provider-correction workflow when one is introduced.");
        }
    }
}
