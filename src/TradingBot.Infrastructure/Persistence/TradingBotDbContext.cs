using Microsoft.EntityFrameworkCore;

namespace TradingBot.Infrastructure.Persistence;

public sealed class TradingBotDbContext(DbContextOptions<TradingBotDbContext> options)
    : DbContext(options)
{
    public DbSet<InstrumentEntity> Instruments => Set<InstrumentEntity>();

    public DbSet<CandleEntity> Candles => Set<CandleEntity>();

    public DbSet<ZoneEntity> Zones => Set<ZoneEntity>();

    public DbSet<ZoneEventEntity> ZoneEvents => Set<ZoneEventEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureInstrument(modelBuilder);
        ConfigureCandle(modelBuilder);
        ConfigureZone(modelBuilder);
        ConfigureZoneEvent(modelBuilder);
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

    private static void ConfigureZone(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ZoneEntity>();
        entity.ToTable(
            "supply_demand_zones",
            table =>
            {
                table.HasCheckConstraint("ck_zones_timeframe_positive", "timeframe_minutes > 0");
                table.HasCheckConstraint("ck_zones_touch_age_nonnegative", "touch_count >= 0 AND age_bars >= 0");
                table.HasCheckConstraint("ck_zones_bounds_nonnegative", "proximal >= 0 AND distal >= 0");
                table.HasCheckConstraint(
                    "ck_zones_penetration",
                    "(max_penetration_status = 0 AND max_penetration_fraction BETWEEN 0 AND 1) " +
                    "OR (max_penetration_status <> 0 AND max_penetration_fraction IS NULL)");
            });
        entity.HasKey(zone => zone.Id).HasName("pk_zones");
        entity.Property(zone => zone.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        entity.Property(zone => zone.InstrumentId).HasColumnName("instrument_id").IsRequired();
        entity.Property(zone => zone.TimeframeMinutes).HasColumnName("timeframe_minutes").IsRequired();
        entity.Property(zone => zone.Provider).HasColumnName("provider").HasMaxLength(64).IsRequired();
        entity.Property(zone => zone.ZoneType).HasColumnName("zone_type").IsRequired();
        entity.Property(zone => zone.Pattern).HasColumnName("pattern").IsRequired();
        entity.Property(zone => zone.ArrivalOpenTimeUtc).HasColumnName("arrival_open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.BaseStartOpenTimeUtc).HasColumnName("base_start_open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.BaseEndOpenTimeUtc).HasColumnName("base_end_open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.DepartureOpenTimeUtc).HasColumnName("departure_open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.Proximal).HasColumnName("proximal").HasPrecision(38, 18).IsRequired();
        entity.Property(zone => zone.Distal).HasColumnName("distal").HasPrecision(38, 18).IsRequired();
        entity.Property(zone => zone.CreatedAtUtc).HasColumnName("created_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.ConfirmedAtUtc).HasColumnName("confirmed_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(zone => zone.State).HasColumnName("state").IsRequired();
        entity.Property(zone => zone.TouchCount).HasColumnName("touch_count").IsRequired();
        entity.Property(zone => zone.MaxPenetrationStatus).HasColumnName("max_penetration_status").IsRequired();
        entity.Property(zone => zone.MaxPenetrationFraction).HasColumnName("max_penetration_fraction").HasPrecision(38, 18);
        entity.Property(zone => zone.IsFresh).HasColumnName("is_fresh").IsRequired();
        entity.Property(zone => zone.AgeBars).HasColumnName("age_bars").IsRequired();
        entity.Property(zone => zone.InvalidatedAtUtc).HasColumnName("invalidated_at_utc").HasColumnType("timestamp with time zone");
        entity.Property(zone => zone.CandleFeatureVersion).HasColumnName("candle_feature_version").HasMaxLength(128).IsRequired();
        entity.Property(zone => zone.SupplyDemandVersion).HasColumnName("supply_demand_version").HasMaxLength(128).IsRequired();
        entity.Property(zone => zone.FreshnessVersion).HasColumnName("freshness_version").HasMaxLength(128).IsRequired();
        entity.Property(zone => zone.AtrPeriod).HasColumnName("atr_period").IsRequired();
        entity.Property(zone => zone.AtrPercentileLookback).HasColumnName("atr_percentile_lookback").IsRequired();
        entity.Property(zone => zone.MaximumBaseCandles).HasColumnName("maximum_base_candles").IsRequired();
        entity.Property(zone => zone.BaseMaxRangeAtr).HasColumnName("base_max_range_atr").HasPrecision(38, 18).IsRequired();
        entity.Property(zone => zone.BaseMaxBodyRange).HasColumnName("base_max_body_range").HasPrecision(38, 18).IsRequired();
        entity.Property(zone => zone.LegMinBodyAtr).HasColumnName("leg_min_body_atr").HasPrecision(38, 18).IsRequired();
        entity.HasOne(zone => zone.Instrument)
            .WithMany()
            .HasForeignKey(zone => zone.InstrumentId)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("fk_zones_instruments_instrument_id");
        entity.HasIndex(zone => new
        {
            zone.InstrumentId,
            zone.TimeframeMinutes,
            zone.Provider,
            zone.ZoneType,
            zone.Pattern,
            zone.ArrivalOpenTimeUtc,
            zone.BaseStartOpenTimeUtc,
            zone.BaseEndOpenTimeUtc,
            zone.DepartureOpenTimeUtc,
            zone.Proximal,
            zone.Distal,
            zone.CreatedAtUtc,
            zone.ConfirmedAtUtc,
            zone.CandleFeatureVersion,
            zone.SupplyDemandVersion,
            zone.FreshnessVersion,
            zone.AtrPeriod,
            zone.AtrPercentileLookback,
            zone.MaximumBaseCandles,
            zone.BaseMaxRangeAtr,
            zone.BaseMaxBodyRange,
            zone.LegMinBodyAtr,
        }).IsUnique().HasDatabaseName("ux_supply_demand_zones_identity_configuration");
        entity.HasIndex(zone => new
        {
            zone.InstrumentId,
            zone.TimeframeMinutes,
            zone.Provider,
            zone.ConfirmedAtUtc,
        }).HasDatabaseName("ix_supply_demand_zones_stream_confirmation");
    }

    private static void ConfigureZoneEvent(ModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<ZoneEventEntity>();
        entity.ToTable(
            "zone_events",
            table =>
            {
                table.HasCheckConstraint("ck_zone_events_age_nonnegative", "age_bars >= 0");
                table.HasCheckConstraint(
                    "ck_zone_events_penetration",
                    "(penetration_status = 0 AND penetration_fraction BETWEEN 0 AND 1) " +
                    "OR (penetration_status <> 0 AND penetration_fraction IS NULL)");
            });
        entity.HasKey(value => value.Id).HasName("pk_zone_events");
        entity.Property(value => value.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        entity.Property(value => value.ZoneId).HasColumnName("zone_id").IsRequired();
        entity.Property(value => value.Kind).HasColumnName("kind").IsRequired();
        entity.Property(value => value.State).HasColumnName("state").IsRequired();
        entity.Property(value => value.TriggerOpenTimeUtc).HasColumnName("trigger_open_time_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(value => value.AvailableAtUtc).HasColumnName("available_at_utc").HasColumnType("timestamp with time zone").IsRequired();
        entity.Property(value => value.AgeBars).HasColumnName("age_bars").IsRequired();
        entity.Property(value => value.TouchOrdinal).HasColumnName("touch_ordinal");
        entity.Property(value => value.ContactMode).HasColumnName("contact_mode");
        entity.Property(value => value.PenetrationStatus).HasColumnName("penetration_status").IsRequired();
        entity.Property(value => value.PenetrationFraction).HasColumnName("penetration_fraction").HasPrecision(38, 18);
        entity.Property(value => value.IsFtb).HasColumnName("is_ftb").IsRequired();
        entity.HasOne(value => value.Zone)
            .WithMany(zone => zone.Events)
            .HasForeignKey(value => value.ZoneId)
            .OnDelete(DeleteBehavior.Cascade)
            .HasConstraintName("fk_zone_events_supply_demand_zones_zone_id");
        entity.HasIndex(value => new { value.ZoneId, value.Kind, value.AvailableAtUtc })
            .IsUnique()
            .HasDatabaseName("ux_zone_events_identity");
        entity.HasIndex(value => new { value.ZoneId, value.AvailableAtUtc })
            .HasDatabaseName("ix_zone_events_timeline");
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

        if (ChangeTracker.Entries<ZoneEventEntity>().Any(entry =>
                entry.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("Zone events are append-only.");
        }
    }
}
