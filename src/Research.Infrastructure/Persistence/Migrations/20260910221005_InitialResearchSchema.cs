using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialResearchSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "research");

            migrationBuilder.CreateTable(
                name: "backtest_runs",
                schema: "research",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrategyCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RulesetVersion = table.Column<int>(type: "integer", nullable: false),
                    DatasetVersion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    FeatureVersion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ParametersJson = table.Column<string>(type: "jsonb", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ToUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    RandomSeed = table.Column<int>(type: "integer", nullable: true),
                    LifecycleStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    LiveEligible = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backtest_runs", x => x.RunId);
                    table.CheckConstraint("CK_backtest_runs_completion", "\"CompletedAtUtc\" IS NULL OR \"CompletedAtUtc\" >= \"StartedAtUtc\"");
                    table.CheckConstraint("CK_backtest_runs_range", "\"ToUtc\" > \"FromUtc\"");
                    table.CheckConstraint("CK_backtest_runs_research_only", "\"LifecycleStatus\" = 'Research' AND \"LiveEligible\" = FALSE");
                });

            migrationBuilder.CreateTable(
                name: "candles",
                schema: "research",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DatasetVersion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Sequence = table.Column<long>(type: "bigint", nullable: false),
                    OpenTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CloseTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Open = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    High = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    Low = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    Close = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    Volume = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_candles", x => x.Id);
                    table.CheckConstraint("CK_candles_high", "\"High\" >= \"Open\" AND \"High\" >= \"Close\" AND \"High\" >= \"Low\"");
                    table.CheckConstraint("CK_candles_low", "\"Low\" <= \"Open\" AND \"Low\" <= \"Close\" AND \"Low\" <= \"High\"");
                    table.CheckConstraint("CK_candles_sequence", "\"Sequence\" >= 0");
                    table.CheckConstraint("CK_candles_time", "\"CloseTimeUtc\" > \"OpenTimeUtc\"");
                    table.CheckConstraint("CK_candles_volume", "\"Volume\" IS NULL OR \"Volume\" >= 0");
                });

            migrationBuilder.CreateTable(
                name: "backtest_metrics",
                schema: "research",
                columns: table => new
                {
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    TradeCount = table.Column<int>(type: "integer", nullable: false),
                    WinRate = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    AverageWinR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    AverageLossR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    ExpectancyR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    ProfitFactor = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: true),
                    MaximumDrawdownR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    LongestLosingStreak = table.Column<int>(type: "integer", nullable: false),
                    Exposure = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    RecoveryFactor = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: true),
                    AverageMfeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    AverageMaeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    AverageTimeInTradeTicks = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backtest_metrics", x => x.RunId);
                    table.CheckConstraint("CK_backtest_metrics_counts", "\"TradeCount\" >= 0 AND \"LongestLosingStreak\" >= 0");
                    table.CheckConstraint("CK_backtest_metrics_nonnegative", "\"MaximumDrawdownR\" >= 0 AND \"AverageMfeR\" >= 0 AND \"AverageMaeR\" >= 0 AND \"AverageTimeInTradeTicks\" >= 0");
                    table.CheckConstraint("CK_backtest_metrics_rates", "\"WinRate\" >= 0 AND \"WinRate\" <= 1 AND \"Exposure\" >= 0 AND \"Exposure\" <= 1");
                    table.ForeignKey(
                        name: "FK_backtest_metrics_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "pivot_events",
                schema: "research",
                columns: table => new
                {
                    PivotId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrategyCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RulesetVersion = table.Column<int>(type: "integer", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Level = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    OccurrenceIndex = table.Column<long>(type: "bigint", nullable: false),
                    ConfirmationIndex = table.Column<long>(type: "bigint", nullable: false),
                    OccurrenceTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ConfirmationTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(38,18)", precision: 38, scale: 18, nullable: false),
                    BasePivotId = table.Column<Guid>(type: "uuid", nullable: true),
                    PreviousOppositePivotId = table.Column<Guid>(type: "uuid", nullable: true),
                    RetracementConfirmationTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    MacdSignChangeTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pivot_events", x => new { x.RunId, x.PivotId });
                    table.CheckConstraint("CK_pivot_events_index", "\"ConfirmationIndex\" >= \"OccurrenceIndex\"");
                    table.CheckConstraint("CK_pivot_events_level", "(\"Level\" = 'Minor' AND \"BasePivotId\" IS NULL) OR (\"Level\" = 'Major' AND \"BasePivotId\" IS NOT NULL)");
                    table.CheckConstraint("CK_pivot_events_time", "\"ConfirmationTimeUtc\" >= \"OccurrenceTimeUtc\"");
                    table.ForeignKey(
                        name: "FK_pivot_events_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "trade_outcomes",
                schema: "research",
                columns: table => new
                {
                    TradeId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    ResultR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    MfeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    MaeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    EntryTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExitTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trade_outcomes", x => x.TradeId);
                    table.CheckConstraint("CK_trade_outcomes_excursions", "\"MfeR\" >= 0 AND \"MaeR\" >= 0");
                    table.CheckConstraint("CK_trade_outcomes_time", "\"ExitTimeUtc\" > \"EntryTimeUtc\"");
                    table.ForeignKey(
                        name: "FK_trade_outcomes_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_backtest_runs_StrategyCode_RulesetVersion_StartedAtUtc",
                schema: "research",
                table: "backtest_runs",
                columns: new[] { "StrategyCode", "RulesetVersion", "StartedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_candles_DatasetVersion_Symbol_Timeframe_CloseTimeUtc",
                schema: "research",
                table: "candles",
                columns: new[] { "DatasetVersion", "Symbol", "Timeframe", "CloseTimeUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_candles_DatasetVersion_Symbol_Timeframe_Sequence",
                schema: "research",
                table: "candles",
                columns: new[] { "DatasetVersion", "Symbol", "Timeframe", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pivot_events_RunId_ConfirmationTimeUtc",
                schema: "research",
                table: "pivot_events",
                columns: new[] { "RunId", "ConfirmationTimeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_trade_outcomes_RunId_ExitTimeUtc",
                schema: "research",
                table: "trade_outcomes",
                columns: new[] { "RunId", "ExitTimeUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "backtest_metrics",
                schema: "research");

            migrationBuilder.DropTable(
                name: "candles",
                schema: "research");

            migrationBuilder.DropTable(
                name: "pivot_events",
                schema: "research");

            migrationBuilder.DropTable(
                name: "trade_outcomes",
                schema: "research");

            migrationBuilder.DropTable(
                name: "backtest_runs",
                schema: "research");
        }
    }
}
