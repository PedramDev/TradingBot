using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TradingBot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddP4ZoneFreshness : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "supply_demand_zones",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeframe_minutes = table.Column<int>(type: "integer", nullable: false),
                    provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    zone_type = table.Column<int>(type: "integer", nullable: false),
                    pattern = table.Column<int>(type: "integer", nullable: false),
                    arrival_open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    base_start_open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    base_end_open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    departure_open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    proximal = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    distal = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confirmed_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<int>(type: "integer", nullable: false),
                    touch_count = table.Column<int>(type: "integer", nullable: false),
                    max_penetration_status = table.Column<int>(type: "integer", nullable: false),
                    max_penetration_fraction = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    is_fresh = table.Column<bool>(type: "boolean", nullable: false),
                    age_bars = table.Column<int>(type: "integer", nullable: false),
                    invalidated_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    candle_feature_version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    supply_demand_version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    freshness_version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    atr_period = table.Column<int>(type: "integer", nullable: false),
                    atr_percentile_lookback = table.Column<int>(type: "integer", nullable: false),
                    maximum_base_candles = table.Column<int>(type: "integer", nullable: false),
                    base_max_range_atr = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    base_max_body_range = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    leg_min_body_atr = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_zones", x => x.id);
                    table.CheckConstraint("ck_zones_bounds_nonnegative", "proximal >= 0 AND distal >= 0");
                    table.CheckConstraint("ck_zones_penetration", "(max_penetration_status = 0 AND max_penetration_fraction BETWEEN 0 AND 1) OR (max_penetration_status <> 0 AND max_penetration_fraction IS NULL)");
                    table.CheckConstraint("ck_zones_timeframe_positive", "timeframe_minutes > 0");
                    table.CheckConstraint("ck_zones_touch_age_nonnegative", "touch_count >= 0 AND age_bars >= 0");
                    table.ForeignKey(
                        name: "fk_zones_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "zone_events",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    zone_id = table.Column<long>(type: "bigint", nullable: false),
                    kind = table.Column<int>(type: "integer", nullable: false),
                    state = table.Column<int>(type: "integer", nullable: false),
                    trigger_open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    available_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    age_bars = table.Column<int>(type: "integer", nullable: false),
                    touch_ordinal = table.Column<int>(type: "integer", nullable: true),
                    contact_mode = table.Column<int>(type: "integer", nullable: true),
                    penetration_status = table.Column<int>(type: "integer", nullable: false),
                    penetration_fraction = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    is_ftb = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_zone_events", x => x.id);
                    table.CheckConstraint("ck_zone_events_age_nonnegative", "age_bars >= 0");
                    table.CheckConstraint("ck_zone_events_penetration", "(penetration_status = 0 AND penetration_fraction BETWEEN 0 AND 1) OR (penetration_status <> 0 AND penetration_fraction IS NULL)");
                    table.ForeignKey(
                        name: "fk_zone_events_supply_demand_zones_zone_id",
                        column: x => x.zone_id,
                        principalTable: "supply_demand_zones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_supply_demand_zones_stream_confirmation",
                table: "supply_demand_zones",
                columns: new[] { "instrument_id", "timeframe_minutes", "provider", "confirmed_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_supply_demand_zones_identity_configuration",
                table: "supply_demand_zones",
                columns: new[] { "instrument_id", "timeframe_minutes", "provider", "zone_type", "pattern", "arrival_open_time_utc", "base_start_open_time_utc", "base_end_open_time_utc", "departure_open_time_utc", "proximal", "distal", "created_at_utc", "confirmed_at_utc", "candle_feature_version", "supply_demand_version", "freshness_version", "atr_period", "atr_percentile_lookback", "maximum_base_candles", "base_max_range_atr", "base_max_body_range", "leg_min_body_atr" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_zone_events_timeline",
                table: "zone_events",
                columns: new[] { "zone_id", "available_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_zone_events_identity",
                table: "zone_events",
                columns: new[] { "zone_id", "kind", "available_at_utc" },
                unique: true);

            migrationBuilder.Sql(
                """
                CREATE FUNCTION tradingbot_prevent_zone_event_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    RAISE EXCEPTION 'Zone events are append-only.' USING ERRCODE = 'P0001';
                END;
                $function$;

                CREATE TRIGGER trg_zone_events_append_only
                BEFORE UPDATE OR DELETE ON zone_events
                FOR EACH ROW
                EXECUTE FUNCTION tradingbot_prevent_zone_event_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "zone_events");

            migrationBuilder.DropTable(
                name: "supply_demand_zones");

            migrationBuilder.Sql("DROP FUNCTION tradingbot_prevent_zone_event_mutation();");
        }
    }
}
