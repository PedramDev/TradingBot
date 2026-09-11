using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Research.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class R1ResearchFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CanonicalConfigurationJson",
                schema: "research",
                table: "backtest_runs",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfigurationHash",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ConfigurationHashAlgorithm",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DatasetDefinitionId",
                schema: "research",
                table: "backtest_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExperimentId",
                schema: "research",
                table: "backtest_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureCode",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureDetail",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(2048)",
                maxLength: 2048,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IdempotencyKey",
                schema: "research",
                table: "backtest_runs",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "StrategyVersionId",
                schema: "research",
                table: "backtest_runs",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "backtest_trades",
                schema: "research",
                columns: table => new
                {
                    TradeId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Direction = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EntryTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ExitTimeUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EntryPrice = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    ExitPrice = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    Quantity = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    GrossPnl = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    NetPnl = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    SpreadCost = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    CommissionCost = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    SlippageCost = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    SwapCost = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    ResultR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    MfeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    MaeR = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    StopPrice = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: true),
                    TargetPrice = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: true),
                    Session = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Regime = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_backtest_trades", x => new { x.RunId, x.TradeId });
                    table.CheckConstraint("CK_backtest_trades_costs", "\"SpreadCost\" >= 0 AND \"CommissionCost\" >= 0 AND \"SlippageCost\" >= 0 AND \"SwapCost\" >= 0");
                    table.CheckConstraint("CK_backtest_trades_positive", "\"EntryPrice\" > 0 AND \"ExitPrice\" > 0 AND \"Quantity\" > 0");
                    table.CheckConstraint("CK_backtest_trades_time", "\"ExitTimeUtc\" > \"EntryTimeUtc\"");
                    table.ForeignKey(
                        name: "FK_backtest_trades_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "metric_values",
                schema: "research",
                columns: table => new
                {
                    BacktestMetricId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    MetricVersion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Value = table.Column<decimal>(type: "numeric(28,12)", precision: 28, scale: 12, nullable: false),
                    Unit = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Scope = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    Session = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Regime = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CalendarYear = table.Column<int>(type: "integer", nullable: true),
                    CalculatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_metric_values", x => x.BacktestMetricId);
                    table.ForeignKey(
                        name: "FK_metric_values_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "research_sources",
                schema: "research",
                columns: table => new
                {
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    SourceType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Reference = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    Revision = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    HashAlgorithm = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    RetrievedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_research_sources", x => x.SourceId);
                });

            migrationBuilder.CreateTable(
                name: "strategy_definitions",
                schema: "research",
                columns: table => new
                {
                    StrategyDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrategyCode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Description = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_strategy_definitions", x => x.StrategyDefinitionId);
                });

            migrationBuilder.CreateTable(
                name: "dataset_definitions",
                schema: "research",
                columns: table => new
                {
                    DatasetDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Version = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    Symbol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Timeframe = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    FromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ToUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CandleCount = table.Column<long>(type: "bigint", nullable: false),
                    CanonicalManifestJson = table.Column<string>(type: "jsonb", nullable: false),
                    HashAlgorithm = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ContentHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dataset_definitions", x => x.DatasetDefinitionId);
                    table.CheckConstraint("CK_dataset_definitions_count", "\"CandleCount\" >= 0");
                    table.CheckConstraint("CK_dataset_definitions_range", "\"ToUtc\" > \"FromUtc\"");
                    table.ForeignKey(
                        name: "FK_dataset_definitions_research_sources_SourceId",
                        column: x => x.SourceId,
                        principalSchema: "research",
                        principalTable: "research_sources",
                        principalColumn: "SourceId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "research_claims",
                schema: "research",
                columns: table => new
                {
                    ClaimId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    Statement = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_research_claims", x => x.ClaimId);
                    table.ForeignKey(
                        name: "FK_research_claims_research_sources_SourceId",
                        column: x => x.SourceId,
                        principalSchema: "research",
                        principalTable: "research_sources",
                        principalColumn: "SourceId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "strategy_versions",
                schema: "research",
                columns: table => new
                {
                    StrategyVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrategyDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    CanonicalDefinitionJson = table.Column<string>(type: "jsonb", nullable: false),
                    DefinitionHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_strategy_versions", x => x.StrategyVersionId);
                    table.CheckConstraint("CK_strategy_versions_version", "\"Version\" > 0");
                    table.ForeignKey(
                        name: "FK_strategy_versions_strategy_definitions_StrategyDefinitionId",
                        column: x => x.StrategyDefinitionId,
                        principalSchema: "research",
                        principalTable: "strategy_definitions",
                        principalColumn: "StrategyDefinitionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "experiments",
                schema: "research",
                columns: table => new
                {
                    ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClaimId = table.Column<Guid>(type: "uuid", nullable: false),
                    StrategyVersionId = table.Column<Guid>(type: "uuid", nullable: false),
                    DatasetDefinitionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    Objective = table.Column<string>(type: "character varying(4096)", maxLength: 4096, nullable: false),
                    CanonicalParametersJson = table.Column<string>(type: "jsonb", nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_experiments", x => x.ExperimentId);
                    table.UniqueConstraint("AK_experiments_ExperimentId_StrategyVersionId_DatasetDefinitio~", x => new { x.ExperimentId, x.StrategyVersionId, x.DatasetDefinitionId });
                    table.ForeignKey(
                        name: "FK_experiments_dataset_definitions_DatasetDefinitionId",
                        column: x => x.DatasetDefinitionId,
                        principalSchema: "research",
                        principalTable: "dataset_definitions",
                        principalColumn: "DatasetDefinitionId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_experiments_research_claims_ClaimId",
                        column: x => x.ClaimId,
                        principalSchema: "research",
                        principalTable: "research_claims",
                        principalColumn: "ClaimId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_experiments_strategy_versions_StrategyVersionId",
                        column: x => x.StrategyVersionId,
                        principalSchema: "research",
                        principalTable: "strategy_versions",
                        principalColumn: "StrategyVersionId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "validation_results",
                schema: "research",
                columns: table => new
                {
                    ValidationResultId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExperimentId = table.Column<Guid>(type: "uuid", nullable: false),
                    RunId = table.Column<Guid>(type: "uuid", nullable: false),
                    Method = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Decision = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    TrainingFromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    TrainingToUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidationFromUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ValidationToUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    MetricsJson = table.Column<string>(type: "jsonb", nullable: false),
                    ConfigurationHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_validation_results", x => x.ValidationResultId);
                    table.CheckConstraint("CK_validation_results_training", "\"TrainingToUtc\" > \"TrainingFromUtc\"");
                    table.CheckConstraint("CK_validation_results_validation", "\"ValidationToUtc\" > \"ValidationFromUtc\" AND \"ValidationFromUtc\" >= \"TrainingToUtc\"");
                    table.ForeignKey(
                        name: "FK_validation_results_backtest_runs_RunId",
                        column: x => x.RunId,
                        principalSchema: "research",
                        principalTable: "backtest_runs",
                        principalColumn: "RunId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_validation_results_experiments_ExperimentId",
                        column: x => x.ExperimentId,
                        principalSchema: "research",
                        principalTable: "experiments",
                        principalColumn: "ExperimentId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_backtest_runs_ConfigurationHash",
                schema: "research",
                table: "backtest_runs",
                column: "ConfigurationHash");

            migrationBuilder.CreateIndex(
                name: "IX_backtest_runs_ExperimentId_StrategyVersionId_DatasetDefinit~",
                schema: "research",
                table: "backtest_runs",
                columns: new[] { "ExperimentId", "StrategyVersionId", "DatasetDefinitionId" });

            migrationBuilder.CreateIndex(
                name: "IX_backtest_runs_IdempotencyKey",
                schema: "research",
                table: "backtest_runs",
                column: "IdempotencyKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dataset_definitions_ContentHash",
                schema: "research",
                table: "dataset_definitions",
                column: "ContentHash");

            migrationBuilder.CreateIndex(
                name: "IX_dataset_definitions_Name_Version",
                schema: "research",
                table: "dataset_definitions",
                columns: new[] { "Name", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dataset_definitions_SourceId",
                schema: "research",
                table: "dataset_definitions",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_experiments_ClaimId",
                schema: "research",
                table: "experiments",
                column: "ClaimId");

            migrationBuilder.CreateIndex(
                name: "IX_experiments_DatasetDefinitionId",
                schema: "research",
                table: "experiments",
                column: "DatasetDefinitionId");

            migrationBuilder.CreateIndex(
                name: "IX_experiments_StrategyVersionId",
                schema: "research",
                table: "experiments",
                column: "StrategyVersionId");

            migrationBuilder.CreateIndex(
                name: "IX_metric_values_RunId_MetricVersion_Name_Scope_Symbol_Timefra~",
                schema: "research",
                table: "metric_values",
                columns: new[] { "RunId", "MetricVersion", "Name", "Scope", "Symbol", "Timeframe", "Session", "Regime", "CalendarYear" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_research_claims_SourceId",
                schema: "research",
                table: "research_claims",
                column: "SourceId");

            migrationBuilder.CreateIndex(
                name: "IX_research_sources_Reference_Revision_ContentHash",
                schema: "research",
                table: "research_sources",
                columns: new[] { "Reference", "Revision", "ContentHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_strategy_definitions_StrategyCode",
                schema: "research",
                table: "strategy_definitions",
                column: "StrategyCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_strategy_versions_DefinitionHash",
                schema: "research",
                table: "strategy_versions",
                column: "DefinitionHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_strategy_versions_StrategyDefinitionId_Version",
                schema: "research",
                table: "strategy_versions",
                columns: new[] { "StrategyDefinitionId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_validation_results_ExperimentId_RunId_Method_ConfigurationH~",
                schema: "research",
                table: "validation_results",
                columns: new[] { "ExperimentId", "RunId", "Method", "ConfigurationHash" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_validation_results_RunId",
                schema: "research",
                table: "validation_results",
                column: "RunId");

            migrationBuilder.AddForeignKey(
                name: "FK_backtest_runs_experiments_ExperimentId_StrategyVersionId_Da~",
                schema: "research",
                table: "backtest_runs",
                columns: new[] { "ExperimentId", "StrategyVersionId", "DatasetDefinitionId" },
                principalSchema: "research",
                principalTable: "experiments",
                principalColumns: new[] { "ExperimentId", "StrategyVersionId", "DatasetDefinitionId" },
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                ALTER TABLE research.pivot_events
                    ADD CONSTRAINT "FK_pivot_events_base_pivot"
                    FOREIGN KEY ("RunId", "BasePivotId")
                    REFERENCES research.pivot_events ("RunId", "PivotId")
                    ON DELETE RESTRICT NOT VALID;

                ALTER TABLE research.pivot_events
                    ADD CONSTRAINT "FK_pivot_events_previous_opposite_pivot"
                    FOREIGN KEY ("RunId", "PreviousOppositePivotId")
                    REFERENCES research.pivot_events ("RunId", "PivotId")
                    ON DELETE RESTRICT NOT VALID;

                ALTER TABLE research.backtest_runs
                    ADD CONSTRAINT "CK_backtest_runs_foundation_identity"
                    CHECK (
                        ("ExperimentId" IS NULL AND "StrategyVersionId" IS NULL AND "DatasetDefinitionId" IS NULL) OR
                        ("ExperimentId" IS NOT NULL AND "StrategyVersionId" IS NOT NULL AND "DatasetDefinitionId" IS NOT NULL)
                    ) NOT VALID;

                ALTER TABLE research.backtest_runs
                    ADD CONSTRAINT "CK_backtest_runs_terminal_state"
                    CHECK (
                        ("Status" IN ('Pending', 'Running') AND "CompletedAtUtc" IS NULL AND "FailureCode" IS NULL) OR
                        ("Status" = 'Completed' AND "CompletedAtUtc" IS NOT NULL AND "FailureCode" IS NULL AND "FailureDetail" IS NULL) OR
                        ("Status" IN ('Failed', 'Cancelled') AND "CompletedAtUtc" IS NOT NULL AND "FailureCode" IS NOT NULL)
                    ) NOT VALID;

                CREATE FUNCTION research.reject_completed_run_mutation()
                RETURNS trigger LANGUAGE plpgsql AS $function$
                BEGIN
                    IF OLD."Status" IN ('Completed', 'Failed', 'Cancelled') THEN
                        RAISE EXCEPTION 'Terminal research runs are immutable.' USING ERRCODE = '55000';
                    END IF;
                    IF TG_OP = 'UPDATE' AND NEW."Status" <> OLD."Status" AND NOT (
                        (OLD."Status" = 'Pending' AND NEW."Status" IN ('Running', 'Failed', 'Cancelled')) OR
                        (OLD."Status" = 'Running' AND NEW."Status" IN ('Completed', 'Failed', 'Cancelled'))
                    ) THEN
                        RAISE EXCEPTION 'Illegal research run lifecycle transition.' USING ERRCODE = '55000';
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END; $function$;
                CREATE TRIGGER trg_backtest_runs_immutable
                BEFORE UPDATE OR DELETE ON research.backtest_runs
                FOR EACH ROW EXECUTE FUNCTION research.reject_completed_run_mutation();

                CREATE FUNCTION research.reject_completed_evidence_mutation()
                RETURNS trigger LANGUAGE plpgsql AS $function$
                BEGIN
                    IF TG_OP = 'INSERT' AND EXISTS (
                        SELECT 1 FROM research.backtest_runs WHERE "RunId" = NEW."RunId" AND "Status" = 'Completed') THEN
                        RAISE EXCEPTION 'Evidence for a completed research run is immutable.' USING ERRCODE = '55000';
                    ELSIF TG_OP = 'UPDATE' AND (
                        EXISTS (SELECT 1 FROM research.backtest_runs WHERE "RunId" = OLD."RunId" AND "Status" = 'Completed') OR
                        EXISTS (SELECT 1 FROM research.backtest_runs WHERE "RunId" = NEW."RunId" AND "Status" = 'Completed')) THEN
                        RAISE EXCEPTION 'Evidence for a completed research run is immutable.' USING ERRCODE = '55000';
                    ELSIF TG_OP = 'DELETE' AND EXISTS (
                        SELECT 1 FROM research.backtest_runs WHERE "RunId" = OLD."RunId" AND "Status" = 'Completed') THEN
                        RAISE EXCEPTION 'Evidence for a completed research run is immutable.' USING ERRCODE = '55000';
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END; $function$;
                CREATE TRIGGER trg_pivot_events_immutable BEFORE INSERT OR UPDATE OR DELETE ON research.pivot_events FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();
                CREATE TRIGGER trg_trade_outcomes_immutable BEFORE INSERT OR UPDATE OR DELETE ON research.trade_outcomes FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();
                CREATE TRIGGER trg_backtest_metrics_immutable BEFORE INSERT OR UPDATE OR DELETE ON research.backtest_metrics FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();
                CREATE TRIGGER trg_backtest_trades_immutable BEFORE INSERT OR UPDATE OR DELETE ON research.backtest_trades FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();
                CREATE TRIGGER trg_metric_values_immutable BEFORE INSERT OR UPDATE OR DELETE ON research.metric_values FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();
                CREATE TRIGGER trg_validation_results_immutable BEFORE UPDATE OR DELETE ON research.validation_results FOR EACH ROW EXECUTE FUNCTION research.reject_completed_evidence_mutation();

                CREATE FUNCTION research.reject_validation_experiment_mismatch()
                RETURNS trigger LANGUAGE plpgsql AS $function$
                BEGIN
                    IF NOT EXISTS (SELECT 1 FROM research.backtest_runs r WHERE r."RunId" = NEW."RunId" AND r."ExperimentId" = NEW."ExperimentId") THEN
                        RAISE EXCEPTION 'Validation result must reference the run experiment.' USING ERRCODE = '23514';
                    END IF;
                    RETURN NEW;
                END; $function$;
                CREATE TRIGGER trg_validation_results_experiment_consistency
                BEFORE INSERT OR UPDATE ON research.validation_results
                FOR EACH ROW EXECUTE FUNCTION research.reject_validation_experiment_mismatch();

                CREATE FUNCTION research.reject_used_strategy_version_mutation()
                RETURNS trigger LANGUAGE plpgsql AS $function$
                BEGIN
                    IF EXISTS (SELECT 1 FROM research.backtest_runs WHERE "StrategyVersionId" = OLD."StrategyVersionId") THEN
                        RAISE EXCEPTION 'A used strategy version is immutable.' USING ERRCODE = '55000';
                    END IF;
                    IF TG_OP = 'DELETE' THEN RETURN OLD; END IF;
                    RETURN NEW;
                END; $function$;
                CREATE TRIGGER trg_strategy_versions_immutable
                BEFORE UPDATE OR DELETE ON research.strategy_versions
                FOR EACH ROW EXECUTE FUNCTION research.reject_used_strategy_version_mutation();
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP FUNCTION IF EXISTS research.reject_validation_experiment_mismatch() CASCADE;
                DROP FUNCTION IF EXISTS research.reject_used_strategy_version_mutation() CASCADE;
                DROP FUNCTION IF EXISTS research.reject_completed_evidence_mutation() CASCADE;
                DROP FUNCTION IF EXISTS research.reject_completed_run_mutation() CASCADE;
                ALTER TABLE research.pivot_events DROP CONSTRAINT IF EXISTS "FK_pivot_events_previous_opposite_pivot";
                ALTER TABLE research.pivot_events DROP CONSTRAINT IF EXISTS "FK_pivot_events_base_pivot";
                ALTER TABLE research.backtest_runs DROP CONSTRAINT IF EXISTS "CK_backtest_runs_terminal_state";
                ALTER TABLE research.backtest_runs DROP CONSTRAINT IF EXISTS "CK_backtest_runs_foundation_identity";
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_backtest_runs_experiments_ExperimentId_StrategyVersionId_Da~",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropTable(
                name: "backtest_trades",
                schema: "research");

            migrationBuilder.DropTable(
                name: "metric_values",
                schema: "research");

            migrationBuilder.DropTable(
                name: "validation_results",
                schema: "research");

            migrationBuilder.DropTable(
                name: "experiments",
                schema: "research");

            migrationBuilder.DropTable(
                name: "dataset_definitions",
                schema: "research");

            migrationBuilder.DropTable(
                name: "research_claims",
                schema: "research");

            migrationBuilder.DropTable(
                name: "strategy_versions",
                schema: "research");

            migrationBuilder.DropTable(
                name: "research_sources",
                schema: "research");

            migrationBuilder.DropTable(
                name: "strategy_definitions",
                schema: "research");

            migrationBuilder.DropIndex(
                name: "IX_backtest_runs_ConfigurationHash",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropIndex(
                name: "IX_backtest_runs_ExperimentId_StrategyVersionId_DatasetDefinit~",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropIndex(
                name: "IX_backtest_runs_IdempotencyKey",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "CanonicalConfigurationJson",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "ConfigurationHash",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "ConfigurationHashAlgorithm",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "DatasetDefinitionId",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "ExperimentId",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "FailureCode",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "FailureDetail",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "IdempotencyKey",
                schema: "research",
                table: "backtest_runs");

            migrationBuilder.DropColumn(
                name: "StrategyVersionId",
                schema: "research",
                table: "backtest_runs");
        }
    }
}
