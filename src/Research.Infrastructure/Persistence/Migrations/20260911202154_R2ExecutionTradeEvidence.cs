using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class R2ExecutionTradeEvidence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_trade_outcomes",
                schema: "research",
                table: "trade_outcomes");

            migrationBuilder.AddColumn<string>(
                name: "AmbiguityPolicy",
                schema: "research",
                table: "backtest_trades",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AmbiguityResolution",
                schema: "research",
                table: "backtest_trades",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntryExpiryBars",
                schema: "research",
                table: "backtest_trades",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntryOrderType",
                schema: "research",
                table: "backtest_trades",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EntryReferencePrice",
                schema: "research",
                table: "backtest_trades",
                type: "numeric(28,12)",
                precision: 28,
                scale: 12,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "EntrySequence",
                schema: "research",
                table: "backtest_trades",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExitReason",
                schema: "research",
                table: "backtest_trades",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ExitReferencePrice",
                schema: "research",
                table: "backtest_trades",
                type: "numeric(28,12)",
                precision: 28,
                scale: 12,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ExitSequence",
                schema: "research",
                table: "backtest_trades",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HoldingBars",
                schema: "research",
                table: "backtest_trades",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "RequestedLimitPrice",
                schema: "research",
                table: "backtest_trades",
                type: "numeric(28,12)",
                precision: 28,
                scale: 12,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "SignalSequence",
                schema: "research",
                table: "backtest_trades",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SignalTimeUtc",
                schema: "research",
                table: "backtest_trades",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AmbiguityPolicy",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionCostModelJson",
                schema: "research",
                table: "backtest_runs",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExecutionModelVersion",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_trade_outcomes",
                schema: "research",
                table: "trade_outcomes",
                columns: new[] { "RunId", "TradeId" });

            migrationBuilder.CreateIndex(
                name: "IX_backtest_trades_RunId_EntrySequence_ExitSequence",
                schema: "research",
                table: "backtest_trades",
                columns: new[] { "RunId", "EntrySequence", "ExitSequence" });

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_trades_execution_enums",
                schema: "research",
                table: "backtest_trades",
                sql: "\"EntryOrderType\" IS NULL OR (\"Direction\" IN ('Long', 'Short') AND \"EntryOrderType\" IN ('MarketNextOpen', 'Limit') AND \"ExitReason\" IN ('Stop', 'Target', 'EndOfData') AND \"AmbiguityPolicy\" IN ('StopFirst', 'TargetFirst') AND \"AmbiguityResolution\" IN ('None', 'Stop', 'Target'))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_trades_execution_evidence_all_or_none",
                schema: "research",
                table: "backtest_trades",
                sql: "(\"SignalSequence\" IS NULL AND \"SignalTimeUtc\" IS NULL AND \"EntrySequence\" IS NULL AND \"ExitSequence\" IS NULL AND \"EntryReferencePrice\" IS NULL AND \"ExitReferencePrice\" IS NULL AND \"EntryOrderType\" IS NULL AND \"EntryExpiryBars\" IS NULL AND \"ExitReason\" IS NULL AND \"AmbiguityPolicy\" IS NULL AND \"AmbiguityResolution\" IS NULL AND \"HoldingBars\" IS NULL) OR (\"SignalSequence\" IS NOT NULL AND \"SignalTimeUtc\" IS NOT NULL AND \"EntrySequence\" IS NOT NULL AND \"ExitSequence\" IS NOT NULL AND \"EntryReferencePrice\" IS NOT NULL AND \"ExitReferencePrice\" IS NOT NULL AND \"EntryOrderType\" IS NOT NULL AND \"EntryExpiryBars\" IS NOT NULL AND \"ExitReason\" IS NOT NULL AND \"AmbiguityPolicy\" IS NOT NULL AND \"AmbiguityResolution\" IS NOT NULL AND \"HoldingBars\" IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_trades_execution_prices",
                schema: "research",
                table: "backtest_trades",
                sql: "\"EntryReferencePrice\" IS NULL OR (\"EntryReferencePrice\" > 0 AND \"ExitReferencePrice\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_trades_execution_sequence",
                schema: "research",
                table: "backtest_trades",
                sql: "\"SignalSequence\" IS NULL OR (\"SignalSequence\" >= 0 AND \"EntrySequence\" > \"SignalSequence\" AND \"ExitSequence\" >= \"EntrySequence\" AND \"EntryExpiryBars\" > 0 AND \"HoldingBars\" > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_trades_limit_order",
                schema: "research",
                table: "backtest_trades",
                sql: "\"EntryOrderType\" IS NULL OR (\"EntryOrderType\" = 'MarketNextOpen' AND \"RequestedLimitPrice\" IS NULL) OR (\"EntryOrderType\" = 'Limit' AND \"RequestedLimitPrice\" > 0 AND ((\"Direction\" = 'Long' AND \"EntryReferencePrice\" <= \"RequestedLimitPrice\") OR (\"Direction\" = 'Short' AND \"EntryReferencePrice\" >= \"RequestedLimitPrice\")))");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_runs_ambiguity_policy",
                schema: "research",
                table: "backtest_runs",
                sql: "\"AmbiguityPolicy\" IS NULL OR \"AmbiguityPolicy\" IN ('StopFirst', 'TargetFirst')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_backtest_runs_execution_model_all_or_none",
                schema: "research",
                table: "backtest_runs",
                sql: "(\"ExecutionModelVersion\" IS NULL AND \"ExecutionCostModelJson\" IS NULL AND \"AmbiguityPolicy\" IS NULL) OR (\"ExecutionModelVersion\" IS NOT NULL AND \"ExecutionCostModelJson\" IS NOT NULL AND \"AmbiguityPolicy\" IS NOT NULL)");

            migrationBuilder.Sql(
                """
                ALTER TABLE research.trade_outcomes
                ADD CONSTRAINT "FK_trade_outcomes_backtest_trades_RunId_TradeId"
                FOREIGN KEY ("RunId", "TradeId")
                REFERENCES research.backtest_trades ("RunId", "TradeId")
                ON DELETE RESTRICT
                NOT VALID;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_trade_outcomes_backtest_trades_RunId_TradeId",
                schema: "research",
                table: "trade_outcomes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_trade_outcomes",
                schema: "research",
                table: "trade_outcomes");

            migrationBuilder.DropIndex(
                name: "IX_backtest_trades_RunId_EntrySequence_ExitSequence",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_trades_execution_enums",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_trades_execution_evidence_all_or_none",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_trades_execution_prices",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_trades_execution_sequence",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_trades_limit_order",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_runs_ambiguity_policy",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropCheckConstraint(
                name: "CK_backtest_runs_execution_model_all_or_none",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "AmbiguityPolicy",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "AmbiguityResolution",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "EntryExpiryBars",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "EntryOrderType",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "EntryReferencePrice",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "EntrySequence",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "ExitReason",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "ExitReferencePrice",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "ExitSequence",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "HoldingBars",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "RequestedLimitPrice",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "SignalSequence",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "SignalTimeUtc",
                schema: "research",
                table: "backtest_trades");

            migrationBuilder.DropColumn(
                name: "AmbiguityPolicy",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "ExecutionCostModelJson",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "ExecutionModelVersion",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.AddPrimaryKey(
                name: "PK_trade_outcomes",
                schema: "research",
                table: "trade_outcomes",
                column: "TradeId");
        }
    }
}
