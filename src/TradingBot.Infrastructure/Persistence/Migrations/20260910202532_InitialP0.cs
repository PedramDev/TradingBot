using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TradingBot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialP0 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "instruments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    venue = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    base_asset = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    quote_asset = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    instrument_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    price_tick = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    quantity_step = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true),
                    active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_instruments", x => x.id);
                    table.CheckConstraint("ck_instruments_identifiers", "venue ~ '^[A-Z0-9_.-]{1,64}$' AND symbol ~ '^[A-Z0-9_.-]{1,64}$' AND base_asset ~ '^[A-Z0-9_.-]{1,64}$' AND quote_asset ~ '^[A-Z0-9_.-]{1,64}$' AND instrument_type ~ '^[A-Z0-9_.-]{1,64}$'");
                    table.CheckConstraint("ck_instruments_steps_positive", "(price_tick IS NULL OR price_tick > 0) AND (quantity_step IS NULL OR quantity_step > 0)");
                });

            migrationBuilder.CreateTable(
                name: "candles",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    instrument_id = table.Column<Guid>(type: "uuid", nullable: false),
                    timeframe_minutes = table.Column<int>(type: "integer", nullable: false),
                    open_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    close_time_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    open = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    high = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    low = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    close = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    volume = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    provider = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source_version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    ingested_at_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "CURRENT_TIMESTAMP")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_candles", x => x.id);
                    table.CheckConstraint("ck_candles_duration_matches_timeframe", "close_time_utc = open_time_utc + make_interval(mins => timeframe_minutes)");
                    table.CheckConstraint("ck_candles_ohlcv", "open >= 0 AND high >= 0 AND low >= 0 AND close >= 0 AND volume >= 0 AND high >= low AND high >= open AND high >= close AND low <= open AND low <= close");
                    table.CheckConstraint("ck_candles_provenance", "provider ~ '^[A-Z0-9_.-]{1,64}$' AND (source_version IS NULL OR (char_length(source_version) BETWEEN 1 AND 128 AND source_version = btrim(source_version)))");
                    table.CheckConstraint("ck_candles_time_order", "close_time_utc > open_time_utc");
                    table.CheckConstraint("ck_candles_timeframe_positive", "timeframe_minutes > 0");
                    table.ForeignKey(
                        name: "fk_candles_instruments_instrument_id",
                        column: x => x.instrument_id,
                        principalTable: "instruments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_candles_instrument_timeframe_open_time",
                table: "candles",
                columns: new[] { "instrument_id", "timeframe_minutes", "open_time_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_candles_identity_provider",
                table: "candles",
                columns: new[] { "instrument_id", "timeframe_minutes", "open_time_utc", "provider" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_instruments_identity",
                table: "instruments",
                columns: new[] { "venue", "symbol", "instrument_type" },
                unique: true);

            migrationBuilder.Sql(
                """
                CREATE FUNCTION tradingbot_prevent_raw_candle_mutation()
                RETURNS trigger
                LANGUAGE plpgsql
                AS $function$
                BEGIN
                    RAISE EXCEPTION 'Raw candles are immutable.' USING ERRCODE = 'P0001';
                END;
                $function$;

                CREATE TRIGGER trg_candles_immutable
                BEFORE UPDATE OR DELETE ON candles
                FOR EACH ROW
                EXECUTE FUNCTION tradingbot_prevent_raw_candle_mutation();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "candles");

            migrationBuilder.Sql("DROP FUNCTION tradingbot_prevent_raw_candle_mutation();");

            migrationBuilder.DropTable(
                name: "instruments");
        }
    }
}
